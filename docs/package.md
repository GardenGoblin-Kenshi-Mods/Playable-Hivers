# Playable Hivers — package, staging, and debug

## Acceptance brief

Authoritative player-visible behaviors, edge cases, and the verification matrix live in [`docs/behaviors.md`](behaviors.md). Mod-specific implementation invariants live in [`docs/implementation-notes.md`](implementation-notes.md).

## Package

- **Classification:** Meitou C# code mod (`apiVersion` 9).
- **Meitou `gameVersion`:** `>=0.35.0` (`meitou.json`; minimum version, no routine upper bound).

### Requirements & dependencies

- **[Meitou Client](https://github.com/VlcekM/MeitouClient)**: requires `gameVersion` `>=0.35.0`.
- Recommended: **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, Workshop `1737749536`) — optional at runtime for Southern/Deadhive Queen visuals (load-order-independent with `PlayableHivers.mod`; falls back to Western Queen visuals if absent).
### Optional Compatibility Layers
- Built-in, load-order-independent compatibility for **27 Hiver Workshop mods & companion patches** — see [`docs/wiki/mod-compatibility.md`](wiki/mod-compatibility.md).
- **[Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)** — optional compatibility patch; provides Southern/Fog/Queen child counterparts and child births when Kenshi Kids is also installed.

Staging load order (`tools/stage.sh` defaults to `-dev` — writing `out/staging/mods.cfg` with `PlayableHivers-dev.mod` and symlinking only `PlayableHivers-dev`, never `QueenRetexture`; pass `--canonical` for unsuffixed `PlayableHivers` / `PlayableHivers.mod`):

```text
QueenRetexture.mod
PlayableHivers-dev.mod
```

### Build and stage (pinned Nix build)

The canonical Linux and GitHub Actions build path uses the pinned offline Nix flake (`flake.nix`, `flake.lock`, `nix/deps.json`). On Windows, run Nix inside **WSL2** (`experimental-features = nix-command flakes`, `sandbox = true`).

Uses a disposable symlink and `out/staging/mods.cfg` only; never edits a player's live `data/mods.cfg`:

```bash
export MEITOU_CLIENT_ROOT=/path/to/MeitouClient
export KENSHI_PATH=/path/to/Kenshi
./tools/package.sh            # builds via pinned Nix flake (or --local-meitou for local MeitouClient)
./tools/verify-reproducibility.sh
./tools/test.sh
./tools/stage.sh
```

- `out/PlayableHivers/` contains `PlayableHivers.mod`, `meitou.json`, `PlayableHivers.dll`, `editor/` (`editor/editor_data_stick_praetorian_fixed.xml`), and `locale/` (compiled in `Release` with `Optimize=true`, `Deterministic=true`, `DebugType=embedded`, `EmbedAllSources=true`, and Source Link).
- `out/PlayableHivers-<version>.zip` is built deterministically by `tools/archive-package.sh`, alongside non-circular `PlayableHivers-<version>.contents.sha256` and `PlayableHivers-<version>.zip.sha256` manifests and `out/PlayableHivers.binlog` (scanned by `tools/check-binlog-secrets.sh`).
- If NuGet dependencies or `.github/meitou-client.ref` change, refresh `nix/deps.json` with `./tools/update-nix-deps.sh`.
- Unit, save/reload integration, and headless behavioral tests (`tests/PlayableHivers.Tests/`) run locally via `./tools/test.sh` (`--offline`, `--mp`, `--workshop`, `--require-workshop`; set `CI=true` locally to enforce strict warnings-as-errors) and automatically in GitHub Actions via `ci/test` (`./tools/test.sh --offline`).

## Release provenance, Nexus Mods & Steam Workshop publishing

- `.github/workflows/release-please.yml` builds with the pinned Nix flake, verifies `PlayableHivers.binlog` is free of secrets/host paths, verifies ZIP allowlist parity, Steam staging, and exact `HEAD` SourceLink SHA before attesting both `out/PlayableHivers/PlayableHivers.dll` and `out/PlayableHivers-<version>.zip` via `actions/attest-build-provenance@v2`, uploads the ZIP, `.sha256` manifests, and `.binlog` to the GitHub Release, injects `**Requires Meitou Client:** \`<gameVersion>\`` under the release title, and links the originating CI run, commit, tag, and `https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/build-verification`.
- Both `.github/workflows/publish-nexus.yml` and `.github/workflows/publish-steam.yml` consume the exact same already-published, immutable GitHub Release ZIP without rebuilding or altering it. Automatic calls from `release-please.yml` are gated on `virus-total` completing cleanly (`success` or `skipped` when `VIRUSTOTAL_API_KEY` is unset; re-run failed jobs or use `workflow_dispatch` with `release_tag` to recover), and check for required environment vars and secrets first so unconfigured store targets skip cleanly; live manual dispatches fail closed on missing credentials or mismatched checksums.
- `.github/workflows/verify-virustotal.yml` runs after `package-release` and gates `publish-nexus` / `publish-steam` (and can also be dispatched standalone on any existing tag without rebuilding). It verifies the downloaded ZIP, `.zip.sha256`, and `.contents.sha256`, checks VirusTotal for an existing completed report by DLL SHA-256 (requesting a rescan via `/files/{sha256}/analyse` when `force_rescan=true` and uploading only on miss), appends an idempotent `### VirusTotal verification` block to the GitHub Release notes when 0 malicious / 0 suspicious detections are returned across verified engines, and fails non-silently on detections or scan errors without altering the release. Configure the optional repository secret `VIRUSTOTAL_API_KEY` to enable automated scanning (automatic `release-please.yml` runs skip cleanly when unset).

### Nexus Mods publishing (`publish-nexus.yml`)

Nexus Mods v3 file uploads update an existing file chain on an already-created mod page, so create the mod page and upload the initial file once on Nexus Mods first, then configure:

- **Repository secret:** `NEXUSMODS_API_KEY` (personal API key from Nexus Mods *Settings → API Keys*).
- **GitHub Actions environment (`nexus_deploy`) variables:** `NEXUSMODS_MOD_ID` and `NEXUSMODS_FILE_ID` (v3 IDs from *Files → Advanced* / *Manage Files → ⋮ → Advanced*).

**Duplicate-version preflight:** Before any live Nexus upload, `.github/scripts/nexus_preflight.py` queries Nexus Mods v3 `GET /v3/mod-files/<NEXUSMODS_FILE_ID>/versions` and fails closed if the target version already exists or if the API cannot be checked reliably.

```bash
# Safe dry-run against the latest published GitHub Release
gh workflow run publish-nexus.yml -R GardenGoblin-Kenshi-Mods/Playable-Hivers

# Live upload for a specific verified release tag
gh workflow run publish-nexus.yml -R GardenGoblin-Kenshi-Mods/Playable-Hivers \
  -f release_tag=v0.3.0 -f dry_run=false
```

### Steam Workshop publishing (`publish-steam.yml`)

Steam Workshop publishing uses a repository-owned SteamCMD wrapper (`.github/scripts/steam-ci.sh`, no third-party publishing action) and a dedicated Steam publishing account authenticated via a cached `config.vdf` session stored in GitHub Actions secrets:

- **Repository secrets:** `STEAM_USERNAME` and `STEAM_CONFIG_VDF` (raw contents of `config.vdf`, no Base64 needed; create/upload via `./tools/steam-login.sh --username <user>` and validate twice on fresh runners via `validate-steam-session.yml`).
- **GitHub Actions environment (`steam_deploy`) variable:** `STEAM_WORKSHOP_ITEM_ID` (nonzero numeric Workshop item ID; blank/`0` rejected on live uploads).
- Routine uploads render `docs/store/steam.md.jinja` from `.copier-answers.yml` into Steam BBCode and auto-diff (`update_description=auto`) against the live Workshop page (falling back to the previous git release tag when private/hidden), omitting `"description"` when unchanged. `title`, `visibility`, and `previewfile` remain omitted by default so manually curated artwork and visibility are never overwritten.

```bash
# Safe dry-run against the latest published GitHub Release (requires no Steam credentials)
gh workflow run publish-steam.yml -R GardenGoblin-Kenshi-Mods/Playable-Hivers

# Live Steam upload (or rollback) for a specific verified release tag
gh workflow run publish-steam.yml -R GardenGoblin-Kenshi-Mods/Playable-Hivers \
  -f release_tag=v0.3.0 -f dry_run=false
```

### VirusTotal release verification (`verify-virustotal.yml`)

VirusTotal verification runs after `package-release` and gates `publish-nexus` and `publish-steam` during `release-please.yml` (skipping cleanly when `VIRUSTOTAL_API_KEY` is unset; re-run failed jobs or dispatch `release-please.yml` with `release_tag` to recover), and can also be run manually on any existing release tag without rebuilding:

- **Repository secret:** `VIRUSTOTAL_API_KEY` (VirusTotal API v3 key).
- Automatic runs query `GET /files/{sha256}` first and reuse an existing completed report for the verified DLL hash (failing closed immediately if detections exist); `force_rescan=true` requests a fresh rescan via `POST /files/{sha256}/analyse` and uploads only on 404 miss. On detections or scan errors, the job fails non-silently and leaves the GitHub Release notes unchanged.

```bash
# Safe dry-run against the latest published GitHub Release (verifies ZIP, checksums, and DLL SHA-256 only)
gh workflow run verify-virustotal.yml -R GardenGoblin-Kenshi-Mods/Playable-Hivers

# Live scan and release-note annotation for a specific tag (uncheck dry_run in GitHub UI, or pass dry_run=false)
gh workflow run verify-virustotal.yml -R GardenGoblin-Kenshi-Mods/Playable-Hivers \
  -f release_tag=v0.2.1 -f dry_run=false
```

## Debug trace & dev console inspector

- Set `MEITOU_PLAYABLE_HIVERS_DEBUG=1` before launching Meitou to log initialization (`language=<code>; translationsLoaded=<bool>`), birth requests, spawn IDs, editor queue/open/close, and post-editor KO commands as `mod       playable-hivers:` lines in Meitou's `log.txt`, and to automatically enable the `All Hivers (Test)` New Game start. Never posts player-facing diagnostic messages.
- In Meitou's dev console, run `ph-fcs [list | all | selected | <filter...> | <recordId>] [--diff] [--export [path]]` to inspect merged Hiver FCS race records live, diff against `BaseGameData`, or export structured JSON (defaults to `AppContext.BaseDirectory`).
