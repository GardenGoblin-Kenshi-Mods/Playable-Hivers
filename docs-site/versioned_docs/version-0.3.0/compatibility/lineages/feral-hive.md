---
title: Feral Hive (Hive Life)
description: Playable Hivers lineage guide for Feral Hive from Hive Life.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Parent Race Pack** | **Hive Life** | [Workshop `2041421799`](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) | `hivelife.mod` | Required for Feral Hive (load in any order) |

All Hive Life lineages, visuals, factions, and starts belong to the original Hive Life Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) for full credits.

---

## Castes

`hivelife.mod` ships **four** Feral Hive castes (no Praetorian caste):

- **Feral Hive Worker, Soldier, Prince**
- **Feral Hive Queen** (built-in)

## Preserved from Hive Life vs. Playable Hivers integration

### Preserved from Hive Life

- **Feral Hive stats, visuals, faction & start:** Preserves Feral Hive's authored race data, NPC faction (`5007379-feral.mod`), and Hive Life start (`5007369-this sucks.mod`).

### Added & integrated by Playable Hivers

- **Queen birthing:** Feral Hive Queen gains full hold-right-click **Give birth** support for Feral Workers, Soldiers, Princes, and Queens (synthesizing newborn birth templates `175`–`178-PlayableHivers.mod`). By default (**Races → Organic Queens = Off**), Playable Hivers preserves the Queen's mod-authored physiology while ensuring `hunger rate > 0` and a `60/90` movement speed floor; turning **Races → Organic Queens** **On** converts the Queen to organic (`is robot = false`).
- **Cross-mod gear, dialogue & faction recognition:** Automatic armor propagation across vanilla, `Hives Expanded`, `Just a Hiver Mod`, and `UWE`, default-On external harmonization when UWE is loaded (`Extend UWE universal mechanics to external Hive mods`), `/RACENAME/` dialogue recognition, Exile start selection, and optional same-Hive NPC recognition/recruitment with the Feral Hive faction.
- **Standardized Feral Hive settings:** Collapsible **Feral Hive** SubGroup with **`Enable Feral Hive compatibility`** (`On`, Restart), live player-only `ModifierTable` controls for **`Feral Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, and standard external Hive defaults — plus live toggles if you want to turn on **Consume corpses**, **Feed on incapacitated**, or **Attacked on sight** for a predatory feral brood campaign! See [Per-Hive Settings](../../settings/reference.md#per-hive-settings).

## Other Hive Life lineages

- [Ashland Hive](./ashland-hive.md)
- [Sandstorm Hive](./sandstorm-hive.md)
- [Swampland Hive](./swampland-hive.md)
