---
title: Ashland Hive (Hive Life)
description: Playable Hivers lineage guide for Ashland Hive from Hive Life (distinct from Ashen Hive).
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Parent Race Pack** | **Hive Life** | [Workshop `2041421799`](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) | `hivelife.mod` | Required for Ashland Hive (load in any order) |

All Hive Life lineages, visuals, factions, and starts belong to the original Hive Life Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) for full credits.

:::info Distinct from Ashen Hive
**Ashland Hive** is one of the four Hive lineages included in **Hive Life** (`2041421799`, `hivelife.mod`), alongside [Feral Hive](./feral-hive.md), [Sandstorm Hive](./sandstorm-hive.md), and [Swampland Hive](./swampland-hive.md). It is completely separate from the standalone **[Ashen Hive](./ashen-hive.md)** mod (`3260477992`, `Ashen_HIve.mod`).
:::

---

## Castes

`hivelife.mod` ships **four** Ashland Hive castes (no Praetorian caste):

- **Ashland Hive Worker, Soldier, Prince**
- **Ashland Hive Queen** (built-in)

## Preserved from Hive Life vs. Playable Hivers integration

### Preserved from Hive Life

- **Ashland Hive stats, visuals, faction & start:** Preserves Ashland Hive's authored race data, NPC faction (`5007388-ashketchumfrompallettown.mod`), and Hive Life start (`5007369-this sucks.mod`).

### Added & repaired by Playable Hivers

- **Queen birthing:** Ashland Hive Queen gains full hold-right-click **Give birth** support for Ashland Workers, Soldiers, Princes, and Queens (synthesizing newborn birth templates `165`–`168-PlayableHivers.mod`). By default (**Races → Organic Queens = Off**), Playable Hivers preserves the Queen's mod-authored `is robot` physiology while ensuring `hunger rate > 0` and a `60/90` movement speed floor; turning **Races → Organic Queens** **On** converts the Queen to organic (`is robot = false`).
- **Automatic Western Praetorian head repair:** `hivelife.mod` overwrites vanilla Western Soldier head `18920-small_changes_otto.mod` (`albinoheavyfixed.dds`). When `Hives Expanded`, `UWE`, or standalone `Ultimate Hive Mod` (`UHM`) is also loaded, Playable Hivers automatically repairs that head reference on Western Praetorian (`1535109-Hiver_Expansion.mod`) **without affecting Ashland Soldiers**.
- **Cross-mod gear, dialogue, live diet/Acid & UWE harmonization:** Automatic armor propagation, `/RACENAME/` recognition, Exile start selection, optional same-Hive NPC recognition/recruitment, live player-only `ModifierTable` controls for **`Ashland Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, default-On external harmonization when UWE is loaded (`Extend UWE universal mechanics to external Hive mods`), and standardized **Ashland Hive** settings (`Enable Ashland Hive compatibility` = `On`, Restart; [Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Other Hive Life lineages

- [Feral Hive](./feral-hive.md)
- [Sandstorm Hive](./sandstorm-hive.md)
- [Swampland Hive](./swampland-hive.md)
