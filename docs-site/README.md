# Playable Hivers Documentation Site (`docs-site/`)

This directory contains the player-facing [Docusaurus](https://docusaurus.io/) wiki for **Playable Hivers**, deployed to GitHub Pages at `https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/`.

It is intentionally isolated from the C# mod build (`src/`, `tools/`, and the root `flake.nix`).

## Local development

### Option 1: Solo Nix flake (recommended on Linux / macOS / WSL2)

`docs-site/flake.nix` is a standalone Nix flake pinned separately from the root C# mod build flake, providing Node.js 22 LTS without pulling the .NET SDK:

```bash
cd docs-site
nix develop            # or: nix develop .#docs
npm ci
npm run start
```

Or launch directly with the convenience app:

```bash
nix run ./docs-site#docs
```

If you use [direnv](https://direnv.net/), `docs-site/.envrc` contains `use flake` — run `direnv allow` inside `docs-site/`.

Docusaurus serves locally with hot reload at `http://localhost:3000/Playable-Hivers/`.

### Option 2: Plain Node.js and npm (no Nix required)

With Node.js 22+ installed locally:

```bash
cd docs-site
npm ci
npm run start
```

### Production build & link check

```bash
cd docs-site
npm ci
npm run build
```

Broken links, broken anchors, broken Markdown links, invalid MDX, and missing colocated assets fail the build (`onBrokenLinks: 'throw'`, `onBrokenAnchors: 'throw'`).

## Versioning & asset rules

- **`docs-site/docs/`** is the permanent **Dev** documentation (`current`).
- **Release snapshots** (`versioned_docs/`, `versioned_sidebars/`, `versions.json`) are created automatically by `.github/workflows/docs-deploy.yml` from each Release Please release tag (`refs/tags/vX.Y.Z`) — including every major, minor, and patch release.
- Once at least one release exists in `versions.json`, the latest stable release is automatically served as the default landing documentation at `/Playable-Hivers/`, while `Dev` remains publicly selectable at `/Playable-Hivers/dev/`.
- **Colocate content images/assets inside `docs-site/docs/`** (for example `docs-site/docs/_assets/`) and reference them with relative Markdown paths. Docusaurus copies colocated assets into `versioned_docs/version-<ver>/` when snapshotting a release so historical versions never break or silently pull newer Dev images. Only site-wide chrome (like the navbar logo/favicon) belongs in `docs-site/static/`.
- **Converting screenshots from `assets/screenshots/`:** Drop curated PNG/JPG screenshots into `assets/screenshots/` and convert them to compressed WebP under `docs-site/docs/_assets/screenshots/` via:
  ```bash
  nix run ./docs-site#sync-screenshots
  # or inside the docs shell / with cwebp, ffmpeg, or ImageMagick installed:
  cd docs-site && npm run sync-screenshots
  ```
  Pass `--clean` to prune stale `.webp` files whose source was removed, `--force` to re-encode unchanged files, or `--quality <0-100>` / `--max-width <px>` to customize output.
- **Never edit frozen snapshots under `versioned_docs/`** to reflect upcoming Dev changes; update `docs-site/docs/` in the same PR as gameplay or setting changes.
