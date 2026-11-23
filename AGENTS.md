# Agent notes — Playable Hivers

- Prefer project-wide skills if this mod is checked out as part of a superproject.
- Keep gameplay logic in `src/`; keep packaging in `tools/`.
- After package-affecting changes, run `./tools/package.sh` then `./tools/stage.sh` with `MEITOU_CLIENT_ROOT` and `KENSHI_PATH` set.
- Gate diagnostics behind `MEITOU_PLAYABLE_HIVERS_DEBUG=1`; never spam the player with debug messages.
- Required Workshop dependency: `QueenRetexture.mod` (Southern Hive Queen and Fog Queen). Stage lists it in `mods.cfg`; do not softlink that Workshop item into `$KENSHI_PATH/mods`.
- Do not commit original Kenshi files, Workshop downloads, saves, or credentials.
- Template tip (v0.2.0): prefer Conventional Commits and keep player-facing release notes in CHANGELOG.md.
- Template tip (v0.2.1): document load-order assumptions in `docs/package.md` (acceptance brief).
- Template tip (v0.3.0): when `include_release_please` is on, let release-please open the release PR; merge it to tag and publish the GitHub Release (see skill `meitou-mod-release-please`).
