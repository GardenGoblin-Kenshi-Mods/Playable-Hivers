#!/usr/bin/env python3
"""Scan the verified DLL from a GitHub Release ZIP with VirusTotal and annotate clean releases."""

from __future__ import annotations

import argparse
import hashlib
import http.client
import json
import os
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid
import zipfile
from collections.abc import Callable
from pathlib import Path
from typing import Any

SCRIPTS_DIR = Path(__file__).resolve().parent
if str(SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPTS_DIR))

import release_artifact  # noqa: E402

API_BASE = "https://www.virustotal.com/api/v3"
USER_AGENT = f"{release_artifact.PACKAGE_NAME}-CI/1.0"
DIRECT_UPLOAD_MAX_BYTES = 32 * 1024 * 1024  # VT v3 POST /files direct upload limit
DEFAULT_TIMEOUT_SECONDS = 60
DEFAULT_POLL_ATTEMPTS = 24
DEFAULT_POLL_INTERVAL_SECONDS = 20.0
DEFAULT_INITIAL_POLL_DELAY_SECONDS = 20.0
DEFAULT_MIN_ENGINES = 10
DEFAULT_MAX_RETRIES = 3
TRANSIENT_HTTP_CODES: frozenset[int] = frozenset({429, 500, 502, 503, 504})
TERMINAL_ERROR_STATUSES: frozenset[str] = frozenset({"failed", "error", "cancelled"})

START_MARKER = "<!-- virustotal-verification:start -->"
END_MARKER = "<!-- virustotal-verification:end -->"


class InsufficientEngineVerdictsError(ValueError):
    """Raised when a clean VirusTotal verdict has fewer scanned engines than min_engines."""


def sanitize_api_key(raw_key: str) -> str:
    """Trim surrounding whitespace and reject control characters without echoing the secret."""
    cleaned = raw_key.strip()
    if not cleaned:
        return ""
    if any(ord(ch) < 32 or ord(ch) == 127 for ch in cleaned):
        raise ValueError("VIRUSTOTAL_API_KEY contains invalid control characters.")
    return cleaned


def _parse_retry_after(headers: Any, default_delay: float) -> float:
    if headers is None:
        return default_delay
    raw = headers.get("Retry-After") if hasattr(headers, "get") else None
    if raw is None:
        return default_delay
    try:
        parsed = float(str(raw).strip())
    except ValueError:
        return default_delay
    if parsed <= 0:
        return default_delay
    return min(parsed, 120.0)


def _is_trusted_virustotal_url(url: str) -> bool:
    parsed = urllib.parse.urlparse(url)
    if parsed.scheme != "https" or not parsed.hostname:
        return False
    host = parsed.hostname.lower()
    return host == "virustotal.com" or host.endswith(".virustotal.com")


def _single_line_detail(text: str, limit: int = 500) -> str:
    return " ".join(str(text).replace("\r", " ").replace("\n", " ").split())[:limit]


def vt_request(
    method: str,
    url_or_path: str,
    api_key: str,
    *,
    body: bytes | None = None,
    content_type: str | None = None,
    allow_not_found: bool = False,
    allow_conflict: bool = False,
    timeout: int = DEFAULT_TIMEOUT_SECONDS,
    max_retries: int = DEFAULT_MAX_RETRIES,
    sleep_fn: Callable[[float], None] = time.sleep,
    opener: Callable[..., Any] = urllib.request.urlopen,
) -> tuple[int, dict[str, Any]]:
    """Send a VirusTotal API v3 request with retries on transient errors and sanitized error reporting."""
    clean_key = sanitize_api_key(api_key)
    if not clean_key:
        raise ValueError("VIRUSTOTAL_API_KEY is empty.")

    if url_or_path.startswith("https://"):
        if not _is_trusted_virustotal_url(url_or_path):
            raise RuntimeError("Refusing to send VirusTotal credentials to an untrusted URL host.")
        url = url_or_path
    elif url_or_path.startswith("/"):
        url = API_BASE + url_or_path
    else:
        raise ValueError(f"Unsupported VirusTotal request target: {url_or_path!r}")

    headers = {
        "x-apikey": clean_key,
        "Accept": "application/json",
        "User-Agent": USER_AGENT,
    }
    if content_type:
        headers["Content-Type"] = content_type

    attempts = max(1, max_retries + 1)
    for attempt in range(attempts):
        req = urllib.request.Request(url, data=body, headers=headers, method=method)
        try:
            with opener(req, timeout=timeout) as response:
                status = int(getattr(response, "status", 200))
                raw_payload = response.read().decode("utf-8")
        except urllib.error.HTTPError as exc:
            code = int(exc.code)
            reason = str(exc.reason)
            headers_obj = exc.headers
            exc.close()
            if code == 404 and allow_not_found:
                return 404, {}
            if code == 409 and allow_conflict:
                return 409, {}
            if code in TRANSIENT_HTTP_CODES and attempt + 1 < attempts:
                # VT free tier uses a 60s sliding window; 429 defaults to 20s/40s/60s so retries cross the reset.
                default_backoff = (
                    min(60.0, 20.0 * (2**attempt)) if code == 429 else min(60.0, 5.0 * (2**attempt))
                )
                backoff = _parse_retry_after(headers_obj, default_backoff)
                sleep_fn(backoff)
                continue
            # Never read or log error response bodies to avoid leaking sensitive payloads.
            raise RuntimeError(f"VirusTotal API HTTP error {code}: {reason}") from exc
        except (urllib.error.URLError, TimeoutError, http.client.HTTPException, OSError) as exc:
            if attempt + 1 < attempts:
                sleep_fn(min(60.0, 5.0 * (2**attempt)))
                continue
            reason = getattr(exc, "reason", exc)
            raise RuntimeError(f"VirusTotal API network error: {reason}") from exc

        try:
            parsed = json.loads(raw_payload)
        except json.JSONDecodeError as exc:
            raise RuntimeError(f"VirusTotal API returned invalid JSON: {exc}") from exc

        if not isinstance(parsed, dict):
            raise RuntimeError("VirusTotal API response root is not a JSON object.")
        return status, parsed

    raise RuntimeError("VirusTotal API request failed after retries.")


def extract_verified_dll(
    zip_path: Path,
    zip_sha_path: Path,
    contents_sha_path: Path,
    expected_tag: str,
    package_name: str = release_artifact.PACKAGE_NAME,
) -> tuple[bytes, str, str]:
    """Fail-closed ZIP, per-release manifest, and inner DLL SHA-256 verification before scanning."""
    if not contents_sha_path.is_file():
        raise ValueError(f"Published contents checksum manifest is missing: {contents_sha_path}")

    contents_entries = release_artifact.parse_sha256_manifest(contents_sha_path)
    dll_name = f"{package_name}.dll"
    dll_member = f"{package_name}/{dll_name}"
    core_members = frozenset(
        {
            dll_member,
            f"{package_name}/{package_name}.mod",
            f"{package_name}/meitou.json",
        }
    )
    missing_core = sorted(core_members - set(contents_entries.keys()))
    if missing_core:
        raise ValueError(
            f"Contents checksum manifest {contents_sha_path.name} is missing core package file(s): {missing_core}"
        )

    # Validate ZIP SHA-256, safe entries, and meitou.json version against this release's own contents manifest
    # so standalone verification works on historical releases whose extra files differ from main.
    release_artifact.verify_zip_artifact(
        zip_path=zip_path,
        zip_sha_path=zip_sha_path,
        expected_tag=expected_tag,
        expected_files=frozenset(contents_entries.keys()),
        package_name=package_name,
    )

    try:
        with zipfile.ZipFile(zip_path, "r") as zf:
            dll_bytes = zf.read(dll_member)
    except (zipfile.BadZipFile, KeyError, OSError) as exc:
        raise ValueError(f"Failed to read {dll_member!r} from verified ZIP {zip_path.name}: {exc}") from exc

    if not dll_bytes:
        raise ValueError(f"Extracted DLL {dll_member!r} is empty (0 bytes).")

    expected_dll_sha = contents_entries[dll_member]
    actual_dll_sha = hashlib.sha256(dll_bytes).hexdigest()
    if actual_dll_sha != expected_dll_sha:
        raise ValueError(
            f"DLL contents checksum mismatch for {dll_member!r}: "
            f"expected {expected_dll_sha}, computed {actual_dll_sha}"
        )
    return dll_bytes, actual_dll_sha, dll_name


def _require_non_negative_int(stats: dict[str, Any], key: str, *, required: bool = True) -> int:
    if key not in stats:
        if required:
            raise ValueError(f"VirusTotal stats missing required counter {key!r}.")
        return 0
    val = stats[key]
    if isinstance(val, bool) or not isinstance(val, int) or val < 0:
        raise ValueError(f"VirusTotal stats counter {key!r} must be a non-negative integer; got {val!r}.")
    return val


def evaluate_vt_stats(stats: Any, *, min_engines: int = DEFAULT_MIN_ENGINES) -> dict[str, int]:
    """Validate VirusTotal verdict counters; never discard detections, fail closed on low-engine clean scans."""
    if min_engines < 1:
        raise ValueError(f"min_engines must be at least 1; got {min_engines}.")
    if not isinstance(stats, dict):
        raise ValueError("VirusTotal response is missing a valid 'stats' object.")

    malicious = _require_non_negative_int(stats, "malicious", required=True)
    suspicious = _require_non_negative_int(stats, "suspicious", required=True)
    undetected = _require_non_negative_int(stats, "undetected", required=True)
    harmless = _require_non_negative_int(stats, "harmless", required=False)

    scanned = malicious + suspicious + undetected + harmless
    if malicious == 0 and suspicious == 0 and scanned < min_engines:
        raise InsufficientEngineVerdictsError(
            f"VirusTotal scan reported too few engine verdicts ({scanned} < {min_engines}); refusing to mark clean."
        )
    return {
        "malicious": malicious,
        "suspicious": suspicious,
        "undetected": undetected,
        "harmless": harmless,
        "scanned": scanned,
    }


def lookup_existing_report(
    digest: str,
    api_key: str,
    *,
    min_engines: int = DEFAULT_MIN_ENGINES,
    request_fn: Callable[..., tuple[int, dict[str, Any]]] = vt_request,
) -> dict[str, int] | None:
    """Check GET /files/{sha256} for an existing completed VirusTotal report before uploading."""
    status, payload = request_fn(
        "GET",
        f"/files/{urllib.parse.quote(digest, safe='')}",
        api_key,
        allow_not_found=True,
    )
    if status == 404:
        return None

    data = payload.get("data")
    if not isinstance(data, dict):
        raise RuntimeError("VirusTotal /files response is missing a 'data' object.")
    attributes = data.get("attributes")
    if not isinstance(attributes, dict):
        raise RuntimeError("VirusTotal /files response is missing 'data.attributes'.")

    reported_id = str(data.get("id", "")).strip().lower()
    reported_sha = str(attributes.get("sha256", "")).strip().lower()
    if reported_id and reported_id != digest.lower():
        raise ValueError(f"VirusTotal file report id mismatch: expected {digest}, got {reported_id}.")
    if reported_sha and reported_sha != digest.lower():
        raise ValueError(f"VirusTotal file report sha256 mismatch: expected {digest}, got {reported_sha}.")

    last_stats = attributes.get("last_analysis_stats")
    if not isinstance(last_stats, dict) or not last_stats:
        return None

    try:
        return evaluate_vt_stats(last_stats, min_engines=min_engines)
    except InsufficientEngineVerdictsError:
        # Existing clean file record lacks enough completed engine verdicts yet; rescan/upload fresh.
        return None


def request_rescan(
    digest: str,
    api_key: str,
    *,
    request_fn: Callable[..., tuple[int, dict[str, Any]]] = vt_request,
) -> str | None:
    """Trigger POST /files/{sha256}/analyse for an already-known file; returns None on 404."""
    status, payload = request_fn(
        "POST",
        f"/files/{urllib.parse.quote(digest, safe='')}/analyse",
        api_key,
        allow_not_found=True,
    )
    if status == 404:
        return None
    analysis_id = payload.get("data", {}).get("id") if isinstance(payload.get("data"), dict) else None
    if not isinstance(analysis_id, str) or not analysis_id.strip():
        raise RuntimeError("VirusTotal rescan response is missing a valid analysis id.")
    return analysis_id.strip()


def submit_file(
    data: bytes,
    filename: str,
    api_key: str,
    *,
    allow_conflict: bool = False,
    request_fn: Callable[..., tuple[int, dict[str, Any]]] = vt_request,
) -> str | None:
    """Upload the exact DLL bytes to VirusTotal (using /files/upload_url when >32 MiB). Returns None on 409 when allowed."""
    safe_name = Path(filename).name
    if not safe_name or any(ch in safe_name for ch in ('"', "\r", "\n", "\x00")):
        raise ValueError(f"Unsafe upload filename: {filename!r}")

    target = "/files"
    if len(data) > DIRECT_UPLOAD_MAX_BYTES:
        _, url_payload = request_fn("GET", "/files/upload_url", api_key)
        upload_url = url_payload.get("data")
        if not isinstance(upload_url, str) or not _is_trusted_virustotal_url(upload_url):
            raise RuntimeError(
                "VirusTotal /files/upload_url returned an invalid or untrusted upload URL (expected *.virustotal.com)."
            )
        target = upload_url

    boundary = "vt-" + uuid.uuid4().hex
    body = (
        f"--{boundary}\r\n"
        f'Content-Disposition: form-data; name="file"; filename="{safe_name}"\r\n'
        "Content-Type: application/octet-stream\r\n\r\n"
    ).encode("utf-8") + data + f"\r\n--{boundary}--\r\n".encode("utf-8")

    status, payload = request_fn(
        "POST",
        target,
        api_key,
        body=body,
        content_type=f"multipart/form-data; boundary={boundary}",
        allow_conflict=allow_conflict,
    )
    if status == 409 and allow_conflict:
        return None
    analysis_id = payload.get("data", {}).get("id") if isinstance(payload.get("data"), dict) else None
    if not isinstance(analysis_id, str) or not analysis_id.strip():
        raise RuntimeError("VirusTotal file submission response is missing a valid analysis id.")
    return analysis_id.strip()


def await_analysis(
    analysis_id: str,
    api_key: str,
    *,
    expected_digest: str,
    attempts: int = DEFAULT_POLL_ATTEMPTS,
    poll_interval: float = DEFAULT_POLL_INTERVAL_SECONDS,
    initial_delay: float = DEFAULT_INITIAL_POLL_DELAY_SECONDS,
    min_engines: int = DEFAULT_MIN_ENGINES,
    allow_file_fallback: bool = True,
    sleep_fn: Callable[[float], None] = time.sleep,
    request_fn: Callable[..., tuple[int, dict[str, Any]]] = vt_request,
) -> dict[str, int]:
    """Poll GET /analyses/{id} until completed with sufficient engine verdicts, handling VT flush races."""
    if attempts < 1:
        raise ValueError("poll attempts must be at least 1.")
    if initial_delay > 0:
        sleep_fn(initial_delay)

    encoded_id = urllib.parse.quote(analysis_id, safe="")
    last_status = "unknown"
    last_stats_error: ValueError | None = None

    for attempt in range(attempts):
        http_status, response = request_fn(
            "GET",
            f"/analyses/{encoded_id}",
            api_key,
            allow_not_found=True,
        )
        if http_status == 404:
            last_status = "not-found"
            if attempt + 1 < attempts:
                if poll_interval > 0:
                    sleep_fn(poll_interval)
                continue
            raise RuntimeError(f"VirusTotal analysis {analysis_id!r} was not found (HTTP 404).")

        data = response.get("data")
        attributes = data.get("attributes") if isinstance(data, dict) else None
        if not isinstance(attributes, dict):
            raise RuntimeError("VirusTotal analysis response is missing 'data.attributes'.")

        last_status = str(attributes.get("status", "unknown")).strip().lower()
        if last_status in TERMINAL_ERROR_STATUSES:
            raise RuntimeError(f"VirusTotal analysis terminated with status {last_status!r}.")

        if last_status == "completed":
            meta = response.get("meta")
            file_info = meta.get("file_info") if isinstance(meta, dict) else None
            reported_sha = (
                str(file_info.get("sha256", "")).strip().lower() if isinstance(file_info, dict) else ""
            )
            if reported_sha and reported_sha != expected_digest.lower():
                raise ValueError(
                    f"VirusTotal analysis file sha256 mismatch: expected {expected_digest}, got {reported_sha}."
                )
            try:
                return evaluate_vt_stats(attributes.get("stats"), min_engines=min_engines)
            except InsufficientEngineVerdictsError as exc:
                last_stats_error = exc
                # VT v3 can briefly return completed with zeroed stats while /files/{sha256} already has verdicts.
                # Skip /files fallback on forced rescans so we never return a stale pre-rescan cached verdict.
                if allow_file_fallback:
                    fallback = lookup_existing_report(
                        expected_digest,
                        api_key,
                        min_engines=min_engines,
                        request_fn=request_fn,
                    )
                    if fallback is not None:
                        return fallback
                if attempt + 1 < attempts:
                    if poll_interval > 0:
                        sleep_fn(poll_interval)
                    continue
                raise

        if attempt + 1 < attempts and poll_interval > 0:
            sleep_fn(poll_interval)

    if last_stats_error is not None:
        raise last_stats_error
    raise TimeoutError(
        f"VirusTotal analysis did not complete after {attempts} polls (last status: {last_status!r})."
    )


def scan_dll(
    *,
    dll_bytes: bytes,
    dll_name: str,
    digest: str,
    api_key: str,
    force_rescan: bool = False,
    min_engines: int = DEFAULT_MIN_ENGINES,
    poll_attempts: int = DEFAULT_POLL_ATTEMPTS,
    poll_interval: float = DEFAULT_POLL_INTERVAL_SECONDS,
    initial_delay: float = DEFAULT_INITIAL_POLL_DELAY_SECONDS,
    sleep_fn: Callable[[float], None] = time.sleep,
    request_fn: Callable[..., tuple[int, dict[str, Any]]] = vt_request,
) -> tuple[dict[str, int], str]:
    """Look up an existing VirusTotal report by SHA-256 first, using /analyse for rescans and /files on miss."""
    source = "new-analysis"
    analysis_id: str | None = None

    if force_rescan:
        analysis_id = request_rescan(digest, api_key, request_fn=request_fn)
        if analysis_id is not None:
            source = "rescan-analysis"
        else:
            analysis_id = submit_file(dll_bytes, dll_name, api_key, allow_conflict=False, request_fn=request_fn)
            source = "new-analysis"
    else:
        existing = lookup_existing_report(digest, api_key, min_engines=min_engines, request_fn=request_fn)
        if existing is not None:
            return existing, "existing-report"

        analysis_id = submit_file(dll_bytes, dll_name, api_key, allow_conflict=True, request_fn=request_fn)
        if analysis_id is None:
            # 409 Conflict: file already exists on VT; request a fresh analysis instead of failing.
            analysis_id = request_rescan(digest, api_key, request_fn=request_fn)
            if analysis_id is None:
                raise RuntimeError("VirusTotal returned 409 Conflict on upload, then 404 on rescan.")
            source = "rescan-analysis"

    assert analysis_id is not None
    stats = await_analysis(
        analysis_id,
        api_key,
        expected_digest=digest,
        attempts=poll_attempts,
        poll_interval=poll_interval,
        initial_delay=initial_delay,
        min_engines=min_engines,
        allow_file_fallback=not force_rescan,
        sleep_fn=sleep_fn,
        request_fn=request_fn,
    )
    return stats, source


def format_vt_section(dll_name: str, digest: str, stats: dict[str, int], report_url: str) -> str:
    """Format the idempotent Markdown block appended to clean GitHub Release notes."""
    scanned = stats["scanned"]
    return (
        f"{START_MARKER}\n"
        "### VirusTotal verification\n\n"
        f"- **{dll_name}:** 0 malicious / 0 suspicious detections across {scanned} engines "
        f"([VirusTotal report]({report_url}))\n"
        f"- **DLL SHA-256:** `{digest}`\n"
        "- Automated scanning is not a guarantee of safety.\n"
        f"{END_MARKER}"
    )


def upsert_vt_section(body: str | None, section: str) -> str:
    """Idempotently insert or replace the VirusTotal section; fail closed on malformed markers."""
    text = (body or "").replace("\r\n", "\n").replace("\r", "\n")
    start_count = text.count(START_MARKER)
    end_count = text.count(END_MARKER)

    if start_count == 0 and end_count == 0:
        before = text.rstrip()
        return f"{before}\n\n{section.strip()}\n" if before else f"{section.strip()}\n"

    if start_count != 1 or end_count != 1:
        raise ValueError(
            "Malformed VirusTotal verification markers in release body "
            f"(start_count={start_count}, end_count={end_count}); refusing to edit release notes."
        )

    start_idx = text.find(START_MARKER)
    end_idx = text.find(END_MARKER)
    if end_idx < start_idx:
        raise ValueError(
            "Malformed VirusTotal verification markers in release body (end marker precedes start marker); "
            "refusing to edit release notes."
        )

    before = text[:start_idx].rstrip()
    after = text[end_idx + len(END_MARKER) :].strip()
    parts = [part for part in (before, section.strip(), after) if part]
    return "\n\n".join(parts) + "\n"


def run_gh(*args: str, input_text: str | None = None) -> str:
    """Run GitHub CLI and surface truncated stderr on failure."""
    proc = subprocess.run(["gh", *args], input=input_text, text=True, capture_output=True, check=False)
    if proc.returncode != 0:
        detail = _single_line_detail(proc.stderr or proc.stdout or "")
        cmd_label = " ".join(args[:3])
        raise RuntimeError(f"gh {cmd_label} failed (exit {proc.returncode}): {detail or 'no stderr output'}")
    return proc.stdout


def _build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description="Verify a published GitHub Release DLL with VirusTotal.")
    parser.add_argument("--zip", type=Path, required=True, help="Path to downloaded release ZIP archive.")
    parser.add_argument("--zip-sha", type=Path, required=True, help="Path to downloaded .zip.sha256 manifest.")
    parser.add_argument(
        "--contents-sha",
        type=Path,
        required=True,
        help="Path to downloaded .contents.sha256 manifest.",
    )
    parser.add_argument("--tag", required=True, help="Expected GitHub Release tag (e.g. v0.2.1).")
    parser.add_argument(
        "--repo",
        default=os.environ.get("GITHUB_REPOSITORY", ""),
        help="GitHub repository (owner/name); defaults to GITHUB_REPOSITORY.",
    )
    parser.add_argument(
        "--package-name",
        default=release_artifact.PACKAGE_NAME,
        help="Mod package folder / DLL base name.",
    )
    parser.add_argument(
        "--dry-run",
        action="store_true",
        help="Verify release ZIP, checksums, and DLL SHA-256 without calling VirusTotal or editing release notes.",
    )
    parser.add_argument(
        "--skip-if-unconfigured",
        action="store_true",
        help="Exit 0 with vt_status=skipped when VIRUSTOTAL_API_KEY is unset/empty instead of failing closed.",
    )
    parser.add_argument(
        "--force-rescan",
        action="store_true",
        help="Skip GET /files/{sha256} cache lookup and submit a fresh analysis.",
    )
    parser.add_argument("--min-engines", type=int, default=DEFAULT_MIN_ENGINES)
    parser.add_argument("--poll-attempts", type=int, default=DEFAULT_POLL_ATTEMPTS)
    parser.add_argument("--poll-interval", type=float, default=DEFAULT_POLL_INTERVAL_SECONDS)
    parser.add_argument("--initial-delay", type=float, default=DEFAULT_INITIAL_POLL_DELAY_SECONDS)
    return parser


def main(argv: list[str] | None = None) -> int:
    args = _build_parser().parse_args(argv)
    output_path = os.environ.get("GITHUB_OUTPUT")
    digest = ""
    report_url = ""

    try:
        if args.min_engines < 1:
            raise ValueError(f"--min-engines must be at least 1; got {args.min_engines}.")
        if args.poll_attempts < 1:
            raise ValueError(f"--poll-attempts must be at least 1; got {args.poll_attempts}.")
        if args.poll_interval < 0 or args.initial_delay < 0:
            raise ValueError("--poll-interval and --initial-delay must be non-negative.")

        dll_bytes, digest, dll_name = extract_verified_dll(
            zip_path=args.zip,
            zip_sha_path=args.zip_sha,
            contents_sha_path=args.contents_sha,
            expected_tag=args.tag,
            package_name=args.package_name,
        )
        report_url = f"https://www.virustotal.com/gui/file/{digest}/detection"
        print(f"Verified release DLL: {dll_name} (SHA-256: {digest}, {len(dll_bytes)} bytes)")

        if args.dry_run:
            detail = "Dry run passed: ZIP, checksums, and DLL SHA-256 verified (VirusTotal API not called)."
            print(detail)
            release_artifact.write_github_output(
                output_path,
                {
                    "vt_status": "dry-run",
                    "dll_sha256": digest,
                    "vt_report_url": report_url,
                    "vt_source": "none",
                    "vt_engines": "0",
                    "vt_malicious": "0",
                    "vt_suspicious": "0",
                    "vt_detail": detail,
                },
            )
            return 0

        api_key = sanitize_api_key(os.environ.get("VIRUSTOTAL_API_KEY", ""))
        if not api_key:
            if args.skip_if_unconfigured:
                detail = "VIRUSTOTAL_API_KEY not configured; skipping VirusTotal verification."
                print(detail)
                release_artifact.write_github_output(
                    output_path,
                    {
                        "vt_status": "skipped",
                        "dll_sha256": digest,
                        "vt_report_url": report_url,
                        "vt_source": "none",
                        "vt_engines": "0",
                        "vt_malicious": "0",
                        "vt_suspicious": "0",
                        "vt_detail": detail,
                    },
                )
                return 0
            raise ValueError("VIRUSTOTAL_API_KEY is not configured or contains only whitespace.")

        stats, source = scan_dll(
            dll_bytes=dll_bytes,
            dll_name=dll_name,
            digest=digest,
            api_key=api_key,
            force_rescan=args.force_rescan,
            min_engines=args.min_engines,
            poll_attempts=args.poll_attempts,
            poll_interval=args.poll_interval,
            initial_delay=args.initial_delay,
        )
        malicious = stats["malicious"]
        suspicious = stats["suspicious"]
        scanned = stats["scanned"]
        print(
            f"VirusTotal ({source}): malicious={malicious}, suspicious={suspicious}, "
            f"engines={scanned}; {report_url}"
        )

        if malicious > 0 or suspicious > 0:
            detail = (
                f"VirusTotal flagged {dll_name}: malicious={malicious}, suspicious={suspicious} "
                f"across {scanned} engines; release notes unchanged."
            )
            print(f"::warning::{detail}")
            release_artifact.write_github_output(
                output_path,
                {
                    "vt_status": "detections",
                    "dll_sha256": digest,
                    "vt_report_url": report_url,
                    "vt_source": source,
                    "vt_engines": str(scanned),
                    "vt_malicious": str(malicious),
                    "vt_suspicious": str(suspicious),
                    "vt_detail": detail,
                },
            )
            return 1

        repo = args.repo.strip()
        if not repo:
            raise ValueError("Repository (--repo or GITHUB_REPOSITORY) is required to update GitHub Release notes.")

        raw_release = run_gh("release", "view", args.tag, "--repo", repo, "--json", "body")
        try:
            release_payload = json.loads(raw_release)
        except json.JSONDecodeError as exc:
            raise RuntimeError(f"gh release view returned invalid JSON: {exc}") from exc
        if not isinstance(release_payload, dict):
            raise RuntimeError("gh release view response is not a JSON object.")

        existing_body = (release_payload.get("body") or "").replace("\r\n", "\n").replace("\r", "\n")
        section = format_vt_section(dll_name, digest, stats, report_url)
        updated_body = upsert_vt_section(existing_body, section)

        if updated_body.rstrip("\n") == existing_body.rstrip("\n"):
            detail = f"Clean ({scanned} engines, source={source}); GitHub Release notes already up to date."
        else:
            run_gh("release", "edit", args.tag, "--repo", repo, "--notes-file", "-", input_text=updated_body)
            detail = f"Clean ({scanned} engines, source={source}); GitHub Release notes updated."

        print(detail)
        release_artifact.write_github_output(
            output_path,
            {
                "vt_status": "clean",
                "dll_sha256": digest,
                "vt_report_url": report_url,
                "vt_source": source,
                "vt_engines": str(scanned),
                "vt_malicious": "0",
                "vt_suspicious": "0",
                "vt_detail": detail,
            },
        )
        return 0
    except (
        ValueError,
        KeyError,
        TimeoutError,
        RuntimeError,
        OSError,
        zipfile.BadZipFile,
        http.client.HTTPException,
        urllib.error.URLError,
        subprocess.CalledProcessError,
    ) as error:
        detail = _single_line_detail(str(error))
        print(f"::error::VirusTotal verification failed: {detail}", file=sys.stderr)
        release_artifact.write_github_output(
            output_path,
            {
                "vt_status": "error",
                "dll_sha256": digest,
                "vt_report_url": report_url,
                "vt_source": "none",
                "vt_engines": "0",
                "vt_malicious": "0",
                "vt_suspicious": "0",
                "vt_detail": detail,
            },
        )
        return 1


if __name__ == "__main__":
    sys.exit(main())
