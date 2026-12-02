#!/usr/bin/env python3
"""Helpers for idempotent Docusaurus release snapshots and safe Dev/Pages builds."""

from __future__ import annotations

import argparse
import json
import re
import shutil
import sys
from pathlib import Path

SEMVER_RE = re.compile(
    r"^(?P<major>0|[1-9]\d*)\.(?P<minor>0|[1-9]\d*)\.(?P<patch>0|[1-9]\d*)"
    r"(?:-(?P<prerelease>[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$"
)

DEV_SITE_FILES = (
    "package.json",
    "package-lock.json",
    "docusaurus.config.ts",
    "sidebars.ts",
    "tsconfig.json",
)
DEV_SITE_DIRS = (
    "docs",
    "src",
    "static",
)
VERSIONED_DIRS = (
    "versioned_docs",
    "versioned_sidebars",
)


class SnapshotIntegrityError(RuntimeError):
    """Raised when Docusaurus version metadata and directories are out of sync."""


def normalize_version(raw: str) -> str:
    """Strip an optional leading 'v' and validate SemVer X.Y.Z[-prerelease]."""
    cleaned = raw.strip()
    if cleaned.startswith("v"):
        cleaned = cleaned[1:]
    if not cleaned or not SEMVER_RE.match(cleaned):
        raise ValueError(f"Invalid semantic version tag: {raw!r}")
    return cleaned


def _semver_sort_key(version: str) -> tuple[int, int, int, int, tuple[tuple[int, int | str], ...]]:
    match = SEMVER_RE.match(version)
    if not match:
        raise ValueError(f"Invalid semantic version in versions.json: {version!r}")
    major = int(match.group("major"))
    minor = int(match.group("minor"))
    patch = int(match.group("patch"))
    prerelease = match.group("prerelease")
    if prerelease is None:
        return (major, minor, patch, 1, ())
    parts: list[tuple[int, int | str]] = []
    for part in prerelease.split("."):
        if part.isdigit():
            parts.append((0, int(part)))
        else:
            parts.append((1, part))
    return (major, minor, patch, 0, tuple(parts))


def sort_versions(versions: list[str]) -> list[str]:
    """Deduplicate and sort SemVer strings newest-first."""
    unique = {normalize_version(v) for v in versions}
    return sorted(unique, key=_semver_sort_key, reverse=True)


def _read_versions_json(docs_site: Path) -> list[str]:
    versions_file = docs_site / "versions.json"
    if not versions_file.exists():
        return []
    data = json.loads(versions_file.read_text(encoding="utf-8"))
    if not isinstance(data, list) or not all(isinstance(v, str) for v in data):
        raise SnapshotIntegrityError(f"Invalid versions.json structure: {versions_file}")
    return data


def _write_versions_json(docs_site: Path, versions: list[str]) -> None:
    ordered = sort_versions(versions)
    (docs_site / "versions.json").write_text(
        json.dumps(ordered, indent=2) + "\n", encoding="utf-8"
    )


def check_snapshot(docs_site: Path, raw_version: str) -> str:
    """Return 'exists' or 'absent'; raise SnapshotIntegrityError on partial state."""
    version = normalize_version(raw_version)
    versions = _read_versions_json(docs_site)
    in_json = version in versions
    docs_dir = docs_site / "versioned_docs" / f"version-{version}"
    sidebar_file = docs_site / "versioned_sidebars" / f"version-{version}-sidebars.json"
    has_docs = docs_dir.is_dir()
    has_sidebar = sidebar_file.is_file()

    if in_json and has_docs and has_sidebar:
        return "exists"
    if not in_json and not has_docs and not has_sidebar:
        return "absent"
    raise SnapshotIntegrityError(
        f"Partial snapshot state for {version}: "
        f"in_versions_json={in_json}, has_versioned_docs={has_docs}, has_versioned_sidebar={has_sidebar}"
    )


def _copy_combined_site(main_docs_site: Path, source_docs_site: Path, out_dir: Path) -> None:
    """Stage source Dev/app files from source_docs_site with snapshots from main_docs_site."""
    if out_dir.exists():
        shutil.rmtree(out_dir)
    out_dir.mkdir(parents=True)

    for filename in DEV_SITE_FILES:
        src = source_docs_site / filename
        if src.is_file():
            shutil.copy2(src, out_dir / filename)

    for dirname in DEV_SITE_DIRS:
        src = source_docs_site / dirname
        if src.is_dir():
            shutil.copytree(src, out_dir / dirname)

    versions_file = main_docs_site / "versions.json"
    if versions_file.is_file():
        shutil.copy2(versions_file, out_dir / "versions.json")

    for dirname in VERSIONED_DIRS:
        src = main_docs_site / dirname
        if src.is_dir():
            shutil.copytree(src, out_dir / dirname)


def prepare_dev_build(main_docs_site: Path, dev_docs_site: Path, out_dir: Path) -> None:
    """Prepare a Dev Pages build using dev_docs_site's Dev docs + main's released snapshots."""
    _copy_combined_site(main_docs_site, dev_docs_site, out_dir)


def prepare_tag_snapshot(main_docs_site: Path, tag_docs_site: Path, out_dir: Path) -> None:
    """Prepare a workspace using tag_docs_site's docs + main's existing snapshots for docs:version."""
    _copy_combined_site(main_docs_site, tag_docs_site, out_dir)


def sync_snapshot_to_main(built_docs_site: Path, main_docs_site: Path, raw_version: str) -> bool:
    """Persist only the newly generated version snapshot into main_docs_site.

    Returns True if files were written, or False if the version already exists on main.
    Never overwrites an existing immutable snapshot or touches main's Dev docs/.
    """
    version = normalize_version(raw_version)
    state = check_snapshot(main_docs_site, version)
    if state == "exists":
        return False

    built_state = check_snapshot(built_docs_site, version)
    if built_state != "exists":
        raise SnapshotIntegrityError(
            f"Built workspace is missing complete snapshot for {version} (state={built_state})"
        )

    src_docs = built_docs_site / "versioned_docs" / f"version-{version}"
    dst_docs = main_docs_site / "versioned_docs" / f"version-{version}"
    dst_docs.parent.mkdir(parents=True, exist_ok=True)
    shutil.copytree(src_docs, dst_docs)

    src_sidebar = built_docs_site / "versioned_sidebars" / f"version-{version}-sidebars.json"
    dst_sidebar = main_docs_site / "versioned_sidebars" / f"version-{version}-sidebars.json"
    dst_sidebar.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src_sidebar, dst_sidebar)

    existing_versions = _read_versions_json(main_docs_site)
    _write_versions_json(main_docs_site, [*existing_versions, version])
    return True


def _build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)

    p_norm = sub.add_parser("normalize-version")
    p_norm.add_argument("tag")

    p_check = sub.add_parser("check-snapshot")
    p_check.add_argument("--docs-site", type=Path, required=True)
    p_check.add_argument("--version", required=True)

    p_dev = sub.add_parser("prepare-dev-build")
    p_dev.add_argument("--main-docs-site", type=Path, required=True)
    p_dev.add_argument("--dev-docs-site", type=Path, required=True)
    p_dev.add_argument("--out-dir", type=Path, required=True)

    p_tag = sub.add_parser("prepare-tag-snapshot")
    p_tag.add_argument("--main-docs-site", type=Path, required=True)
    p_tag.add_argument("--tag-docs-site", type=Path, required=True)
    p_tag.add_argument("--out-dir", type=Path, required=True)

    p_sync = sub.add_parser("sync-snapshot-to-main")
    p_sync.add_argument("--built-docs-site", type=Path, required=True)
    p_sync.add_argument("--main-docs-site", type=Path, required=True)
    p_sync.add_argument("--version", required=True)

    p_sort = sub.add_parser("sort-versions")
    p_sort.add_argument("--docs-site", type=Path, required=True)

    return parser


def main(argv: list[str] | None = None) -> int:
    parser = _build_parser()
    args = parser.parse_args(argv)

    try:
        if args.command == "normalize-version":
            print(normalize_version(args.tag))
            return 0
        if args.command == "check-snapshot":
            print(check_snapshot(args.docs_site, args.version))
            return 0
        if args.command == "prepare-dev-build":
            prepare_dev_build(args.main_docs_site, args.dev_docs_site, args.out_dir)
            return 0
        if args.command == "prepare-tag-snapshot":
            prepare_tag_snapshot(args.main_docs_site, args.tag_docs_site, args.out_dir)
            return 0
        if args.command == "sync-snapshot-to-main":
            changed = sync_snapshot_to_main(
                args.built_docs_site, args.main_docs_site, args.version
            )
            print("updated" if changed else "already-exists")
            return 0
        if args.command == "sort-versions":
            versions = _read_versions_json(args.docs_site)
            if versions:
                _write_versions_json(args.docs_site, versions)
            return 0
    except (ValueError, SnapshotIntegrityError) as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 2
    return 1


if __name__ == "__main__":
    raise SystemExit(main())
