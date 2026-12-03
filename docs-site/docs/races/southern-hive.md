---
title: Southern Hive
description: Playable Southern Hive castes, dialogue and equipment parity, and default settings in Playable Hivers.
---

The **Southern Hive** (`Southern Hive` race group) unlocks all four Southern Hive castes — **Southern Hive Worker Drone**, **Southern Hive Soldier Drone**, **Southern Hive Prince**, and an organic **Southern Hive Queen** — in their own dedicated race group, cloned cleanly from vanilla Kenshi's Southern Hive race definitions at runtime.

## Castes

| Caste | Role & Baseline Notes |
| --- | --- |
| **Southern Hive Worker Drone** | Cloned from vanilla Southern Worker with full Hiver weather/acid immunity and raw foods diet. |
| **Southern Hive Soldier Drone** | Cloned from vanilla Southern Soldier with standardized `no hats = true` head-slot rule and full Hiver baseline traits. |
| **Southern Hive Prince** | Cloned from vanilla Southern Prince; qualifies as a default same-Hive recruiter when recruitment is enabled. |
| **[Southern Hive Queen](./queens.md)** | Playable organic Queen (`is robot = false`, `hunger rate = 3.0`, speed skill `60–90`) capable of birthing Southern Hive Workers, Soldier Drones, Princes, and Queens. Uses Western Queen visuals by default unless an optional visual mod is installed (see [Compatibility](../compatibility/equipment-visuals/queen-retexture.md)). |

Vanilla NPC Southern Hive races remain untouched inside the `Southern Hive` group so NPC Southern Hive squads and dialogue checks work normally, while Playable Hivers hides those unplayable NPC duplicates from character creation.

## Gameplay behavior & defaults

- **Equipment parity:** Vanilla Hive shirts (such as Hive Vest, Leather Hive Vest, and Hive Chain Shirt) are propagated onto playable Southern Hivers automatically, while human-only helmets and shirts stay properly restricted.
- **Dialogue recognition:** World NPCs address Southern Hivers as **Hive** (never falling back to **Human**).
- **Western Hive trade:** Defaults to **Off** (**Western Hivers trade with this Hive**), so Western Hive general and robotics shopkeepers reject Southern Hivers as Hiveless until toggled On live.
- **NPC Southern Hive faction:** By default, **Hive Factions → NPC Hives recognize matching player Hivers** and **Allow NPC Hive recruitment** are **On**, so unprovoked Southern Hive patrols spare your Southern Hive characters (without sparing squadmates from other races/Hives) and Southern Princes/Queens can recruit eligible non-unique, non-trader Southern Hive NPCs. Toggle either Off live midgame to restore vanilla hostility rules. See [Faction Relations & Hostility](../mechanics/faction-relations.md) and [Same-Hive Recruitment](../mechanics/recruitment.md).
- **Acid immunity & raw foods:** Both default to **On**.
- **Hostility & predatory feeding:** **Attacked on sight**, **Consume corpses**, and **Feed on incapacitated** default to **Off**.
- **Birth costs & recovery:** Default hunger costs are `100` (Drone), `180` (Soldier Drone), `230` (Prince), and `230` (Queen), with `600 s` newborn recovery unconsciousness.

## Settings & related guides

- Configure Southern Hive options under **Settings → Mods → Playable Hivers → Southern Hive** — see [Per-Hive Settings](../settings/reference.md#per-hive-settings).
- Play a Southern Hive campaign via [Exiled Queen, Exiled Troupe, or The Hive Exile](../scenarios/exiled-queen-and-troupe.md#southern-hive-exile-roleplay-setup).
