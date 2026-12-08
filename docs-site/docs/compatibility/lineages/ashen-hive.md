---
title: Ashen Hive
description: Playable Hivers lineage guide for Ashen Hive (distinct from Hive Life's Ashland Hive and Visceral Hive).
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Lineage Mod** | **Ashen Hive** | [Workshop `3260477992`](https://steamcommunity.com/sharedfiles/filedetails/?id=3260477992) | `Ashen_HIve.mod` *(capital `I`)* | Required for Ashen Hive (load in any order) |

All Ashen Hive races, `Ashmen` faction, `Ash Rags` research, starts, and visuals belong to the original Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=3260477992) for full credits.

:::info Distinct from Ashland Hive & Visceral Hive
- **Ashen Hive** (`3260477992`, `Ashen_HIve.mod`) is a standalone mod completely separate from **[Hive Life's Ashland Hive](./ashland-hive.md)** (`2041421799`, `hivelife.mod`).
- Also note the filename capitalization: **Ashen Hive** uses `Ashen_HIve.mod` (capital `I`), whereas **[Visceral Hive](./visceral-hive.md)** (`3338584075`) ships as `Ashen_Hive.mod` (lowercase `i`). Both can be used together cleanly in Playable Hivers.
:::

---

## Castes

`Ashen_HIve.mod` includes **four** castes (no Praetorian caste):

- **Ashen Worker, Soldier, Prince**
- **Ashen Queen** (built-in)

## Signature traits & gameplay feel

### Preserved from Ashen Hive

- **Deadhive-derived fragile swarm profile:** Preserves Ashen Hive's fragile stats, zero water avoidance, `Ash Rags` research, `Ashmen` NPC faction (`18-Ashen_HIve.mod`), custom start (`33-Ashen_HIve.mod`), and the Ashen Queen's authored movement speed (`70–130`).

### Added & fixed by Playable Hivers

- **Acid immunity fix, raw foods & name cleanup:** The source `Ashen Hive Prince` (`10-Ashen_HIve.mod`) lacked Acid weather immunity; Playable Hivers appends Acid immunity non-destructively across all Ashen castes and wires both **`Ashen Hive → Acid immunity`** and **`Ashen Hive → Consume all raw foods (meat, teeth, fish)`** as live player-only `ModifierTable` controls (turning raw foods Off restores merged FCS defaults). Playable Hivers also cleans the source `"Ashen HIve"` RaceGroup typo to **`Ashen Hive`**.
- **Queen birthing:** Synthesizes Ashen newborn birth templates (`205`–`208-PlayableHivers.mod`) with Fogman newborn dialogue (`42043-rebirth.mod`) for full hold-right-click **Give birth** support while preserving the Ashen Queen's authored `70–130` speed. By default (**Races → Organic Queens = Off**), Playable Hivers preserves robotic Queen physiology (`is robot = true`), keeps valid robotic heal stats (or repairs invalid ones to `Robotics`), and ensures `hunger rate > 0`; turning **Races → Organic Queens** **On** converts Ashen Queen to organic (`is robot = false`).
- **Faction recognition, gear, UWE harmonization & standardized settings:** Registers the `Ashmen` faction for **NPC Hives recognize matching player Hivers** and **Allow NPC Hive recruitment** (both **On** by default), propagates cross-mod Hiver armor, receives UWE's default-On external harmonization (`Extend UWE universal mechanics to external Hive mods`) when UWE is loaded, and exposes the collapsible **Ashen Hive** SubGroup (`Enable Ashen Hive compatibility` = `On`, Restart; [Per-Hive Settings](../../settings/reference.md#per-hive-settings)).
