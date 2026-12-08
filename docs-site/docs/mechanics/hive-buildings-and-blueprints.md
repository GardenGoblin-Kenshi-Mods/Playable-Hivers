---
title: Hive Buildings & Blueprints
description: Native Hive Buildings research, building material costs, starter unlocks, and optional vendor blueprint rolls in Playable Hivers.
---

Playable Hivers lets player-run Hives build vanilla Kenshi's organic Hive village structures without requiring external building mods.

## Included Hive structures

The **Hive Buildings** research (`level 1`, `Core` category, blueprint-only, `6` research time, cost `2` Books, blueprint value `1200` Cats) unlocks **two** vanilla Hive structures:

1. **Hive Commune Hut** (`16` Building Materials — lowered from vanilla `50` to match vanilla Storm House cost unless a third-party building mod overrides its cost/materials)
2. **Hive Queen Throne** (`4` Building Materials — vanilla cost, or any third-party building mod override)

This lets an exiled Hive construct its first village early in a campaign while letting third-party building mods keep their own costs and material recipes intact.

## How to unlock Hive Buildings

You have two ways to obtain **Hive Buildings** depending on your settings:

### 1. Unlocked at start (default for Hive starts)

- **Setting:** **Starts → Starter Hive Buildings research** (default **On**, applies live on New Game — see [Starts Settings](../settings/reference.md#starts)).
- When **On**, any new game whose finalized starting party includes at least one Hiver (including Hive starts and non-Hiver starts such as **Nobodies** or **Wanderer**) begins with **Hive Buildings** unlocked immediately (including any enabled Hive building mod integrations) alongside Kenshi's normal default start research.
- Turn **Starter Hive Buildings research** **Off** before starting a New Game if you want to earn Hive structures through blueprint progression instead.

### 2. Purchasing the blueprint from vendors (enabled by default)

- **Settings:** **Blueprints → Sell Hive Buildings blueprint** (default **On**, live) and **Blueprints → Hive Buildings blueprint rarity** (`0.25–5.0×`, default `1.0×`, live — see [Blueprints Settings](../settings/reference.md#blueprints)).
- When **Sell Hive Buildings blueprint** is **On**, the **Hive Buildings** blueprint can roll across **7** town and caravan vendor lists:
  - Town construction goods (`weight 5`)
  - Town adventure shops (`weight 4`) and low-food adventure shops (`weight 4`)
  - Rare blueprint vendors (`weight 20`)
  - Hive shops (`weight 5`)
  - Caravan survival (`weight 3`) and caravan materials (`weight 3`)
- Scaling **Hive Buildings blueprint rarity** multiplies these weights (minimum `1`) on **new or refreshed vendor inventories** — stock already generated in an active save is not modified until the vendor restocks.

:::note Optional Hive building mods
If you want even more Hive structures and custom Hive research trees, Playable Hivers also supports **Hive Buildings (`HiveBuildings.mod`)** and **Hoser's Hive Buildings** out of the box — see [Hive Building Mods Compatibility](../compatibility/buildings/hive-building-mods.md).
:::
