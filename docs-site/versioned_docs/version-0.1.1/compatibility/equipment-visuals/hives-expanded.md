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

- **Giant Praetorian anatomy & visuals:** Preserves Hives Expanded's giant Praetorian stats (`300–600 HP`), `hunger rate = 3.0`, `no hats / no shirts / no shoes`, custom meshes, and `editor limits`.
- **Hive Armor Tier 1–3 research, Soldier Plate armor, & NPC campaigns:** Hives Expanded's NPC Hive armor loadouts, armor research, and NPC Queen rescue/revenge campaigns remain completely untouched.

### Added & integrated by Playable Hivers

- **Playable & birthable giant Praetorians:** Playable Hivers detects `Hiver_Expansion.mod` (or UWE's bundled Praetorians) via mod headers and dynamically clones **Hive Praetorian**, **Southern Hive Praetorian**, and **Deadhive Praetorian** (`68`–`70-PlayableHivers.mod`) plus matching Queen birth templates (`71`–`73-PlayableHivers.mod`) without mutating NPC records.
- **Queen Praetorian birthing:** Western, Southern, and Deadhive Queens gain a **Praetorian** card in the **Give birth** modal (default hunger cost `230` for Western/Southern, `115` for Deadhive).
- **Deadhive Praetorian integration:** `Deadhive Praetorian` joins Playable Hivers' Deadhive mechanics — supporting predatory feeding, bloodspatter, live acid-immunity toggle, attack-on-sight, NPC Deadhive recognition, and same-Hive recruitment race-swap.
- **Cross-mod Hives Expanded armor propagation:** Hives Expanded armor and Soldier Plate race rules propagate automatically onto **all** Playable Hivers races — including Southern, Deadhive, and cloned external Hive mods!
- **Per-Hive raw foods diet:** Cloned Praetorians follow their Hive's **Consume raw foods (meat, teeth, fish)** toggle (**On** by default).
- **Live controls:** Toggle character-creation visibility via **Races → Playable Praetorians**, birthing via **Birth → Queen Praetorian births**, and per-Hive costs via `<Hive> → Praetorian birth hunger cost` ([Settings Reference](../../settings/reference.md#races)).

*(When `Ultimate Hive Mod` is also loaded, **Compatibility — Ultimate Hive Mod → Normalize Praetorian HP (UHM half-HP balance)** controls whether Praetorians use UHM's ~half-HP scale or full Hives Expanded HP — see [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md).)*

---

## Praetorian Fix (`Praetorian fix.mod`) {#praetorian-fix}

When **Praetorian fix for Hives expanded ENG** (`3645062602`) is loaded alongside Hives Expanded and Playable Hivers:

- **Shirt slot unlocks** (**Compatibility — Praetorian Fix → Apply Praetorian fix shirt unlocks**, default **On**, **Restart**): Propagates `no shirts = false` onto Playable Hivers' Deadhive (`38`–`40`) and cloned Hives Expanded Praetorians (`68`–`70`) load-order-independently.
- **Beefier body morph** (**Compatibility — Praetorian Fix → Apply Praetorian fix body morph**, default **On**, **Restart**): Applies `fixed_prae.bod2` to Playable Hivers' Queen-born Praetorian spawn characters (`71`–`73`).
- **Duplicate suppression & NPC preservation:** Suppresses `Praetorian fix.mod`'s competing `playable = true` base unlocks from character creation while leaving its 5 NPC Praetorian edits intact.

---

## Redundant collection patches {#redundant-collection-patches}

If you use a Steam Workshop collection, you may encounter these two older patches:

- **[Playable Hive Praetorian Race for Hives Expanded](https://steamcommunity.com/sharedfiles/filedetails/?id=1850402269)** (`Playable Hive Praetorian Race for Hives Expanded.mod`): **Redundant** — Playable Hivers already makes all Hives Expanded Praetorians playable and birthable natively. If left enabled, Playable Hivers automatically suppresses its duplicate `Deadhive` group (`1535100`) and competing unlocks. Safe to disable.
- **[Dark Hive - Hives Expanded Compatibility Patch](https://steamcommunity.com/sharedfiles/filedetails/?id=1910886039)** (`Dark Hive_Hiver Expansion compatibility patch.mod`): **Redundant (benign)** — Playable Hivers already grants `Hives Expanded` armor compatibility to Dark Hive and all cloned external Hives natively without breaking NPC loadouts. Safe to disable (harmless if left enabled in a collection).
