# Agent notes — Playable Hivers

- Prefer project-wide skills if this mod is checked out as part of a superproject.
- Treat `docs/behaviors.md` as the behavioral North Star; update it alongside any behavior change, verify against its Verification Matrix, and keep `README.md` (`## Features`) synchronized with `.copier-answers.yml`.
- Keep all 9 `locale/*/LC_MESSAGES/playable-hivers.po` catalogs synchronized whenever player-facing English text changes (settings, menus, notices, task bars, or `ShownText` records). Make surgical, diff-only edits to added/changed/removed `msgid` entries — never bulk-regenerate `.po` files or overwrite untouched community translations (keep `(Community — @handle)` attribution intact, match existing glossary/tone, and tag any AI-generated delta in a community locale with `#. AI-generated delta — community review welcome`, never `#, fuzzy`).
- Keep gameplay logic in `src/`; keep **all** third-party compatibility `.cs` files strictly under `src/compatibility/` (`namespace PlayableHivers.Compatibility;`) with matching regression tests under `tests/PlayableHivers.Tests/Compatibility/`; keep packaging in `tools/` and free of `KENSHI_PATH` dependencies so CI succeeds.
- Follow clear, domain-accurate C# naming (keep Meitou terms like `world`, `slot`, `cold`, `lastingId`; avoid cryptic single-letter indices like `k` or ambiguous names like `run`; follow Factory `docs/coding-style.md` when working in the superproject).
- Keep documentation links standalone-repo-safe (no monorepo-relative `../<sibling>/...` paths or placeholder store URLs).
- Run local verification tests with `MEITOU_CLIENT_ROOT` set via `./tools/test.sh` (not run in GHA CI); after package-affecting changes, run `./tools/package.sh` then `./tools/stage.sh` with `MEITOU_CLIENT_ROOT` and `KENSHI_PATH` set.
- Gate diagnostics behind `MEITOU_PLAYABLE_HIVERS_DEBUG=1`; never spam the player with debug messages.
- Recommended Workshop visual mod: `QueenRetexture.mod` (Southern Hive Queen and Fog Queen). Stage lists it in `mods.cfg`; never softlink that Workshop folder into `$KENSHI_PATH/mods`.
- Do not commit original Kenshi files, Workshop downloads, saves, or credentials.
- Prefer Conventional Commits (`feat:`, `fix:`, …) so `release-please` tracks SemVer releases and `CHANGELOG.md` cleanly.
