---
title: How Compatibility Works
description: How Playable Hivers integrates external Hiver mods load-order-independently without breaking NPCs or requiring manual patches.
---

Playable Hivers' compatibility layer is built to eliminate manual merge patches and load-order headaches across Hiver race mods, equipment mods, visual patches, building mods, and mega-overhauls.

## Two-pass, load-order-independent architecture

During Meitou Client's data-load phase, Playable Hivers runs two coordinated passes:

1. **Producer pass (`EditData`):**
   - Uses vanilla Western (`18960`/`18961`/`5346`), Southern (`57770`/`57771`/`57772`), and Deadhive (`42027`/`42031`/`18915`) race records directly in-place (`playable = true`), keeping explicit playable records only for the three organic **Hive Queens** (`33`, `37`, `41-PlayableHivers.mod` — fully authored offline in `PlayableHivers.mod` so vanilla's robotic NPC Queen `57335` and world-state campaigns stay untouched).
   - Detects loaded external Workshop mods via mod headers (`GameDatabase.Headers`) and isolates phantom stub records pre-declared by mega-packs (`Animation - Collection Pack.mod`, `Juryrigged - All Races Playable.mod`) so embedded or stubbed records for uninstalled mods never trigger false positives.
   - Activates loaded, enabled external Hive lineages and Hives Expanded / UWE / standalone UHM Praetorians (`1535109`/`1535117`/`1535116`) directly in-place on their native source race IDs, unifying correlated NPC/player `RaceGroup` membership for `DC_IS_SAME_RACE_AS_ME` parity and synthesizing deterministic newborn birth character templates (`71`–`73-PlayableHivers.mod` and `105`–`229-PlayableHivers.mod`).
   - Pulls companion Queen and Praetorian patches into their parent Hive lineage automatically.
   - Applies opted-in overhaul and patch mechanics (each gated behind its own toggle under **Compatibility — ...**, reversing opted-out overhaul edits cleanly against vanilla `BaseGameData` / source baselines).
2. **Consumer / reconciliation pass (`EditLateData`):**
   - Propagates `animation files` references from vanilla `Hive Queen` (`57335-Newwworld.mod`, plus real `QueenRetexture.mod` donors) onto Playable Hivers' three explicit Queens (`33`, `37`, `41-PlayableHivers.mod`), so `Animation - Collection Pack.mod` and standalone animation mods work on Queens in any load order.
   - Propagates armor/clothing whitelists and exclusions (`EquipmentCompat`), racial dialogue checks (`DialogueCompat`, including Deadhive Queen/Praetorian group parity across competing unlockers), and third-party New Game start `force race` lists (`StartCompat`) across all active Playable Hivers races — including races or items added by mods loaded *after* `PlayableHivers.mod`.
   - Enforces wholesale Hiver head/shirt equipment rules (`ReconcileHiverEquipmentSlots` / `ReconcileHiverHeadAndShirtRules`): whenever any loaded mod provides `Hiver Shell` (`1532526`), unlocks `no hats = false` on Soldiers & Praetorians, extends `Hiver Shell` to all active playable Hivers, and keeps other helmets excluded from Soldiers & Praetorians (otherwise enforces vanilla `no hats = true` on Soldiers & Praetorians); keeps `no shirts = false` on all non-Queen playable Hivers for Hiver-whitelisted shirts (`Leather Hive Vest`, `Hiver Chain Shirt`, Hives Expanded shirts, `Hiver Exoskeleton`) while preserving vanilla Human shirt exclusions; and standardizes Queen `no shirts` across all built-in and enabled external Queens (automatically unlocking `no shirts = false` + Hiver shirt/`Hiver Exoskeleton` access across every available Queen whenever any loaded real mod unlocks Queen shirts — such as `Just a Hiver Mod`, `Ultimate Hive Mod`, `Universal Wasteland Expansion`, or `Visceral Hive` — and enforcing vanilla `no shirts = true` uniformly otherwise).
   - Applies Hive building mod starter research hooks.

Each individual mod pass is fault-isolated so a broken third-party record never aborts loading the rest of your mod list.

## What Playable Hivers preserves vs. modifies

- **Native race records, no NPC breakage:** Because Playable Hivers unlocks vanilla Southern/Deadhive, Hives Expanded Praetorians, and external Hive races directly in-place (instead of creating shadow clones), third-party dialogue, world-state checks, armor mods, and NPC faction assignments match natively. Only the three organic **Hive Queens** (`33`, `37`, `41-PlayableHivers.mod`) use explicit records so vanilla's robotic NPC Queen (`57335`) and Queen-death world-state triggers remain untouched.
- **No duplicate character-creation entries:** Playable Hivers filters competing duplicate race groups (such as duplicate Deadhive or Northern Hive groups) out of the character-creation picker (`PlayableRaces.Of`) and can optionally standardize display names strictly inside **New Game** character creation (**Races → Standardize Hiver race names in character creation**, default `On`, live).
- **Automatic legacy save migration & recovery:** Saves from earlier Playable Hivers versions carrying retired clone IDs (`34`–`40`, `68`–`70`, `100`–`224-PlayableHivers.mod`) are upgraded seamlessly in-place onto their direct base/external race IDs on save load while preserving **100% of stats, medical injuries, fitted prosthetics, inventory, and appearance sliders**. See [Save Safety & Mid-Campaign Mod Removal](./save-safety.md).
- **Automatic cross-mod inheritance:** Every enabled external Hive lineage automatically receives:
  - Organic Queen birthing (whenever that lineage or a companion patch provides a Queen, plus giant Praetorian birthing whenever it has a Praetorian).
  - Cross-mod armor/clothing support from vanilla Kenshi, `Hives Expanded`, `Just a Hiver Mod`, and `UWE`.
  - Racial dialogue recognition (`/RACENAME/` → `Hive`, `/RACENAMEHIVE/` → `Hiveless`).
  - Exile start availability (**Exiled Queen**, **Exiled Troupe**, **The Hive Exile**) plus support for that external mod's own starts.
  - Per-Hive **Consume all raw foods (meat, teeth, fish)**, live **Acid immunity**, live **Western Hivers trade with this Hive**, live **Attacked on sight**, live predatory feeding, and generalized **NPC Hive recognition** / **recruitment**.
- **Per-Hive enable/disable master switch:** Every loaded external Hive gets its own collapsible SubGroup in **Settings → Mods → Playable Hivers** with an **`Enable <Hive> compatibility`** switch (`On` by default, requires restart). Absent mods stay completely hidden.
