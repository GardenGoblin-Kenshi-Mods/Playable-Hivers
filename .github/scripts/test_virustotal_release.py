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
        # Verified force_rescan skipped GET /files/{digest} and >limit used /files/upload_url.
        self.assertEqual(
            calls,
            [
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


if __name__ == "__main__":
    unittest.main()
