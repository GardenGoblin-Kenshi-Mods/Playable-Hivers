---
title: Visceral Hive
description: Playable Hivers lineage guide for Visceral Hive — all 5 castes including the giant Apex Soldier Drone as a birthable Praetorian tier.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Lineage Mod** | **Visceral Hive** | [Workshop `3338584075`](https://steamcommunity.com/sharedfiles/filedetails/?id=3338584075) | `Ashen_Hive.mod` *(or `Visceral_hive.mod`)* | Required for Visceral Hive (load in any order) |

All Visceral Hive races, visuals, custom limbs, prosthetics, starts, and factions belong to the original Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=3338584075) for full credits.

:::note Filename note
Steam Workshop item `3338584075` loads with the `.mod` filename `Ashen_Hive.mod` (lowercase `i`, distinct from [Ashen Hive](./ashen-hive.md)'s `Ashen_HIve.mod`). Playable Hivers distinguishes both mods cleanly so you can run either or both together.
:::

---

## Castes (all 5 built-in)

Visceral Hive ships all five castes in a single mod:

- **Visceral Worker, Soldier, Prince**
- **Visceral Queen** (built-in)
- **Apex Soldier Drone** — giant brute caste mapped cleanly by Playable Hivers as Visceral Hive's playable and birthable **Praetorian-tier** caste (`13-Ashen_Hive.mod`, birth template `219-PlayableHivers.mod`).

## Signature traits & gameplay feel

### Preserved from Visceral Hive

- **Self-healing & unique traits:** Preserves `self healing = true` on Visceral Worker, Prince, and Queen, **`Gas` immunity** on Visceral Prince, custom limbs and prosthetics, all 6 Visceral Hive starts, and the organic-authored Visceral Queen (`99`)'s low hunger rate (`0.7`) and high movement speed (`60–145`). Because Visceral Queen enables shirts, loading Visceral Hive also triggers `HasQueenShirtUnlockMod`, standardizing `no shirts = false` across all active playable Queens.
- **Apex Soldier Drone combat power & custom limits:** Preserves the giant Apex Soldier Drone's `extra attack slots = 3` brute profile (even when UWE's default-On external harmonization is active) and leaves its custom `editor_data_stick_apex.xml` editor limits untouched when `Praetorian fix.mod` is loaded.

### Added & integrated by Playable Hivers

- **Queen birthing (including Apex Soldier Drone):** Visceral Queen (`99`) is organic-authored, so she stays organic in both states of **Races → Organic Queens** and births Visceral Workers, Soldiers, Princes, Queens, and giant **Apex Soldier Drones** (templates `215`–`219-PlayableHivers.mod`) via the **Give birth** modal — controlled live by **Birth → Allow Queen births**, **Birth → Queen Praetorian births**, and **Visceral Hive → Praetorian birth hunger cost** *(whereas **Races → Playable Praetorians** controls Apex Soldier Drone visibility in character creation and Hive starts, not the Give Birth modal)*.
- **Cross-mod gear, dialogue, live diet/Acid, UWE harmonization & faction recognition:** Propagates vanilla, `Hives Expanded`, `Just a Hiver Mod`, and `UWE` armor, receives UWE's default-On external harmonization (`Extend UWE universal mechanics to external Hive mods`, while preserving Apex's `extra attack slots = 3`), registers the Visceral NPC faction (`131-Visceral_hive.mod`) for same-Hive recognition/recruitment (both **On** by default), wires live player-only `ModifierTable` controls for **`Visceral Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, and exposes the collapsible **Visceral Hive** SubGroup (`Enable Visceral Hive compatibility` = `On`, Restart; [Per-Hive Settings](../../settings/reference.md#per-hive-settings)).
