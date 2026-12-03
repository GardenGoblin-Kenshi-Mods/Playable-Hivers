---
title: Hive Prosthetics
description: Playable Hivers compatibility guide for Hive Prosthetics (Hive Robotics Expanded) — 22 prosthetic limbs across all Hivers, race-swap preservation, feeding safety, and Western robotics shops.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Equipment / Prosthetics Mod** | **Hive Prosthetics** *(Hive Robotics Expanded)* | [Workshop `1820566492`](https://steamcommunity.com/sharedfiles/filedetails/?id=1820566492) | `Hive Prosthetics.mod` | Optional (load in any order) |

All 22 Hiver prosthetic limbs and robotics shop inventory additions belong to the original Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=1820566492) for full credits.

---

## How it works with Playable Hivers

**Hive Prosthetics** works automatically out of the box with zero extra compatibility toggles needed:

- **Universal Hiver equipability:** All 22 `LimbReplacement` records carry no race exclusion and equip cleanly across every Playable Hivers built-in caste, organic Queen, cloned Praetorian, and external Hive lineage.
- **Preserved across race conversion & recruitment:** Whenever Playable Hivers converts a player character onto its Playable Hivers race (`HiverRaceSwap` on save load, new game, or same-Hive recruitment), fitted prosthetics, limb states, quality, and damage are preserved 100% intact.
- **Safe with Predatory Feeding:** [Predatory Feeding](../../mechanics/predatory-feeding.md) only consumes original body parts (`LimbState.Original`) — fitted robotic prosthetics are skipped cleanly without detaching or corrupting them.
- **Western Hive robotics shops:** Buying prosthetics from Western Hive robotics shopkeepers obeys each Hive's live **`<Hive> → Western Hivers trade with this Hive`** toggle (`Off` by default; turn `On` live to unlock Western robotics trade — see [Faction Relations & Hostility](../../mechanics/faction-relations.md#western-hive-shopkeeper-trade-per-hive)).
