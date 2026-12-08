---
title: Exiled Queen & Exiled Troupe
description: Supported Hub custom starts for Western, Southern, and Deadhive campaigns, plus a Southern Hive Exile roleplay setup.
---

**Exiled Queen** and **Exiled Troupe** are **real custom starts** shipped by Playable Hivers at **The Hub**, designed for building a brand-new Hive empire from scratch using any of the three native Hives.

## Exiled Queen {#exiled-queen}

> *"Cast out from your brood with a single attendant drone and abandoned to the wastes. Build a new hive or perish."*

| Attribute | Value |
| --- | --- |
| **Start type** | Real custom start (`Exiled Queen`) |
| **Required mods** | Standalone Playable Hivers only |
| **Location** | The Hub |
| **Starting Cats** | `0` |
| **Starting gear** | Unarmed, no custom starting gear/inventory |
| **Starting squad (2 characters)** | 1 **Hive Queen** + 1 **Worker Drone** |
| **Selectable races** | All 12 native adult Western, Southern, and Deadhive forms |
| **Starter research** | **Hive Buildings** (when **Starter Hive Buildings research** is On and your starting party includes a Hiver; normal vanilla default start applies) |

### Campaign flow

- You begin penniless and unarmed in the Border Zone with a single attendant Worker Drone and a **robotic** Queen by default (`is robot = true`, `3.0` hunger rate — needing **Skeleton Repair Kits / Skeleton Repair Beds** for medical repairs unless **Races → Organic Queens** is enabled).
- Your first priority is steady food income alongside securing Skeleton Repair Kits for your Queen (if robotic): mine copper, loot battlefield scavengers, or hunt animals (remember **Consume all raw foods (meat, teeth, fish)** is On by default, so raw meat from bonedogs or river raptors feeds your Queen immediately!).
- Once your Queen reaches `100` hunger (or `180` / `230` for Soldiers / Princes), hold right-click her for **Give birth** to grow your squad — and keep a hunger buffer so she does not pass out from malnutrition after giving birth (**Birth → Queen unconscious after birth = Off** does not prevent malnutrition KO). See [Hive Birth & Reproduction](../mechanics/hive-birth.md).
- Note that Western Hive traders default to **Western Hivers trade with this Hive = Off**, rejecting your exiled brood until you opt On in [Per-Hive Settings](../settings/reference.md#per-hive-settings).

---

## Exiled Troupe {#exiled-troupe}

> *"Three Hive castaways — Worker, Soldier Drone and Prince — left to scrap together a new brood in the wastes."*

| Attribute | Value |
| --- | --- |
| **Start type** | Real custom start (`Exiled Troupe`) |
| **Required mods** | Standalone Playable Hivers only |
| **Location** | The Hub |
| **Starting Cats** | `0` |
| **Starting gear** | Unarmed, no custom starting gear/inventory |
| **Starting squad (3 characters)** | 1 **Worker Drone** + 1 **Soldier Drone** + 1 **Prince** |
| **Selectable races** | All 12 native adult Western, Southern, and Deadhive forms |
| **Starter research** | **Hive Buildings** (when **Starter Hive Buildings research** is On and your starting party includes a Hiver; normal vanilla default start applies) |

### Campaign flow

- Built for players who want a classic three-caste Hiver exile party without starting with a Queen.
- If **Races → Playable Queens** is On, you can still customize any of the three starting slots into a Queen — or keep a Queenless nomadic troupe and focus on trade, stealth, or outpost building.

---

## Southern Hive Exile (roleplay setup) {#southern-hive-exile-roleplay-setup}

:::info Roleplaying recommendation (not a separate native start)
Standalone Playable Hivers does not add a dedicated start named "Southern Hive Exile" (that start comes from [Universal Wasteland Expansion](../compatibility/overhauls/universal-wasteland-expansion.md)). However, you can easily play a standalone Southern Hive exile campaign using **Exiled Queen**, **Exiled Troupe**, or vanilla **The Hive Exile**.
:::

### Suggested setup

1. Pick **Exiled Queen** (for a banished Southern Queen and attendant) or **Exiled Troupe** (for a trio of Southern outcasts), and switch every squad member to **Southern Hive** castes in character creation.
2. Optional live setting tweaks ([Settings Reference](../settings/reference.md)):
   - Keep **Southern Hive → Western Hivers trade with this Hive = Off** so Western villages treat your red-shelled exiles with suspicion.
   - Keep **Hive Factions → NPC Hives recognize matching player Hivers = On** and **Allow NPC Hive recruitment = On** (both On by default) if you plan to march southeast into the Royal Valley and rally unprovoked Southern Hive patrols under your Queen's banner — or toggle them **Off** for a hostile banished-Hive run.
   - Turn **Starts → Starter Hive Buildings research** **Off** and keep **Blueprints → Sell Hive Buildings blueprint** **On** if you want to hunt down the Hive Buildings blueprint from shops before establishing a rival Southern settlement.
