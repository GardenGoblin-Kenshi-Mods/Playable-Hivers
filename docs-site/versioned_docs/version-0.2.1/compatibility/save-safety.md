---
title: Save Safety & Mid-Campaign Mod Removal
description: How Playable Hivers recovers characters if you remove or disable an external Hive mod mid-campaign, and why PlayableHivers.mod itself must stay enabled on active saves.
---

Kenshi normally turns characters into broken empty Greenlander ghosts if a race mod they depend on disappears from `mods.cfg`. Playable Hivers includes an automatic save-recovery layer (`SavedHiverRecoveryPatch`) to protect your campaign when changing optional external Hive mods.

## Upgrading from an earlier Playable Hivers version (sparse version-jump migration)

Playable Hivers uses a **two-stage sparse explicit version-jump migration pipeline** (`SaveMigrationPipeline`, `CurrentSchemaVersion = 1` with schema checkpoint `PHM1` persisted via `IModSaveData` on `HiverCompatNormalizationSystem` under `"compat-normalize"`): non-breaking releases share the same schema checkpoint with full assumed interoperability, and explicit conversion steps execute only when a save crosses a breaking schema version jump. Stage 1 runs statelessly during `SavedCharacters.Read` (remapping retired race/template IDs while loading characters), and Stage 2 runs during `IWorldReady.Ready` after `PHM1` is read.

Saves created on older versions (`v0.1.0`–`v0.1.1`) that stored retired clone race IDs (`34`–`40`, `68`–`70`, or `100`–`224-PlayableHivers.mod`) are upgraded **automatically** during save load onto their canonical direct base/external race IDs (`57770`–`57772`, `42027`/`42031`/`18915`, `1535109`/`1535117`/`1535116`, or the active external mod race ID):

- **Automatic one-time migration notice:** When player-load characters are migrated while loading a save, Playable Hivers records the upgrade in Meitou's `LoadedSave.Notes` (and logs `playable-hivers:` info lines when `MEITOU_PLAYABLE_HIVERS_DEBUG=1`) and posts a localized one-time in-game summary notice (`"Playable Hivers migrated {1} character(s) from legacy cloned Hiver races onto base-game races."`) — distinct from missing-mod recovery alerts. Background roaming platoons streamed later via `SavedPopulation` still migrate and recover cleanly without incrementing player toast counters (and `SlowWorld` drains any stray counters).
- **100% character preservation:** Stats, medical injuries, fitted prosthetics, inventory, and appearance sliders remain completely intact.

## Removing or disabling an optional compatible Hive mod mid-campaign

If you remove an external Hive mod (or companion Queen/Praetorian patch, `QueenRetexture.mod`, or `UnlockedSubraces.mod`) from `mods.cfg`, **or** turn off **`Enable <Hive> compatibility`** in Settings and restart, Playable Hivers intercepts any missing race IDs (including external races, `Pearl Hive Executor` `5007342-Pearl Hive.mod`, `QueenRetexture` Queens `1535101`/`1535099`, `UnlockedSubraces` Queen `1535114`, broken meshless embedded stubs, and retired clone IDs) and missing character templates (`RecordId`s, including external starts, `All Hivers (Test)` characters `260`–`414-PlayableHivers.mod`, and birth templates `71`–`73` / `105`–`229-PlayableHivers.mod`) while loading your save:

| Scenario | What Playable Hivers Does | Character State Preserved |
| --- | --- | --- |
| **Toggled `Enable <Hive> compatibility` Off** *(external mod still installed)* | Direct-race (`v0.2.0+`) characters already hold the external mod's native source race ID, while any legacy `v0.1.x` clone IDs (`100`–`224-PlayableHivers.mod`) recover cleanly back onto the external mod's source race ID (validating the record has a real mesh) and missing birth templates fall back to built-in templates. | **100%** — stats, injuries, fitted prosthetics, inventory, and appearance sliders intact. |
| **Removed external mod or companion patch from `mods.cfg`** | Maps each affected character onto the matching surviving built-in Playable Hivers caste (Western / Southern / Deadhive) and built-in birth template (`10`–`13`, plus `19` and `23-PlayableHivers.mod` for Southern/Deadhive Praetorian birth templates `72`/`73`). | **100%** — stats, injuries, fitted prosthetics, inventory, and appearance sliders intact. |

When an external mod or patch was removed or disabled and fallback recovery occurred on initial load, Playable Hivers logs a clear recovery message in `log.txt` and displays a one-time in-game notice (`"Playable Hivers recovered {1} character(s) from a removed or disabled Hiver mod with stats, limbs, and gear intact."`) when the world loads so you know recovery took place. (Background roaming platoons streamed via `SavedPopulation` recover silently without triggering repeated player toasts.)

## Do NOT remove `PlayableHivers.mod` itself mid-campaign

:::danger Unsupported mid-campaign removal
Do **not** remove `PlayableHivers.mod` from `mods.cfg` while loading an existing save that still contains Playable Hivers explicit Queens (`33`, `37`, `41-PlayableHivers.mod`) or Playable Hivers birth/start/test character templates (`10`–`24`, `64`–`65`, `71`–`73`, `105`–`229`, or `All Hivers (Test)` templates `260`–`414-PlayableHivers.mod`). Once `PlayableHivers.mod` is removed, its recovery hook is no longer loaded and unmodded Meitou Client cannot resolve those records.

Start a **New Game** or **Import** without Playable Hivers Queens or templates before disabling `PlayableHivers.mod`.
:::

## Compatibility troubleshooting quick checks

1. **Changed a compatibility toggle and saw no difference?** Every **Compatibility — ...** toggle, **Races → Organic Queens**, external Hive **Enable `<Hive>` compatibility** master switches, and per-Hive companion trait propagation toggles (**Propagate Pearl traits to Queen & Praetorian**, **Propagate Primordial swim speed to Praetorian**) are **Restart** settings — restart Meitou Client after changing them. (Per-Hive **Acid immunity** and **Consume all raw foods (meat, teeth, fish)** apply live midgame.)
2. **External Hive didn't appear in Settings or character creation?** Launch with `MEITOU_PLAYABLE_HIVERS_DEBUG=1` and inspect `playable-hivers:` entries in `log.txt` to verify the `.mod` header was detected (see [Troubleshooting](../help/troubleshooting.md)).
3. **Northern Hive loaded from multiple mods (standalone + UWE + UHM)?** Playable Hivers automatically correlates them in strict priority order (`Northern Hive Race.mod` > `Universal Wasteland Expansion.mod` > `Ultimate Hive Mod.mod`) and suppresses duplicate race groups — see [Northern Hive](./lineages/northern-hive.md).
