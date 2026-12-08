---
title: Sandstorm Hive (Hive Life)
description: Playable Hivers lineage guide for Sandstorm Hive from Hive Life.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Parent Race Pack** | **Hive Life** | [Workshop `2041421799`](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) | `hivelife.mod` | Required for Sandstorm Hive (load in any order) |

All Hive Life lineages, visuals, factions, and starts belong to the original Hive Life Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) for full credits.

---

## Castes

`hivelife.mod` ships **four** Sandstorm Hive castes (no Praetorian caste):

- **Sandstorm Hive Worker, Soldier, Prince**
- **Sandstorm Hive Queen** (built-in)

## Preserved from Hive Life vs. Playable Hivers integration

### Preserved from Hive Life

- **Sandstorm Hive stats, visuals, faction & start:** Preserves Sandstorm Hive's authored race data, NPC faction (`5007319-this sucks.mod`), and Hive Life start (`5007369-this sucks.mod`).

### Added & cleaned up by Playable Hivers

- **Name cleanup:** Cleans trailing spaces and corrects the source `"Sabdstorm Hive Queen "` typo cleanly to **`Sandstorm Hive Queen`** directly in-place.
- **Queen birthing:** Sandstorm Hive Queen gains full hold-right-click **Give birth** support for Sandstorm Workers, Soldiers, Princes, and Queens (synthesizing newborn birth templates `185`–`188-PlayableHivers.mod`). Sandstorm Queen is robotic-authored (`is robot = true`), so by default (**Races → Organic Queens = Off**) she stays robotic while Playable Hivers ensures `hunger rate > 0` and a `60/90` movement speed floor; turning **Races → Organic Queens** **On** converts her to organic (`is robot = false`).
- **Cross-mod gear, dialogue, live diet/Acid & UWE harmonization:** Automatic armor propagation, default-On external harmonization when UWE is loaded (`Extend UWE universal mechanics to external Hive mods`), `/RACENAME/` dialogue recognition, Exile start selection, live player-only `ModifierTable` controls for **`Sandstorm Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, optional same-Hive NPC recognition/recruitment, and standardized **Sandstorm Hive** settings (`Enable Sandstorm Hive compatibility` = `On`, Restart; [Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Other Hive Life lineages

- [Ashland Hive](./ashland-hive.md)
- [Feral Hive](./feral-hive.md)
- [Swampland Hive](./swampland-hive.md)
