---
title: Hives Expanded & Praetorian Fix
description: Playable Hivers compatibility guide for Hives Expanded giant Praetorians, Hiver armor propagation, Praetorian Fix visual/shirt patches, and redundant collection patches.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Mod** | **Hives Expanded** | [Workshop `1688546539`](https://steamcommunity.com/sharedfiles/filedetails/?id=1688546539) | `Hiver_Expansion.mod` | Optional (load in any order) |
| **Companion Visual / Slot Patch** | **Praetorian fix for Hives expanded ENG** | [Workshop `3645062602`](https://steamcommunity.com/sharedfiles/filedetails/?id=3645062602) | `Praetorian fix.mod` | Optional companion to Hives Expanded |

All Praetorian meshes, Hiver armor sets, research tiers, and body morphs belong to their original Steam Workshop creators — see the linked Workshop listings above for full credits.

---

## Hives Expanded (`Hiver_Expansion.mod`)

### Preserved natively from Hives Expanded

- **Giant Praetorian anatomy & visuals:** Preserves Hives Expanded's giant Praetorian stats (`150–600 HP` across body parts), `hunger rate = 3.0`, `no shoes = true` *(or propagates `no shoes = false` additively whenever a Hiver footwear mod unlocks Soldier/Praetorian shoes)*, custom meshes, and `editor limits`. (Playable Hivers' unified equipment reconciliation unlocks `no shirts = false` on all non-Queen Hivers for Hiver-whitelisted shirts while preserving Human shirt exclusions. Under forward-compatible `HiverHeadgearRegistry` rules, it preserves merged FCS `no hats` when no targeted Soldier/Praetorian headgear is loaded — keeping Hives Expanded's `no hats = true` while respecting pure-FCS hat mods — and unlocks `no hats = false` when `Hiver Shell` or registered/FCS Hiver-only Soldier headgear is loaded while keeping non-matching helmets excluded.)
- **Hive Armor Tier 1–3 research, Soldier Plate armor, & NPC campaigns:** Hives Expanded's NPC Hive armor loadouts, armor research, and NPC Queen rescue/revenge campaigns remain completely untouched.

### Added & integrated by Playable Hivers

- **Playable & birthable giant Praetorians:** Playable Hivers detects `Hiver_Expansion.mod`, UWE's bundled Praetorians, or standalone `Ultimate Hive Mod.mod`'s bundled Praetorians via mod headers and unlocks **Hive Praetorian**, **Southern Hive Praetorian**, and **Deadhive Praetorian** directly in-place (`1535109`/`1535117`/`1535116-Hiver_Expansion.mod`), synthesizing only matching Queen birth templates (`71`–`73-PlayableHivers.mod`).
- **Queen Praetorian birthing:** Western, Southern, and Deadhive Queens gain a **Praetorian** card in the **Give birth** modal (default hunger cost `230` for Western/Southern, `115` for Deadhive).
- **Deadhive Praetorian integration:** `Deadhive Praetorian` joins Playable Hivers' Deadhive mechanics — supporting predatory feeding, bloodspatter, live acid-immunity toggle, attack-on-sight, NPC Deadhive recognition, and same-Hive recruitment.
- **Cross-mod Hives Expanded armor & shirt propagation:** Hives Expanded armor, Hiver shirts, and Soldier Plate race rules propagate automatically onto **all** active Playable Hivers races — including Southern, Deadhive, Praetorians (all non-Queen Hivers have `no shirts = false` for Hiver-whitelisted shirts while preserving Human shirt exclusions), and loaded external Hive mods! `HiverHeadgearRegistry` keeps Hives Expanded's Worker-intended multi-caste Hive Helmets excluded from Soldiers & Praetorians even when `Hiver Shell` unlocks `no hats = false`, and `Hive Soldier Plate Armor` stays strictly restricted to Soldiers & Praetorians.
- **Per-Hive raw foods diet:** Praetorians follow their Hive's **Consume all raw foods (meat, teeth, fish)** toggle (**On** by default, applied **live midgame** to player-faction characters via `ModifierTable`; turning Off restores merged FCS defaults).
- **Live controls:** Toggle character-creation visibility via **Races → Playable Praetorians**, birthing via **Birth → Queen Praetorian births**, and per-Hive costs via `<Hive> → Praetorian birth hunger cost` ([Settings Reference](../../settings/reference.md#races)).

*(When `Ultimate Hive Mod` is also loaded, **Compatibility — Ultimate Hive Mod → Normalize Praetorian HP (UHM half-HP balance)** controls whether Praetorians use UHM's ~half-HP scale or full Hives Expanded HP — see [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md).)*

---

## Praetorian Fix (`Praetorian fix.mod`) {#praetorian-fix}

When **Praetorian fix for Hives expanded ENG** (`3645062602`) is loaded alongside Hives Expanded and Playable Hivers:

- **Beefier body morph & editor limits** (**Compatibility — Praetorian Fix → Apply Praetorian fix body morph**, default **On**, **Restart**): Replaces qualifying Praetorian races' `editor limits` with Playable Hivers' shipped `./data/editor/editor_data_stick_praetorian_fixed.xml` (persisting across character creation, race selection, Randomise, Reset All, Confirm/Sanitize, Plastic Surgeon, and generated NPCs) **and** applies `fixed_prae.bod2` onto qualifying Queen-born Praetorians (`71`–`73` plus enabled external qualifying Praetorians, automatically excluding custom-limit `Visceral Hive` Apex Soldier Drone and `Dark Hive` Praetorian).
- **Automatic shirt compatibility:** Non-Queen Hivers (including Deadhive and Hives Expanded Praetorians) already receive automatic Hiver-whitelisted shirt compatibility (`no shirts = false`, preserving Human shirt exclusions) from Playable Hivers' unified equipment reconciliation pass.
- **NPC preservation:** Leaves `Praetorian fix.mod`'s 5 NPC Praetorian edits intact.

---

## Redundant collection patches {#redundant-collection-patches}

If you use a Steam Workshop collection, you may encounter these two older patches:

- **[Playable Hive Praetorian Race for Hives Expanded](https://steamcommunity.com/sharedfiles/filedetails/?id=1850402269)** (`Playable Hive Praetorian Race for Hives Expanded.mod`): **Redundant** — Playable Hivers already makes all Hives Expanded Praetorians playable and birthable natively. If left enabled, Playable Hivers automatically suppresses its duplicate `Deadhive` group (`1535100`) and competing unlocks. Safe to disable.
- **[Dark Hive - Hives Expanded Compatibility Patch](https://steamcommunity.com/sharedfiles/filedetails/?id=1910886039)** (`Dark Hive_Hiver Expansion compatibility patch.mod`): **Redundant (benign)** — Playable Hivers already grants `Hives Expanded` armor compatibility to Dark Hive and all loaded external Hives natively without breaking NPC loadouts. Safe to disable (harmless if left enabled in a collection).
