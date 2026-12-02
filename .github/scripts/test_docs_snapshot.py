"""Unit tests for .github/scripts/docs_snapshot.py."""

from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPTS_DIR = Path(__file__).resolve().parent
if str(SCRIPTS_DIR) not in sys.path:
    sys.path.insert(0, str(SCRIPTS_DIR))

import docs_snapshot  # noqa: E402


def _make_docs_site(
    root: Path,
    *,
    overview_text: str = "dev overview",
    versions: list[str] | None = None,
    version_contents: dict[str, str] | None = None,
) -> Path:
    docs_site = root / "docs-site"
    (docs_site / "docs" / "getting-started").mkdir(parents=True)
    (docs_site / "docs" / "_assets").mkdir(parents=True)
    (docs_site / "src" / "css").mkdir(parents=True)
    (docs_site / "static" / "img").mkdir(parents=True)

    (docs_site / "package.json").write_text('{"name":"test"}\n', encoding="utf-8")
    (docs_site / "package-lock.json").write_text('{"lockfileVersion":3}\n', encoding="utf-8")
    (docs_site / "docusaurus.config.ts").write_text("export default {};\n", encoding="utf-8")
    (docs_site / "sidebars.ts").write_text("export default {};\n", encoding="utf-8")
    (docs_site / "tsconfig.json").write_text("{}\n", encoding="utf-8")
    (docs_site / "src" / "css" / "custom.css").write_text("/* css */\n", encoding="utf-8")
    (docs_site / "static" / "img" / "logo.svg").write_text("<svg/>\n", encoding="utf-8")
    (docs_site / "docs" / "getting-started" / "overview.md").write_text(
        overview_text, encoding="utf-8"
    )
    (docs_site / "docs" / "_assets" / "banner.txt").write_text(
        f"asset:{overview_text}", encoding="utf-8"
    )

    if versions is not None:
        (docs_site / "versions.json").write_text(
            json.dumps(versions, indent=2) + "\n", encoding="utf-8"
        )
        for ver in versions:
            vdir = docs_site / "versioned_docs" / f"version-{ver}" / "getting-started"
            vdir.mkdir(parents=True, exist_ok=True)
            text = (version_contents or {}).get(ver, f"snapshot {ver}")
            (vdir / "overview.md").write_text(text, encoding="utf-8")
            sdir = docs_site / "versioned_sidebars"
            sdir.mkdir(parents=True, exist_ok=True)
            (sdir / f"version-{ver}-sidebars.json").write_text("{}\n", encoding="utf-8")

    return docs_site


class DocsSnapshotTests(unittest.TestCase):
    def test_normalize_version_strips_leading_v_and_validates_semver(self) -> None:
        self.assertEqual(docs_snapshot.normalize_version("v0.1.0"), "0.1.0")
        self.assertEqual(docs_snapshot.normalize_version("1.2.3"), "1.2.3")
        self.assertEqual(docs_snapshot.normalize_version("v1.2.3-rc.1"), "1.2.3-rc.1")

        for bad in ["", "  ", "v1.2", "../0.1.0", "0.1.0/../../etc", "dev", "latest"]:
            with self.assertRaises(ValueError, msg=f"expected error for {bad!r}"):
                docs_snapshot.normalize_version(bad)

    def test_sort_versions_orders_semver_descending_without_duplicates(self) -> None:
        ordered = docs_snapshot.sort_versions(
            ["0.1.0", "1.2.0", "1.2.1", "0.2.0", "1.2.0", "1.10.0", "1.2.1-beta.1"]
        )
        self.assertEqual(
            ordered,
            ["1.10.0", "1.2.1", "1.2.1-beta.1", "1.2.0", "0.2.0", "0.1.0"],
        )

    def test_check_snapshot_absent_present_and_partial_corruption(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            site = _make_docs_site(root, versions=["0.1.0"])

            self.assertEqual(docs_snapshot.check_snapshot(site, "0.2.0"), "absent")
            self.assertEqual(docs_snapshot.check_snapshot(site, "0.1.0"), "exists")

            # Partial state (directory exists without versions.json entry) must fail closed.
            (site / "versioned_docs" / "version-0.3.0").mkdir(parents=True)
            with self.assertRaises(docs_snapshot.SnapshotIntegrityError):
                docs_snapshot.check_snapshot(site, "0.3.0")

    def test_prepare_dev_build_preserves_main_snapshots_and_uses_branch_dev_docs(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            main_site = _make_docs_site(
                root / "main",
                overview_text="main dev",
                versions=["0.2.0", "0.1.0"],
                version_contents={"0.2.0": "stable 0.2.0", "0.1.0": "stable 0.1.0"},
            )
            # Feature branch is older and lacks 0.2.0 snapshot, but edits Dev docs.
            branch_site = _make_docs_site(
                root / "branch",
                overview_text="feature branch dev",
                versions=["0.1.0"],
                version_contents={"0.1.0": "stale branch copy"},
            )
            out = root / "combined"

            docs_snapshot.prepare_dev_build(main_site, branch_site, out)

            self.assertEqual(
                (out / "docs" / "getting-started" / "overview.md").read_text(encoding="utf-8"),
                "feature branch dev",
            )
            self.assertEqual(
                json.loads((out / "versions.json").read_text(encoding="utf-8")),
                ["0.2.0", "0.1.0"],
            )
            self.assertEqual(
                (
                    out / "versioned_docs" / "version-0.2.0" / "getting-started" / "overview.md"
                ).read_text(encoding="utf-8"),
                "stable 0.2.0",
            )
            self.assertEqual(
                (
                    out / "versioned_docs" / "version-0.1.0" / "getting-started" / "overview.md"
                ).read_text(encoding="utf-8"),
                "stable 0.1.0",
            )

    def test_prepare_tag_snapshot_uses_tag_docs_and_main_existing_snapshots(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            main_site = _make_docs_site(
                root / "main",
                overview_text="newer main dev changes",
                versions=["0.1.0"],
                version_contents={"0.1.0": "immutable 0.1.0"},
            )
            tag_site = _make_docs_site(
                root / "tag",
                overview_text="exact v0.2.0 tag docs",
                versions=None,
            )
            out = root / "tag-work"

            docs_snapshot.prepare_tag_snapshot(main_site, tag_site, out)

            self.assertEqual(
                (out / "docs" / "getting-started" / "overview.md").read_text(encoding="utf-8"),
                "exact v0.2.0 tag docs",
            )
            self.assertEqual(
                json.loads((out / "versions.json").read_text(encoding="utf-8")),
                ["0.1.0"],
            )
            self.assertEqual(
                (
                    out / "versioned_docs" / "version-0.1.0" / "getting-started" / "overview.md"
                ).read_text(encoding="utf-8"),
                "immutable 0.1.0",
            )

    def test_sync_snapshot_to_main_persists_only_new_version_and_refuses_overwrite(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            main_site = _make_docs_site(
                root / "main",
                overview_text="newer main dev must stay untouched",
                versions=["0.1.0"],
                version_contents={"0.1.0": "immutable 0.1.0"},
            )
            built_site = _make_docs_site(
                root / "built",
                overview_text="tag v0.2.0 docs",
                versions=["0.2.0", "0.1.0"],
                version_contents={"0.2.0": "immutable 0.2.0", "0.1.0": "immutable 0.1.0"},
            )

            changed = docs_snapshot.sync_snapshot_to_main(built_site, main_site, "0.2.0")
            self.assertTrue(changed)
            # Main's Dev docs must NOT be overwritten by tag docs.
            self.assertEqual(
                (main_site / "docs" / "getting-started" / "overview.md").read_text(
                    encoding="utf-8"
                ),
                "newer main dev must stay untouched",
            )
            # New 0.2.0 snapshot is persisted alongside 0.1.0.
            self.assertEqual(
                json.loads((main_site / "versions.json").read_text(encoding="utf-8")),
                ["0.2.0", "0.1.0"],
            )
            self.assertEqual(
                (
                    main_site
                    / "versioned_docs"
                    / "version-0.2.0"
                    / "getting-started"
                    / "overview.md"
                ).read_text(encoding="utf-8"),
                "immutable 0.2.0",
            )

            # Re-running for an already-persisted version is a safe idempotent no-op.
            (
                built_site
                / "versioned_docs"
                / "version-0.2.0"
                / "getting-started"
                / "overview.md"
            ).write_text("tampered overwrite attempt", encoding="utf-8")
            changed_again = docs_snapshot.sync_snapshot_to_main(built_site, main_site, "0.2.0")
            self.assertFalse(changed_again)
            self.assertEqual(
                (
                    main_site
                    / "versioned_docs"
                    / "version-0.2.0"
                    / "getting-started"
                    / "overview.md"
                ).read_text(encoding="utf-8"),
                "immutable 0.2.0",
            )


if __name__ == "__main__":
    unittest.main()
