---
title: Northern Hive
description: Playable Hivers lineage guide for Northern Hive Race, its companion Praetorian patch, and automatic correlation with UWE and Ultimate Hive Mod.
---

## Mod links & attribution {#companion-patch}

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Standalone Mod** | **Northern Hive Race** | [Workshop `3061446030`](https://steamcommunity.com/sharedfiles/filedetails/?id=3061446030) | `Northern Hive Race.mod` | Optional — highest priority source if installed |
| **Companion Praetorian Patch** | **Northern Hive Race Praetorian** | [Workshop `3454920805`](https://steamcommunity.com/sharedfiles/filedetails/?id=3454920805) | `Northern Hive Race Praetorian.mod` | Optional — highest priority Northern Praetorian source |
| **Alternate Overhaul Source** | **Universal Wasteland Expansion** | [Workshop `2142406806`](https://steamcommunity.com/sharedfiles/filedetails/?id=2142406806) | `Universal Wasteland Expansion.mod` | Optional — provides full 5-caste UWE Northern Hive |
| **Alternate Overhaul Source** | **Ultimate Hive Mod** | [Workshop `3178825357`](https://steamcommunity.com/sharedfiles/filedetails/?id=3178825357) | `Ultimate Hive Mod.mod` | Optional — provides Worker/Soldier/Prince + Northern Hive Titan fallback |

All Northern Hive meshes, factions, caravans, starts, and campaigns belong to their original Steam Workshop creators — see the linked Workshop pages above for full credits.

---

## Multi-mod correlation & priority order

Because three popular mods can each introduce a Northern Hive, Playable Hivers correlates them into **one clean Northern Hive lineage** (activating the winning source races directly in-place and synthesizing only newborn birth templates `125`–`129-PlayableHivers.mod`) with zero duplicate race groups in character creation:

1. **Standalone `Northern Hive Race.mod`** (`3061446030`) — highest priority for Worker, Soldier, Prince, and Queen.
2. **`Universal Wasteland Expansion.mod`** (`2142406806`) — second priority (full 5 castes including Queen and Praetorian).
3. **`Ultimate Hive Mod.mod`** (`3178825357`) — fallback source (Worker, Soldier, Prince, plus Northern Hive Titan as Praetorian fallback when neither standalone Praetorian patch nor UWE Praetorian is loaded).

For the **Northern Hive Praetorian** caste specifically, priority order is: `Northern Hive Race Praetorian.mod` > UWE Northern Praetorian (`5032401`) > UHM Northern Hive Titan (`22`). Non-chosen duplicate Northern race groups are automatically suppressed from character creation while preserving every mod's NPC factions and campaigns.

## Signature traits & gameplay feel

### Preserved from Northern Hive sources

- **`Animal Teeth` special food** (restored when live player-only `ModifierTable` **`Northern Hive → Consume all raw foods (meat, teeth, fish)`** is turned Off), custom severed limbs, and Northern Hive caravan / Queen Rescue NPC campaigns remain untouched.
- If sourced from UHM, preserves UHM's `DustStorm` immunity, `self healing` traits, and `Northern Hive Titan` (`22-Ultimate Hive Mod.mod`)'s flat `275` HP self-healing profile (preserved untouched in both On and Off states of UHM Praetorian HP normalization).

### Added & integrated by Playable Hivers

- **Queen birthing:** Whenever a Northern Queen is provided (by `Northern Hive Race.mod` or `UWE`), Northern Queens gain full **Give birth** support (including birthing Northern Praetorians whenever any Northern Praetorian/Titan source is loaded). By default (**Races → Organic Queens = Off**), Playable Hivers preserves the active Northern Queen's mod-authored `is robot` physiology (e.g., UWE's robotic `2759081` stays robotic while organic-authored Queens stay organic), keeps valid robotic heal stats (repairing invalid ones to `Robotics`), and ensures `hunger rate > 0` with a `60/90` speed floor; turning **Races → Organic Queens** **On** converts the Queen to organic (`is robot = false`).
- **Cross-mod gear, headgear rules, UWE harmonization & correlated dialogue/factions:** Automatic armor/equipment propagation (with `HiverHeadgearRegistry` keeping UWE/UHM/HE Worker-intended multi-caste Hive Helmets excluded from Soldiers & Praetorians, and ACP's `Northern Hive Berserker Plate Armor` `88` / `90`–`91` overrides reverted when **Apply ACP Hiver armor overrides** is Off), default-On external harmonization when UWE is loaded (`Extend UWE universal mechanics to external Hive mods`), live player-only `ModifierTable` controls for **`Northern Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, Exile start + mod start support, correlated `RaceGroup` unification, racial dialogue recognition, and generalized same-Hive NPC recognition/recruitment across all correlated Northern NPC factions.
- **Standardized Northern Hive settings:** Collapsible **Northern Hive** SubGroup with **`Enable Northern Hive compatibility`** (`On`, Restart) and standard external Hive defaults ([Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Related guides

- [Universal Wasteland Expansion](../overhauls/universal-wasteland-expansion.md)
- [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md)
- [Save Safety & Mid-Campaign Mod Removal](../save-safety.md)
