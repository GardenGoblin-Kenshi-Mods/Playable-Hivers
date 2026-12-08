---
title: Deadhive Queen
description: Supported Fog Islands custom start featuring a Deadhive Queen, veteran Soldier, and three Workers under hostile-on-sight and predatory feeding defaults.
---

**Deadhive Queen** is a **real custom start** shipped directly by Playable Hivers, dropping a Deadhive Queen, a veteran Deadhive Soldier, and three Deadhive Workers into the **Fog Islands** with zero Cats and every major Deadhive mechanic active from minute one:

> *"Deadhive Queen, Deadhive Soldier, and three Deadhive Workers starting in the Fog Islands. Is it lore-friendly? Not at all, but it's fun. With default mod settings, you start hostile to civilized Kenshi yet friendly with, and capable of recruiting, fellow Fogmen. Likewise you can feed your Queen the residents of Kenshi as she births a new hive to cover the continent."*

## Starting conditions

| Attribute | Value |
| --- | --- |
| **Start type** | Real custom start (`Deadhive Queen`) |
| **Required mods** | Standalone Playable Hivers only *(optional [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md) recommended for Fog Queen visuals)* |
| **Location** | Fog Islands — fixed spawn coordinates `(-71560, -40153)` |
| **Starting Cats** | `0` |
| **Starting gear** | Unarmed, no custom starting gear/inventory |
| **Starting squad (5 characters)** | 1 **Deadhive Queen** (robotic by default with `is robot = true` and `3.0` hunger rate; combat/attribute stats around `14`), 1 **Deadhive Soldier** (stats around `33`), 3 **Deadhive Workers** (untouched base stats) |
| **Selectable races** | All 4 native Deadhive castes (`Deadhive Worker`, `Deadhive Soldier`, `Deadhive Prince`, `Deadhive Queen`) |
| **Starter research** | **Hive Buildings** (when **Starter Hive Buildings research** is On and your starting party includes a Hiver; normal vanilla default start applies) |

## Default ruleset in play

Out of the box, Playable Hivers configures **Deadhive** with a distinct survival loop:

- **Attacked on sight = On:** Major towns and non-exempt factions attack your Deadhive characters on sight — you cannot casually walk into Mongrel or Holy Nation cities to buy food or trade. See [Faction Relations & Hostility](../mechanics/faction-relations.md).
- **Consume corpses = On & Feed on incapacitated = On:** Your brood feeds on fallen enemies, downed wanderers, and restrained captives instead of relying on farms or bakeries. See [Predatory Feeding](../mechanics/predatory-feeding.md).
- **50% Queen birth hunger costs & 300 s newborn KO:** Your Queen births Workers for `50` hunger, Soldiers for `90`, and Princes/Queens for `115`, letting you replace losses quickly if you keep your Queen fed. See [Hive Birth & Reproduction](../mechanics/hive-birth.md).
- **NPC Hives recognize matching player Hivers = On & Allow NPC Hive recruitment = On:** Unprovoked wild Fogmen patrols treat your Deadhive brood as kin (sparing your Deadhive characters without sparing non-Deadhive squadmates), and your Queen (or any Deadhive Prince) can recruit roaming Fogmen with `/WREE/! (recruit)`.
- **Acid immunity = On & Consume all raw foods = On:** Both are **live** midgame player-only toggles via `ModifierTable` — protecting you in acid zones and letting you eat `Foul Raw Meat`, `Raw Meat`, `Human Teeth`, and modded raw foods (such as raw fish).

## Recommended optional settings for different flavors

All tweaks below apply **live midgame** via [Settings Reference](../settings/reference.md):

- **Hardcore Outcast:** Turn **Hive Factions → NPC Hives recognize matching player Hivers** **Off** (and optionally **Allow NPC Hive recruitment = Off**) so even wild Fogmen treat your rival Queen as an enemy — your veteran Soldier (`~33` stats) is your lifeline while you ambush isolated patrols to feed your Queen.
- **Any-caste recruiting:** Turn **Hive Factions → Any Hive caste can recruit** **On** so even Deadhive Workers and Soldiers can rally roaming Fogmen.
- **Slower, riskier scavenging:** Lower **Predatory Feeding → Feeding speed** toward `0.15×`–`0.50×` to mirror vanilla Fogman pole speed and add tension while eating near roaming squads.

## Early-game tips & campaign goals

1. **Protect your Queen and veteran Soldier:** Your squad starts unarmed, and your native Deadhive Queen defaults to **robotic** (`is robot = true`, `3.0` hunger rate) with modest starting stats (`~14`) — so she can still **Feed** predatorily (`hunger rate > 0`), while needing **Skeleton Repair Kits / Skeleton Repair Beds** for medical repairs unless **Races → Organic Queens** is enabled. Use your `~33`-stat Soldier to anchor early skirmishes while Workers kite or flank.
2. **Convert victories directly into manpower:** After downing or killing bandits or rival Fogmen, feed your Queen immediately to top off her hunger bar, then birth additional Workers or Soldiers right in the field (remember newborns start unconscious for `300 s` by default, so pick a safe hollow or hilltop first!).
3. **Establish a Fog Islands stronghold:** With **Hive Buildings** unlocked at start (`Hive Commune Hut` at `16` Building Materials fallback when unoverridden, and `Hive Queen Throne` at vanilla `4` Building Materials), you can build an organic Hive settlement in the Fog Islands valleys once you scavenge or produce building materials.
4. **Build a captive larder:** Prisoner poles or cages inside your outpost give your Queen a reliable emergency food reserve for rapid troop production.

---

## Fog Prince {#fog-prince}

**Fog Prince** is a second **real Fog Islands custom start** shipped by Playable Hivers for players who want a lean, non-Queen Deadhive hunting pack from day one:

> *"A Deadhive Prince and three Deadhive Workers starting in the Fog Islands."*

| Attribute | Value |
| --- | --- |
| **Start type** | Real custom start (`Fog Prince`) |
| **Location** | Fog Islands — fixed spawn coordinates `(-71560, -40153)` |
| **Starting Cats** | `0` |
| **Starting gear** | Unarmed, no custom starting gear/inventory |
| **Starting squad (4 characters)** | 1 **Deadhive Prince** (leader) + 3 **Deadhive Workers** |
| **Selectable races** | All 4 native Deadhive castes (`Deadhive Worker`, `Deadhive Soldier`, `Deadhive Prince`, `Deadhive Queen`) |
| **Starter research** | **Hive Buildings** (when **Starter Hive Buildings research** is On and your starting party includes a Hiver; normal vanilla default start applies) |

Because **Fog Prince** is not a Queen start, it remains available even when **Races → Playable Queens** is **Off**, while your Prince can still recruit roaming wild Fogmen directly via `/WREE/! (recruit)` whenever **Hive Factions → Allow NPC Hive recruitment** is **On**.
