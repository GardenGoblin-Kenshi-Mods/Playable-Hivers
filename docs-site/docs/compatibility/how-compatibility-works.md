---
title: How Compatibility Works
description: How Playable Hivers integrates external Hiver mods load-order-independently without breaking NPCs or requiring manual patches.
---

Playable Hivers' compatibility layer is built to eliminate manual merge patches and load-order headaches across Hiver race mods, equipment mods, visual patches, building mods, and mega-overhauls.

## Two-pass, load-order-independent architecture

During Meitou Client's data-load phase, Playable Hivers runs two coordinated passes:

1. **Producer pass (`EditData`):**
   - Populates Playable Hivers' three built-in Hives (**Western**, **Southern**, **Deadhive**) cleanly from vanilla Kenshi.
   - Detects loaded external Workshop mods via mod headers (`GameDatabase.Headers`) so embedded or stray copy-pasted records in unrelated mods do not trigger false positives.
   - Dynamically clones loaded, enabled external Hive lineages into reserved deterministic ID blocks (`100`–`229-PlayableHivers.mod`, plus `68`–`70` for built-in Praetorians when `Hives Expanded` or `UWE` is loaded).
   - Pulls companion Queen and Praetorian patches into their parent Hive lineage automatically.
   - Applies opted-in overhaul and patch mechanics (each gated behind its own toggle under **Compatibility — ...**).
2. **Consumer / reconciliation pass (`EditLateData`):**
   - Propagates armor/clothing whitelists and exclusions (`EquipmentCompat`), racial dialogue checks (`DialogueCompat`), and third-party New Game start `force race` lists (`StartCompat`) across all active Playable Hivers races — including races or items added by mods loaded *after* `PlayableHivers.mod`.
   - Applies standardized Soldier & Praetorian helmet rules (`Hiver Shell` allowlist when `Just a Hiver Mod` or `UHM` is loaded) and Hive building mod starter research hooks.

Each individual mod pass is fault-isolated so a broken third-party record never aborts loading the rest of your mod list.

## What Playable Hivers preserves vs. modifies

- **NPC records stay untouched:** Playable Hivers never overwrites external NPC race definitions or strips NPCs out of their `RACE_GROUP`s. Vanilla and modded NPC patrols, caravans, bosses, and world-state campaigns continue running exactly as their authors designed.
- **No duplicate character-creation entries:** Instead of deleting external races, Playable Hivers filters competing source race IDs and duplicate Deadhive/Northern groups out of the character-creation picker (`PlayableRaces.Of`).
- **Safe player-only race conversion:** If a save, third-party start, or recruitment event puts a player-faction character onto a mapped source race ID, Playable Hivers converts that player character seamlessly onto its matching Playable Hivers race while preserving **100% of stats, medical injuries, fitted prosthetics, inventory, and appearance sliders**. NPCs are never converted.
- **Automatic cross-mod inheritance:** Every enabled external Hive lineage automatically receives:
  - Organic Queen birthing (whenever that lineage or a companion patch provides a Queen, plus giant Praetorian birthing whenever it has a Praetorian).
  - Cross-mod armor/clothing support from vanilla Kenshi, `Hives Expanded`, `Just a Hiver Mod`, and `UWE`.
  - Racial dialogue recognition (`/RACENAME/` → `Hive`, `/RACENAMEHIVE/` → `Hiveless`).
  - Exile start availability (**Exiled Queen**, **Exiled Troupe**, **The Hive Exile**) plus support for that external mod's own starts.
  - Per-Hive **Consume raw foods (meat, teeth, fish)**, live **Acid immunity**, live **Western Hivers trade with this Hive**, live **Attacked on sight**, live predatory feeding, and generalized **NPC Hive recognition** / **recruitment**.
- **Per-Hive enable/disable master switch:** Every loaded external Hive gets its own collapsible SubGroup in **Settings → Mods → Playable Hivers** with an **`Enable <Hive> compatibility`** switch (`On` by default, requires restart). Absent mods stay completely hidden.
