---
title: Southern Hive
description: Playable Southern Hive castes, dialogue and equipment parity, and default settings in Playable Hivers.
---

The **Southern Hive** (`Southern Hive` race group) unlocks all four Southern Hive castes — **Southern Hive Worker Drone**, **Southern Hive Soldier Drone**, **Southern Hive Prince**, and an explicit organic **Southern Hive Queen** — in their own dedicated race group by unlocking vanilla Kenshi's Southern Hive race definitions directly in-place.

## Castes

| Caste | Role & Baseline Notes |
| --- | --- |
| **Southern Hive Worker Drone** | Vanilla Southern Worker unlocked directly in-place (`57772-Newwworld.mod`) with full Hiver weather/acid immunity and raw foods diet. |
| **Southern Hive Soldier Drone** | Vanilla Southern Soldier unlocked directly in-place (`57771-Newwworld.mod`) with standardized `no hats = true` head-slot rule (or `Hiver Shell`-only when loaded) and full Hiver baseline traits. |
| **Southern Hive Prince** | Vanilla Southern Prince unlocked directly in-place (`57770-Newwworld.mod`); qualifies as a default same-Hive recruiter when recruitment is enabled. |
| **[Southern Hive Queen](./queens.md)** | Complete explicit playable organic Queen (`37-PlayableHivers.mod`; `is robot = false`, `hunger rate = 3.0`, speed skill `60–90`) capable of birthing Southern Hive Workers, Soldier Drones, Princes, and Queens without altering vanilla's robotic NPC Queen. Uses Western Queen visuals by default unless an optional visual mod is installed (see [Compatibility](../compatibility/equipment-visuals/queen-retexture.md)). |

Because vanilla Southern Hive Workers, Soldiers, and Princes are unlocked directly in-place (with only the organic Queen separated from vanilla's robotic NPC Queen), NPC Southern Hive squads, faction checks, and third-party patches match natively with zero duplicate race clutter.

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
