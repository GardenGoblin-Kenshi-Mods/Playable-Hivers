## Summary

<!-- Describe what changed and why. -->

## Documentation impact

- [ ] Updated affected Dev wiki pages under `docs-site/docs/` (and `docs/behaviors.md` / `docs/wiki/mod-compatibility.md` if behavior or compatibility changed), keeping optional-mod content strictly inside Compatibility pages.
- [ ] Updated `docs-site/docs/settings/reference.md` for any added, changed, or removed settings.
- [ ] Not applicable — no player-facing gameplay, setting, compatibility, or UX impact *(short rationale below)*.
- [ ] Follow-up screenshots / in-game verification tracked in issue #____ before release.

<!-- If marking Not applicable, briefly explain why: -->

## Localization & testing

- [ ] Surgically updated all 9 `locale/<lang>/LC_MESSAGES/playable-hivers.po` catalogs and localization tests for any added, changed, or removed player-facing English text *(or N/A — no player-facing text changed)*.
- [ ] Ran `./tools/test.sh` (offline tests) — and, if touching `src/compatibility/`, `IModDataPhase`, or `meitou.json` `incompatible`, ran `./tools/test.sh --workshop`.
