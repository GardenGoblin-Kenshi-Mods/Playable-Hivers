#!/usr/bin/env python3
"""Offline unit tests for virustotal_release.py."""

from __future__ import annotations

import hashlib
import io
import json
import os
import sys
import tempfile
import unittest
import urllib.error
import zipfile
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest import mock

SCRIPTS_DIR = Path(__file__).resolve().parent
if str(SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPTS_DIR))

import release_artifact  # noqa: E402
import test_release_scripts  # noqa: E402
import virustotal_release  # noqa: E402


class FakeHttpResponse:
    def __init__(self, payload: dict, status: int = 200) -> None:
        self._bytes = json.dumps(payload).encode("utf-8")
        self.status = status

    def read(self) -> bytes:
        return self._bytes

    def __enter__(self) -> "FakeHttpResponse":
        return self

    def __exit__(self, *_args: object) -> None:
        return None


class VirusTotalReleaseTests(unittest.TestCase):
    def test_sanitize_api_key_strips_and_rejects_control_chars_without_echoing_secret(self) -> None:
        self.assertEqual(virustotal_release.sanitize_api_key("  secret-token-123 \n"), "secret-token-123")
        self.assertEqual(virustotal_release.sanitize_api_key("   \t\n "), "")
        with self.assertRaises(ValueError) as ctx:
            virustotal_release.sanitize_api_key("super-secret\ninjected-header: 1")
        self.assertNotIn("super-secret", str(ctx.exception))
        self.assertNotIn("injected-header", str(ctx.exception))

    def test_extract_verified_dll_happy_path_and_fail_closed_checks(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            zip_path, zip_sha, contents_sha = test_release_scripts.build_valid_release_artifacts(
                root, version="0.2.1"
            )
            with redirect_stdout(io.StringIO()):
                dll_bytes, digest, dll_name = virustotal_release.extract_verified_dll(
                    zip_path=zip_path,
                    zip_sha_path=zip_sha,
                    contents_sha_path=contents_sha,
                    expected_tag="v0.2.1",
                )
            self.assertEqual(dll_name, f"{release_artifact.PACKAGE_NAME}.dll")
            self.assertEqual(digest, hashlib.sha256(dll_bytes).hexdigest())

            # Tag mismatch fails closed.
            with redirect_stdout(io.StringIO()):
                with self.assertRaises(ValueError):
                    virustotal_release.extract_verified_dll(
                        zip_path=zip_path,
                        zip_sha_path=zip_sha,
                        contents_sha_path=contents_sha,
                        expected_tag="v0.9.9",
                    )

            # Tampered contents.sha256 for DLL fails closed.
            tampered = contents_sha.read_text(encoding="utf-8").replace(digest, "0" * 64)
            contents_sha.write_text(tampered, encoding="utf-8")
            with redirect_stdout(io.StringIO()):
                with self.assertRaises(ValueError) as ctx:
                    virustotal_release.extract_verified_dll(
                        zip_path=zip_path,
                        zip_sha_path=zip_sha,
                        contents_sha_path=contents_sha,
                        expected_tag="v0.2.1",
                    )
            self.assertIn("contents checksum", str(ctx.exception).lower())

            # Duplicate ZIP entry for DLL fails closed via validate_zip_entries.
            dup_zip = root / f"{release_artifact.PACKAGE_NAME}-0.2.1-dup.zip"
            with zipfile.ZipFile(zip_path, "r") as src, zipfile.ZipFile(dup_zip, "w") as dst:
                for info in src.infolist():
                    dst.writestr(info, src.read(info.filename))
                dst.writestr(f"{release_artifact.PACKAGE_NAME}/{release_artifact.PACKAGE_NAME}.dll", b"evil")
            dup_sha = root / f"{dup_zip.name}.sha256"
            dup_sha.write_text(
                f"{hashlib.sha256(dup_zip.read_bytes()).hexdigest()}  {dup_zip.name}\n",
                encoding="utf-8",
            )
            with redirect_stdout(io.StringIO()):
                with self.assertRaises(ValueError):
                    virustotal_release.extract_verified_dll(
                        zip_path=dup_zip,
                        zip_sha_path=dup_sha,
                        contents_sha_path=contents_sha,
                        expected_tag="v0.2.1",
                    )

    def test_evaluate_vt_stats_rejects_empty_zero_engines_and_malformed_values(self) -> None:
        good = virustotal_release.evaluate_vt_stats(
            {"malicious": 0, "suspicious": 0, "undetected": 65, "harmless": 5},
            min_engines=10,
        )
        self.assertEqual(good["scanned"], 70)
        self.assertEqual(good["malicious"], 0)
        self.assertEqual(good["suspicious"], 0)

        for bad in (
            None,
            [],
            {},
            {"malicious": 0, "suspicious": 0, "undetected": 0, "harmless": 0},
            {"malicious": 0, "suspicious": 0, "undetected": 3, "harmless": 0},
            {"malicious": None, "suspicious": 0, "undetected": 50, "harmless": 0},
            {"malicious": False, "suspicious": 0, "undetected": 50, "harmless": 0},
            {"malicious": "0", "suspicious": 0, "undetected": 50, "harmless": 0},
            {"malicious": -1, "suspicious": 0, "undetected": 50, "harmless": 0},
        ):
            with self.assertRaises(ValueError, msg=f"Expected rejection for {bad!r}"):
                virustotal_release.evaluate_vt_stats(bad, min_engines=10)

    def test_upsert_vt_section_handles_empty_none_idempotent_and_corrupted_markers(self) -> None:
        section_v1 = virustotal_release.format_vt_section(
            "PlayableHivers.dll",
            "a" * 64,
            {"malicious": 0, "suspicious": 0, "undetected": 70, "harmless": 2, "scanned": 72},
            "https://www.virustotal.com/gui/file/" + "a" * 64 + "/detection",
        )
        section_v2 = virustotal_release.format_vt_section(
            "PlayableHivers.dll",
            "b" * 64,
            {"malicious": 0, "suspicious": 0, "undetected": 68, "harmless": 0, "scanned": 68},
            "https://www.virustotal.com/gui/file/" + "b" * 64 + "/detection",
        )

        # None or empty body produces no leading blank lines.
        self.assertEqual(virustotal_release.upsert_vt_section(None, section_v1), section_v1 + "\n")
        self.assertEqual(virustotal_release.upsert_vt_section("", section_v1), section_v1 + "\n")

        # Appending then replacing is idempotent and preserves trailing content.
        base = "## [0.2.1]\n\n### Features\n\n* Thing"
        once = virustotal_release.upsert_vt_section(base, section_v1)
        twice = virustotal_release.upsert_vt_section(once + "\nTrailing footer\n", section_v2)
        self.assertIn("b" * 64, twice)
        self.assertNotIn("a" * 64, twice)
        self.assertIn("Trailing footer", twice)
        self.assertEqual(twice.count(virustotal_release.START_MARKER), 1)
        self.assertEqual(twice.count(virustotal_release.END_MARKER), 1)

        # Reversed markers (END before START) or orphaned single marker fail closed instead of deleting notes.
        reversed_body = f"Notes\n{virustotal_release.END_MARKER}\nMiddle\n{virustotal_release.START_MARKER}\n"
        with self.assertRaises(ValueError):
            virustotal_release.upsert_vt_section(reversed_body, section_v1)

        orphaned_start = f"Notes\n{virustotal_release.START_MARKER}\nImportant text"
        with self.assertRaises(ValueError):
            virustotal_release.upsert_vt_section(orphaned_start, section_v1)

    def test_lookup_existing_report_reuses_cached_verdict_and_skips_upload(self) -> None:
        digest = "c" * 64
        calls: list[tuple[str, str]] = []

        def fake_request(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            calls.append((method, path))
            return (
                200,
                {
                    "data": {
                        "id": digest,
                        "attributes": {
                            "sha256": digest,
                            "last_analysis_stats": {
                                "malicious": 0,
                                "suspicious": 0,
                                "undetected": 66,
                                "harmless": 4,
                            },
                        },
                    }
                },
            )

        stats, source = virustotal_release.scan_dll(
            dll_bytes=b"dll-bytes",
            dll_name="PlayableHivers.dll",
            digest=digest,
            api_key="test-key",
            force_rescan=False,
            request_fn=fake_request,
        )
        self.assertEqual(source, "existing-report")
        self.assertEqual(stats["scanned"], 70)
        self.assertEqual(calls, [("GET", f"/files/{digest}")])

    def test_scan_dll_uploads_on_404_polls_without_trailing_sleep_and_verifies_sha256(self) -> None:
        digest = "d" * 64
        sleeps: list[float] = []
        calls: list[tuple[str, str]] = []
        poll_count = 0

        def fake_request(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            nonlocal poll_count
            calls.append((method, path))
            if method == "GET" and path == f"/files/{digest}":
                return (404, {})
            if method == "POST" and path == "/files":
                return (200, {"data": {"id": "analysis-123"}})
            if method == "GET" and path == "/analyses/analysis-123":
                poll_count += 1
                if poll_count == 1:
                    return (200, {"data": {"attributes": {"status": "queued"}}})
                return (
                    200,
                    {
                        "meta": {"file_info": {"sha256": digest}},
                        "data": {
                            "attributes": {
                                "status": "completed",
                                "stats": {
                                    "malicious": 0,
                                    "suspicious": 0,
                                    "undetected": 60,
                                    "harmless": 2,
                                },
                            }
                        },
                    },
                )
            raise AssertionError(f"Unexpected request: {method} {path}")

        stats, source = virustotal_release.scan_dll(
            dll_bytes=b"dll-bytes",
            dll_name="PlayableHivers.dll",
            digest=digest,
            api_key="test-key",
            force_rescan=False,
            initial_delay=15.0,
            poll_interval=20.0,
            poll_attempts=3,
            sleep_fn=sleeps.append,
            request_fn=fake_request,
        )
        self.assertEqual(source, "new-analysis")
        self.assertEqual(stats["scanned"], 62)
        self.assertEqual(sleeps, [15.0, 20.0])
        self.assertEqual(
            calls,
            [
                ("GET", f"/files/{digest}"),
                ("POST", "/files"),
                ("GET", "/analyses/analysis-123"),
                ("GET", "/analyses/analysis-123"),
            ],
        )

    def test_await_analysis_timeout_does_not_sleep_after_last_attempt_and_reports_status(self) -> None:
        sleeps: list[float] = []

        def fake_request(_method: str, _path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            return (200, {"data": {"attributes": {"status": "in-progress"}}})

        with self.assertRaises(TimeoutError) as ctx:
            virustotal_release.await_analysis(
                "analysis-999",
                "test-key",
                expected_digest="e" * 64,
                attempts=2,
                initial_delay=0.0,
                poll_interval=20.0,
                sleep_fn=sleeps.append,
                request_fn=fake_request,
            )
        self.assertEqual(sleeps, [20.0])
        self.assertIn("in-progress", str(ctx.exception))

    def test_vt_request_retries_429_and_never_echoes_secret_or_error_body(self) -> None:
        sleeps: list[float] = []
        attempts = 0

        def fake_urlopen(req, timeout=60):
            nonlocal attempts
            attempts += 1
            self.assertEqual(req.get_header("X-apikey"), "vt-secret-key")
            self.assertEqual(req.get_header("Accept"), "application/json")
            self.assertTrue(req.get_header("User-agent"))
            if attempts == 1:
                raise urllib.error.HTTPError(
                    req.full_url,
                    429,
                    "Too Many Requests",
                    hdrs={"Retry-After": "7"},
                    fp=io.BytesIO(b"SENSITIVE_ERROR_PAYLOAD"),
                )
            return FakeHttpResponse({"data": {"id": "ok"}})

        status, payload = virustotal_release.vt_request(
            "GET",
            "/files/abc",
            "vt-secret-key",
            sleep_fn=sleeps.append,
            opener=fake_urlopen,
        )
        self.assertEqual(status, 200)
        self.assertEqual(payload, {"data": {"id": "ok"}})
        self.assertEqual(sleeps, [7.0])

        # Non-retryable 401 never leaks error body or secret.
        def fake_401(req, timeout=60):
            raise urllib.error.HTTPError(
                req.full_url,
                401,
                "Unauthorized",
                hdrs={},
                fp=io.BytesIO(b"LEAKED_INTERNAL_BODY"),
            )

        with self.assertRaises(RuntimeError) as ctx:
            virustotal_release.vt_request("GET", "/files/abc", "vt-secret-key", opener=fake_401)
        self.assertNotIn("LEAKED_INTERNAL_BODY", str(ctx.exception))
        self.assertNotIn("vt-secret-key", str(ctx.exception))
        self.assertIn("401", str(ctx.exception))

    def test_main_dry_run_and_detection_failure_leave_release_notes_untouched(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            zip_path, zip_sha, contents_sha = test_release_scripts.build_valid_release_artifacts(
                root, version="0.2.1"
            )
            gh_output = root / "github_output.txt"

            # Dry run verifies artifacts and succeeds without API key or network.
            with mock.patch.dict(os.environ, {"GITHUB_OUTPUT": str(gh_output)}, clear=False):
                os.environ.pop("VIRUSTOTAL_API_KEY", None)
                buf = io.StringIO()
                with redirect_stdout(buf):
                    rc = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                            "--dry-run",
                        ]
                    )
            self.assertEqual(rc, 0)
            out_text = gh_output.read_text(encoding="utf-8")
            self.assertIn("vt_status=dry-run", out_text)

            # Detection fails non-silently (rc=1) and never calls gh release edit.
            gh_output2 = root / "github_output2.txt"
            with (
                mock.patch.dict(
                    os.environ,
                    {
                        "VIRUSTOTAL_API_KEY": "valid-key",
                        "GITHUB_REPOSITORY": "GardenGoblin-Kenshi-Mods/Playable-Hivers",
                        "GITHUB_OUTPUT": str(gh_output2),
                    },
                    clear=False,
                ),
                mock.patch.object(
                    virustotal_release,
                    "scan_dll",
                    return_value=(
                        {"malicious": 1, "suspicious": 0, "undetected": 69, "harmless": 0, "scanned": 70},
                        "existing-report",
                    ),
                ),
                mock.patch.object(virustotal_release, "run_gh") as mock_gh,
            ):
                with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
                    rc_det = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                        ]
                    )
            self.assertEqual(rc_det, 1)
            mock_gh.assert_not_called()
            self.assertIn("vt_status=detections", gh_output2.read_text(encoding="utf-8"))

    def test_main_clean_scan_updates_release_notes_idempotently(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            zip_path, zip_sha, contents_sha = test_release_scripts.build_valid_release_artifacts(
                root, version="0.2.1"
            )
            gh_output = root / "github_output.txt"
            edited_notes: list[str] = []

            def fake_run_gh(*args: str, input_text: str | None = None) -> str:
                if args[:2] == ("release", "view"):
                    return json.dumps({"body": "## [0.2.1]\n\n### Build provenance & checksums\n\n- ok"})
                if args[:2] == ("release", "edit"):
                    assert input_text is not None
                    edited_notes.append(input_text)
                    return ""
                raise AssertionError(f"Unexpected gh args: {args}")

            with (
                mock.patch.dict(
                    os.environ,
                    {
                        "VIRUSTOTAL_API_KEY": "valid-key\n",
                        "GITHUB_REPOSITORY": "GardenGoblin-Kenshi-Mods/Playable-Hivers",
                        "GITHUB_OUTPUT": str(gh_output),
                    },
                    clear=False,
                ),
                mock.patch.object(
                    virustotal_release,
                    "scan_dll",
                    return_value=(
                        {"malicious": 0, "suspicious": 0, "undetected": 68, "harmless": 4, "scanned": 72},
                        "existing-report",
                    ),
                ),
                mock.patch.object(virustotal_release, "run_gh", side_effect=fake_run_gh),
            ):
                with redirect_stdout(io.StringIO()):
                    rc = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                        ]
                    )
            self.assertEqual(rc, 0)
            self.assertEqual(len(edited_notes), 1)
            self.assertIn("across 72 engines", edited_notes[0])
            self.assertIn(virustotal_release.START_MARKER, edited_notes[0])
            self.assertIn(virustotal_release.END_MARKER, edited_notes[0])
            self.assertIn("vt_status=clean", gh_output.read_text(encoding="utf-8"))

    def test_force_rescan_large_upload_url_sha_mismatch_and_gh_stderr(self) -> None:
        digest = "f" * 64
        calls: list[tuple[str, str]] = []

        def fake_request(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            calls.append((method, path))
            if method == "POST" and path == f"/files/{digest}/analyse":
                return (404, {})
            if method == "GET" and path == "/files/upload_url":
                return (200, {"data": "https://upload.virustotal.com/large-slot"})
            if method == "POST" and path == "https://upload.virustotal.com/large-slot":
                return (200, {"data": {"id": "large-analysis"}})
            if method == "GET" and path == "/analyses/large-analysis":
                return (
                    200,
                    {
                        "meta": {"file_info": {"sha256": "0" * 64}},
                        "data": {
                            "attributes": {
                                "status": "completed",
                                "stats": {"malicious": 0, "suspicious": 0, "undetected": 70, "harmless": 0},
                            }
                        },
                    },
                )
            raise AssertionError(f"Unexpected request: {method} {path}")

        with mock.patch.object(virustotal_release, "DIRECT_UPLOAD_MAX_BYTES", 4):
            with self.assertRaises(ValueError) as ctx:
                virustotal_release.scan_dll(
                    dll_bytes=b"12345",
                    dll_name="PlayableHivers.dll",
                    digest=digest,
                    api_key="test-key",
                    force_rescan=True,
                    initial_delay=0.0,
                    poll_interval=0.0,
                    poll_attempts=1,
                    request_fn=fake_request,
                )
        self.assertIn("sha256 mismatch", str(ctx.exception).lower())
        # Verified force_rescan tries POST /files/{digest}/analyse first, then >limit uses /files/upload_url on 404.
        self.assertEqual(
            calls,
            [
                ("POST", f"/files/{digest}/analyse"),
                ("GET", "/files/upload_url"),
                ("POST", "https://upload.virustotal.com/large-slot"),
                ("GET", "/analyses/large-analysis"),
            ],
        )

        # run_gh surfaces stderr on non-zero exit.
        fake_proc = mock.Mock(returncode=1, stderr="HTTP 403: Resource not accessible by integration", stdout="")
        with mock.patch("subprocess.run", return_value=fake_proc):
            with self.assertRaises(RuntimeError) as gh_ctx:
                virustotal_release.run_gh("release", "edit", "v0.2.1")
        self.assertIn("HTTP 403", str(gh_ctx.exception))

    def test_extract_verified_dll_supports_historical_release_manifest_and_rejects_empty_dll(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            # Simulate an older release (e.g. v0.1.0) that only shipped core 3 files (no editor/ or locale/).
            pkg = release_artifact.PACKAGE_NAME
            zip_path = root / f"{pkg}-0.1.0.zip"
            files = {
                f"{pkg}/{pkg}.dll": b"legacy-dll-bytes",
                f"{pkg}/{pkg}.mod": b"legacy-mod-bytes",
                f"{pkg}/meitou.json": json.dumps(
                    {"id": "playable-hivers", "version": "0.1.0", "gameVersion": ">=0.27.0"}
                ).encode("utf-8"),
            }
            with zipfile.ZipFile(zip_path, "w") as zf:
                for rel, data in files.items():
                    zf.writestr(rel, data)
            zip_sha = root / f"{zip_path.name}.sha256"
            zip_sha.write_text(
                f"{hashlib.sha256(zip_path.read_bytes()).hexdigest()}  {zip_path.name}\n",
                encoding="utf-8",
            )
            contents_sha = root / f"{pkg}-0.1.0.contents.sha256"
            contents_sha.write_text(
                "".join(f"{hashlib.sha256(data).hexdigest()}  {rel}\n" for rel, data in files.items()),
                encoding="utf-8",
            )

            with redirect_stdout(io.StringIO()):
                dll_bytes, digest, dll_name = virustotal_release.extract_verified_dll(
                    zip_path=zip_path,
                    zip_sha_path=zip_sha,
                    contents_sha_path=contents_sha,
                    expected_tag="v0.1.0",
                )
            self.assertEqual(dll_bytes, b"legacy-dll-bytes")
            self.assertEqual(digest, hashlib.sha256(b"legacy-dll-bytes").hexdigest())
            self.assertEqual(dll_name, f"{pkg}.dll")

            # Empty (0-byte) DLL must fail closed.
            empty_zip = root / f"{pkg}-0.1.0-empty.zip"
            empty_files = dict(files)
            empty_files[f"{pkg}/{pkg}.dll"] = b""
            with zipfile.ZipFile(empty_zip, "w") as zf:
                for rel, data in empty_files.items():
                    zf.writestr(rel, data)
            empty_zip_sha = root / f"{empty_zip.name}.sha256"
            empty_zip_sha.write_text(
                f"{hashlib.sha256(empty_zip.read_bytes()).hexdigest()}  {empty_zip.name}\n",
                encoding="utf-8",
            )
            empty_contents_sha = root / f"{pkg}-0.1.0-empty.contents.sha256"
            empty_contents_sha.write_text(
                "".join(f"{hashlib.sha256(data).hexdigest()}  {rel}\n" for rel, data in empty_files.items()),
                encoding="utf-8",
            )
            with redirect_stdout(io.StringIO()):
                with self.assertRaises(ValueError) as empty_ctx:
                    virustotal_release.extract_verified_dll(
                        zip_path=empty_zip,
                        zip_sha_path=empty_zip_sha,
                        contents_sha_path=empty_contents_sha,
                        expected_tag="v0.1.0",
                    )
            self.assertIn("empty", str(empty_ctx.exception).lower())

    def test_force_rescan_uses_analyse_endpoint_and_handles_409_conflict_on_upload(self) -> None:
        digest = "1" * 64
        calls: list[tuple[str, str]] = []

        def fake_rescan_request(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            calls.append((method, path))
            if method == "POST" and path == f"/files/{digest}/analyse":
                return (200, {"data": {"id": "rescan-id"}})
            if method == "GET" and path == "/analyses/rescan-id":
                return (
                    200,
                    {
                        "meta": {"file_info": {"sha256": digest}},
                        "data": {
                            "attributes": {
                                "status": "completed",
                                "stats": {"malicious": 0, "suspicious": 0, "undetected": 65, "harmless": 5},
                            }
                        },
                    },
                )
            raise AssertionError(f"Unexpected request: {method} {path}")

        stats, source = virustotal_release.scan_dll(
            dll_bytes=b"dll",
            dll_name="PlayableHivers.dll",
            digest=digest,
            api_key="test-key",
            force_rescan=True,
            initial_delay=0.0,
            poll_interval=0.0,
            poll_attempts=1,
            request_fn=fake_rescan_request,
        )
        self.assertEqual(source, "rescan-analysis")
        self.assertEqual(stats["scanned"], 70)
        self.assertEqual(calls, [("POST", f"/files/{digest}/analyse"), ("GET", "/analyses/rescan-id")])

        # 409 Conflict on POST /files falls back to POST /files/{digest}/analyse.
        conflict_calls: list[tuple[str, str]] = []

        def fake_conflict_request(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            conflict_calls.append((method, path))
            if method == "GET" and path == f"/files/{digest}":
                return (404, {})
            if method == "POST" and path == "/files":
                return (409, {})
            if method == "POST" and path == f"/files/{digest}/analyse":
                return (200, {"data": {"id": "conflict-rescan"}})
            if method == "GET" and path == "/analyses/conflict-rescan":
                return (
                    200,
                    {
                        "data": {
                            "attributes": {
                                "status": "completed",
                                "stats": {"malicious": 0, "suspicious": 0, "undetected": 60, "harmless": 2},
                            }
                        }
                    },
                )
            raise AssertionError(f"Unexpected request: {method} {path}")

        stats2, _ = virustotal_release.scan_dll(
            dll_bytes=b"dll",
            dll_name="PlayableHivers.dll",
            digest=digest,
            api_key="test-key",
            force_rescan=False,
            initial_delay=0.0,
            poll_interval=0.0,
            poll_attempts=1,
            request_fn=fake_conflict_request,
        )
        self.assertEqual(stats2["scanned"], 62)
        self.assertEqual(
            conflict_calls,
            [
                ("GET", f"/files/{digest}"),
                ("POST", "/files"),
                ("POST", f"/files/{digest}/analyse"),
                ("GET", "/analyses/conflict-rescan"),
            ],
        )

    def test_await_analysis_retries_early_404_and_completed_zero_stats_and_fails_fast_on_error(self) -> None:
        digest = "2" * 64
        sleeps: list[float] = []
        poll_num = 0

        def fake_race_request(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            nonlocal poll_num
            if method == "GET" and path == "/analyses/race-id":
                poll_num += 1
                if poll_num == 1:
                    return (404, {})
                if poll_num == 2:
                    return (
                        200,
                        {
                            "data": {
                                "attributes": {
                                    "status": "completed",
                                    "stats": {"malicious": 0, "suspicious": 0, "undetected": 0, "harmless": 0},
                                }
                            }
                        },
                    )
                return (
                    200,
                    {
                        "data": {
                            "attributes": {
                                "status": "completed",
                                "stats": {"malicious": 0, "suspicious": 0, "undetected": 68, "harmless": 2},
                            }
                        }
                    },
                )
            if method == "GET" and path == f"/files/{digest}":
                return (404, {})
            raise AssertionError(f"Unexpected request: {method} {path}")

        stats = virustotal_release.await_analysis(
            "race-id",
            "test-key",
            expected_digest=digest,
            attempts=3,
            initial_delay=0.0,
            poll_interval=5.0,
            sleep_fn=sleeps.append,
            request_fn=fake_race_request,
        )
        self.assertEqual(stats["scanned"], 70)
        self.assertEqual(sleeps, [5.0, 5.0])

        # Early 404 must still retry even when poll_interval == 0.0.
        zero_interval_calls = 0

        def fake_zero_interval_404(_method: str, _path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            nonlocal zero_interval_calls
            zero_interval_calls += 1
            if zero_interval_calls == 1:
                return (404, {})
            return (
                200,
                {
                    "data": {
                        "attributes": {
                            "status": "completed",
                            "stats": {"malicious": 0, "suspicious": 0, "undetected": 70, "harmless": 0},
                        }
                    }
                },
            )

        zero_stats = virustotal_release.await_analysis(
            "zero-interval-id",
            "test-key",
            expected_digest=digest,
            attempts=2,
            initial_delay=0.0,
            poll_interval=0.0,
            request_fn=fake_zero_interval_404,
        )
        self.assertEqual(zero_stats["scanned"], 70)
        self.assertEqual(zero_interval_calls, 2)

        # Explicit terminal failure status fails immediately without burning remaining polls.
        fail_sleeps: list[float] = []
        with self.assertRaises(RuntimeError) as fail_ctx:
            virustotal_release.await_analysis(
                "bad-id",
                "test-key",
                expected_digest=digest,
                attempts=5,
                initial_delay=0.0,
                poll_interval=5.0,
                sleep_fn=fail_sleeps.append,
                request_fn=lambda *_a, **_k: (200, {"data": {"attributes": {"status": "failed"}}}),
            )
        self.assertEqual(fail_sleeps, [])
        self.assertIn("failed", str(fail_ctx.exception).lower())

    def test_partial_scan_positive_detection_is_never_discarded(self) -> None:
        # Even with < min_engines, malicious > 0 must be returned as a detection, not rejected/re-uploaded.
        partial_det = virustotal_release.evaluate_vt_stats(
            {"malicious": 2, "suspicious": 0, "undetected": 1, "harmless": 0},
            min_engines=10,
        )
        self.assertEqual(partial_det["malicious"], 2)
        self.assertEqual(partial_det["scanned"], 3)

        digest = "3" * 64
        calls: list[tuple[str, str]] = []

        def fake_existing_det(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            calls.append((method, path))
            return (
                200,
                {
                    "data": {
                        "id": digest,
                        "attributes": {
                            "sha256": digest,
                            "last_analysis_stats": {"malicious": 1, "suspicious": 0, "undetected": 2, "harmless": 0},
                        },
                    }
                },
            )

        stats, source = virustotal_release.scan_dll(
            dll_bytes=b"dll",
            dll_name="PlayableHivers.dll",
            digest=digest,
            api_key="test-key",
            request_fn=fake_existing_det,
        )
        self.assertEqual(source, "existing-report")
        self.assertEqual(stats["malicious"], 1)
        self.assertEqual(calls, [("GET", f"/files/{digest}")])

    def test_vt_request_429_default_backoff_crosses_60s_and_retries_mid_body_oserror_and_validates_upload_host(
        self,
    ) -> None:
        sleeps: list[float] = []

        def always_429(req, timeout=60):
            raise urllib.error.HTTPError(req.full_url, 429, "Too Many Requests", hdrs={}, fp=io.BytesIO(b""))

        with self.assertRaises(RuntimeError):
            virustotal_release.vt_request(
                "GET",
                "/files/abc",
                "vt-key",
                max_retries=3,
                sleep_fn=sleeps.append,
                opener=always_429,
            )
        self.assertGreaterEqual(sum(sleeps), 60.0)

        # Mid-body ConnectionResetError triggers retry.
        body_attempts = 0

        class FlakyBodyResponse:
            status = 200

            def read(self) -> bytes:
                nonlocal body_attempts
                body_attempts += 1
                if body_attempts == 1:
                    raise ConnectionResetError("connection reset by peer")
                return b'{"data": {"ok": true}}'

            def __enter__(self) -> "FlakyBodyResponse":
                return self

            def __exit__(self, *_a: object) -> None:
                return None

        status, payload = virustotal_release.vt_request(
            "GET",
            "/files/abc",
            "vt-key",
            sleep_fn=lambda _s: None,
            opener=lambda _req, timeout=60: FlakyBodyResponse(),
        )
        self.assertEqual(status, 200)
        self.assertEqual(payload, {"data": {"ok": True}})
        self.assertEqual(body_attempts, 2)

        # Untrusted upload_url host is rejected before sending x-apikey.
        with mock.patch.object(virustotal_release, "DIRECT_UPLOAD_MAX_BYTES", 4):
            with self.assertRaises(RuntimeError) as host_ctx:
                virustotal_release.submit_file(
                    b"12345",
                    "PlayableHivers.dll",
                    "vt-key",
                    request_fn=lambda *_a, **_k: (200, {"data": "https://evil.example.com/steal"}),
                )
        self.assertIn("virustotal.com", str(host_ctx.exception).lower())

    def test_main_live_whitespace_key_fails_closed_error_writes_outputs_and_skips_noop_edit(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            zip_path, zip_sha, contents_sha = test_release_scripts.build_valid_release_artifacts(
                root, version="0.2.1"
            )

            # Whitespace-only API key in live mode WITHOUT --skip-if-unconfigured must fail closed (rc=1).
            gh_out_ws = root / "out_ws.txt"
            with mock.patch.dict(
                os.environ,
                {"VIRUSTOTAL_API_KEY": "   \n", "GITHUB_OUTPUT": str(gh_out_ws)},
                clear=False,
            ):
                with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
                    rc_ws = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                        ]
                    )
            self.assertEqual(rc_ws, 1)
            ws_text = gh_out_ws.read_text(encoding="utf-8")
            self.assertIn("vt_status=error", ws_text)
            self.assertIn("dll_sha256=", ws_text)

            # With --skip-if-unconfigured, empty/whitespace key skips cleanly (rc=0).
            gh_out_skip = root / "out_skip.txt"
            with mock.patch.dict(
                os.environ,
                {"VIRUSTOTAL_API_KEY": "   ", "GITHUB_OUTPUT": str(gh_out_skip)},
                clear=False,
            ):
                with redirect_stdout(io.StringIO()):
                    rc_skip = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                            "--skip-if-unconfigured",
                        ]
                    )
            self.assertEqual(rc_skip, 0)
            self.assertIn("vt_status=skipped", gh_out_skip.read_text(encoding="utf-8"))

            # Timeout/scan failure still writes dll_sha256, vt_report_url, vt_status=error, and vt_detail.
            gh_out_err = root / "out_err.txt"
            with (
                mock.patch.dict(
                    os.environ,
                    {"VIRUSTOTAL_API_KEY": "valid-key", "GITHUB_OUTPUT": str(gh_out_err)},
                    clear=False,
                ),
                mock.patch.object(virustotal_release, "scan_dll", side_effect=TimeoutError("timed out | queued")),
            ):
                with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
                    rc_err = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                        ]
                    )
            self.assertEqual(rc_err, 1)
            err_text = gh_out_err.read_text(encoding="utf-8")
            self.assertIn("vt_status=error", err_text)
            self.assertIn("vt_report_url=https://www.virustotal.com/gui/file/", err_text)
            self.assertIn("timed out", err_text)

            # No-op release edit is skipped when release body already matches.
            with redirect_stdout(io.StringIO()):
                _, digest, dll_name = virustotal_release.extract_verified_dll(
                    zip_path, zip_sha, contents_sha, "v0.2.1"
                )
            existing_section = virustotal_release.format_vt_section(
                dll_name,
                digest,
                {"malicious": 0, "suspicious": 0, "undetected": 68, "harmless": 4, "scanned": 72},
                f"https://www.virustotal.com/gui/file/{digest}/detection",
            )
            already_annotated = "## [0.2.1]\n\n" + existing_section + "\n"
            gh_calls: list[tuple[str, ...]] = []

            def fake_noop_gh(*args: str, input_text: str | None = None) -> str:
                gh_calls.append(args)
                if args[:2] == ("release", "view"):
                    return json.dumps({"body": already_annotated})
                raise AssertionError(f"Should not have called gh {args}")

            with (
                mock.patch.dict(
                    os.environ,
                    {
                        "VIRUSTOTAL_API_KEY": "valid-key",
                        "GITHUB_REPOSITORY": "GardenGoblin-Kenshi-Mods/Playable-Hivers",
                    },
                    clear=False,
                ),
                mock.patch.object(
                    virustotal_release,
                    "scan_dll",
                    return_value=(
                        {"malicious": 0, "suspicious": 0, "undetected": 68, "harmless": 4, "scanned": 72},
                        "existing-report",
                    ),
                ),
                mock.patch.object(virustotal_release, "run_gh", side_effect=fake_noop_gh),
            ):
                with redirect_stdout(io.StringIO()):
                    rc_noop = virustotal_release.main(
                        [
                            "--zip",
                            str(zip_path),
                            "--zip-sha",
                            str(zip_sha),
                            "--contents-sha",
                            str(contents_sha),
                            "--tag",
                            "v0.2.1",
                        ]
                    )
            self.assertEqual(rc_noop, 0)
            self.assertEqual([c[:2] for c in gh_calls], [("release", "view")])

            # Invalid CLI bounds (--min-engines 0) rejected.
            with redirect_stdout(io.StringIO()), redirect_stderr(io.StringIO()):
                rc_bounds = virustotal_release.main(
                    [
                        "--zip",
                        str(zip_path),
                        "--zip-sha",
                        str(zip_sha),
                        "--contents-sha",
                        str(contents_sha),
                        "--tag",
                        "v0.2.1",
                        "--min-engines",
                        "0",
                        "--dry-run",
                    ]
                )
            self.assertEqual(rc_bounds, 1)

    def test_force_rescan_never_falls_back_to_stale_file_report_and_corrupt_stats_fail_fast(self) -> None:
        digest = "4" * 64
        calls: list[tuple[str, str]] = []
        poll_num = 0

        def fake_rescan_flush_race(method: str, path: str, _key: str, **_kwargs: object) -> tuple[int, dict]:
            nonlocal poll_num
            calls.append((method, path))
            if method == "POST" and path == f"/files/{digest}/analyse":
                return (200, {"data": {"id": "fresh-rescan"}})
            if method == "GET" and path == "/analyses/fresh-rescan":
                poll_num += 1
                if poll_num == 1:
                    return (
                        200,
                        {
                            "data": {
                                "attributes": {
                                    "status": "completed",
                                    "stats": {"malicious": 0, "suspicious": 0, "undetected": 0, "harmless": 0},
                                }
                            }
                        },
                    )
                return (
                    200,
                    {
                        "data": {
                            "attributes": {
                                "status": "completed",
                                "stats": {"malicious": 0, "suspicious": 0, "undetected": 71, "harmless": 1},
                            }
                        }
                    },
                )
            if method == "GET" and path == f"/files/{digest}":
                raise AssertionError("force_rescan must NOT fall back to stale GET /files/{digest}!")
            raise AssertionError(f"Unexpected request: {method} {path}")

        stats, source = virustotal_release.scan_dll(
            dll_bytes=b"dll",
            dll_name="PlayableHivers.dll",
            digest=digest,
            api_key="test-key",
            force_rescan=True,
            initial_delay=0.0,
            poll_interval=0.0,
            poll_attempts=2,
            sleep_fn=lambda _s: None,
            request_fn=fake_rescan_flush_race,
        )
        self.assertEqual(source, "rescan-analysis")
        self.assertEqual(stats["scanned"], 72)
        self.assertEqual(
            calls,
            [
                ("POST", f"/files/{digest}/analyse"),
                ("GET", "/analyses/fresh-rescan"),
                ("GET", "/analyses/fresh-rescan"),
            ],
        )

        # Schema-corrupted stats (malicious: "2") must fail closed immediately in both lookup and await_analysis.
        with self.assertRaises(ValueError):
            virustotal_release.lookup_existing_report(
                digest,
                "test-key",
                request_fn=lambda *_a, **_k: (
                    200,
                    {
                        "data": {
                            "id": digest,
                            "attributes": {
                                "sha256": digest,
                                "last_analysis_stats": {
                                    "malicious": "2",
                                    "suspicious": 0,
                                    "undetected": 60,
                                    "harmless": 0,
                                },
                            },
                        }
                    },
                ),
            )

        corrupt_sleeps: list[float] = []
        with self.assertRaises(ValueError):
            virustotal_release.await_analysis(
                "corrupt-id",
                "test-key",
                expected_digest=digest,
                attempts=5,
                initial_delay=0.0,
                poll_interval=5.0,
                sleep_fn=corrupt_sleeps.append,
                request_fn=lambda method, path, *_a, **_k: (
                    (
                        200,
                        {
                            "data": {
                                "attributes": {
                                    "status": "completed",
                                    "stats": {"malicious": "2", "suspicious": 0, "undetected": 60, "harmless": 0},
                                }
                            }
                        },
                    )
                    if path == "/analyses/corrupt-id"
                    else (_ for _ in ()).throw(AssertionError("Corrupt stats must not fall back to /files!"))
                ),
            )
        self.assertEqual(corrupt_sleeps, [])

    def test_request_rescan_sends_no_body_and_no_form_content_type(self) -> None:
        digest = "5" * 64
        captured_reqs: list[object] = []

        def fake_urlopen(req, timeout=60):
            captured_reqs.append(req)
            return FakeHttpResponse({"data": {"id": "rescan-ok"}})

        analysis_id = virustotal_release.request_rescan(
            digest,
            "vt-key",
            request_fn=lambda method, path, key, **kw: virustotal_release.vt_request(
                method, path, key, opener=fake_urlopen, **kw
            ),
        )
        self.assertEqual(analysis_id, "rescan-ok")
        self.assertEqual(len(captured_reqs), 1)
        req = captured_reqs[0]
        self.assertIsNone(req.data)
        self.assertIsNone(req.get_header("Content-type"))


if __name__ == "__main__":
    unittest.main()
