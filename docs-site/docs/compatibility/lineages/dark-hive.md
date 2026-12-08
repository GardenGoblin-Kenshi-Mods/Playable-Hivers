---
title: Dark Hive
description: Playable Hivers lineage guide for Dark Hive — all 5 castes built-in, self-healing Queen and Praetorian, rogue faction exclusions, and replacement of DarkHiveBirthing.mod.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Lineage Mod** | **Dark Hive** | [Workshop `1909887188`](https://steamcommunity.com/sharedfiles/filedetails/?id=1909887188) | `Dark Hive.mod` | Required for Dark Hive (load in any order) |
| **Replaced Native DLL Mod** | **Dark Hive Queen Birthing** | [Workshop `3786129514`](https://steamcommunity.com/sharedfiles/filedetails/?id=3786129514) | `DarkHiveBirthing.mod` | **Hard-Incompatible — Disable!** |
| **Redundant Armor Patch** | **Dark Hive - Hives Expanded Compatibility Patch** | [Workshop `1910886039`](https://steamcommunity.com/sharedfiles/filedetails/?id=1910886039) | `Dark Hive_Hiver Expansion compatibility patch.mod` | Redundant (safe to disable) |

All Dark Hive races, visuals, stats, limbs, factions, and lore belong to the original Dark Hive Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=1909887188) for full credits.

---

## Castes (all 5 built-in)

`Dark Hive.mod` ships all five castes in a single mod with no companion patches required:

- **Dark Hive Worker, Soldier, Prince**
- **Dark Hive Queen** (built-in)
- **Dark Hive Praetorian** (built-in)

## Signature traits & gameplay feel

### Preserved from Dark Hive

- **Resilient heavy-hitter lineage:** Preserves Dark Hive's elevated HP, blood, hunger, custom severed limbs, and built-in **`self healing = true`** on both Dark Hive Queen and Dark Hive Praetorian.
- **Fast Queen speed:** Preserves Dark Queen's authored `speed min/max = 80 / 135` (Playable Hivers only applies a `60/90` floor and never nerfs faster Queens).
- **Non-humanoid pet excluded:** Dark Hive's `Queen's Puppy` (`5131069-Dark Hive.mod`) animal/pet record is explicitly excluded from playable Hiver activation.

### Added & integrated by Playable Hivers

- **Queen birthing (replaces `DarkHiveBirthing.mod`):** Synthesizes Dark Hive newborn birth templates (`135`–`139-PlayableHivers.mod`) so Dark Hive Queens can birth Workers, Soldiers, Princes, Queens, and Dark Praetorians natively on Meitou Client. By default (**Races → Organic Queens = Off**), Playable Hivers preserves Dark Hive Queen's robotic physiology (`is robot = true`), repairs its invalid upstream `heal stat` typo (`SmithingWeapon = 7`) to `Robotics (6)`, and fixes its `0.0` source hunger rate to `3.0`; turning **Races → Organic Queens** **On** converts Dark Hive Queen to organic (`is robot = false`, `HiveMedic`).
- **Hostile rogue faction guards:** Explicitly excludes Dark Hive's hostile rogue bandit factions (**`Dark Reavers`**, **`Steel Raiders`**, **`Traitors`**) from **both** **NPC Hives recognize matching player Hivers** and **Allow NPC Hive recruitment** so rogue bandits stay hostile and unrecruitable while friendly Dark Hive NPCs recognize your squad.
- **Cross-mod armor, Praetorian Fix & UWE harmonization:** Automatically receives `Hives Expanded`, `Just a Hiver Mod`, and `UWE` armor compatibility without needing `Dark Hive_Hiver Expansion compatibility patch.mod`, receives UWE's default-On external harmonization (`Extend UWE universal mechanics to external Hive mods`) when UWE is loaded, and automatically preserves Dark Praetorian's custom `editor_data_stick_praetorian_soldier.xml` limits untouched when `Praetorian fix.mod` is installed.
- **Standardized Dark Hive settings:** Collapsible **Dark Hive** SubGroup with **`Enable Dark Hive compatibility`** (`On`, Restart), live player-only `ModifierTable` controls for **`Dark Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, and standard external Hive defaults ([Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Important cross-mod notes

:::warning Disable `DarkHiveBirthing.mod`
Do **not** enable `DarkHiveBirthing.mod` (`3786129514`) on Meitou Client. It uses an unsupported RE_Kenshi DLL and renames the Dark Queen to `"Dark Hive DQuen"`. Playable Hivers logs an error + startup warning if it is active (and repairs the rename on `Dark Hive Queen` `5007287-Dark Hive.mod`), so disable `DarkHiveBirthing.mod` and keep only `Dark Hive.mod`.
:::

- **With Ultimate Hive Mod:** UHM's stat rebalance modifies Dark Queen's and Dark Praetorian's stats (including Dark Praetorian's `self healing` and HP scale), and UHM's weather immunities add `DustStorm` immunity to Dark Hive. To preserve standalone Dark Queen and Dark Praetorian stats (including `self healing = true`), toggle **Compatibility — Ultimate Hive Mod → Apply UHM Hive & Queen stat rebalance** Off (and optionally toggle **Normalize Praetorian HP (UHM half-HP balance)** Off for full HP, or **Apply UHM per-Hive weather immunities** Off to remove UHM's `DustStorm` immunity) — see [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md).
