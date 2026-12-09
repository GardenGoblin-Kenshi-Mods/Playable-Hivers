---
title: Scenario Overview
description: Supported New Game starts shipped by Playable Hivers versus recommended roleplaying campaign setups.
---

Playable Hivers ships **four custom New Game starts**, extends vanilla **The Hive Exile**, and includes an optional testing start. This section distinguishes **real starts shipped by the mod** from **roleplaying campaign setups** you can configure using existing starts and settings.

## Real starts shipped by Playable Hivers

| Start Name | Type | Starting Squad | Starting Location | Starting Cats | Selectable Native Races | Default Starter Research |
| --- | --- | --- | --- | --- | --- | --- |
| **[Exiled Queen](./exiled-queen-and-troupe.md#exiled-queen)** | Custom start | 1 Hive Queen + 1 Worker Drone | The Hub | `0` | All 12 adult native Hiver forms | Hive Buildings* |
| **[Exiled Troupe](./exiled-queen-and-troupe.md#exiled-troupe)** | Custom start | 1 Worker Drone + 1 Soldier Drone + 1 Prince | The Hub | `0` | All 12 adult native Hiver forms | Hive Buildings* |
| **[Deadhive Queen](./deadhive-queen.md)** | Custom start | 1 Deadhive Queen (stats ~`14`) + 1 Deadhive Soldier (stats ~`33`) + 3 Deadhive Workers (base stats) | Fog Islands `(-71560, -40153)` | `0` | All 4 native Deadhive forms | Hive Buildings* |
| **[Fog Prince](./deadhive-queen.md#fog-prince)** | Custom start | 1 Deadhive Prince + 3 Deadhive Workers | Fog Islands `(-71560, -40153)` | `0` | All 4 native Deadhive forms | Hive Buildings* |
| **The Hive Exile** | Extended vanilla start | 1 solo Hiver (vanilla) | Vanilla Hive Exile start | Vanilla | All 12 adult native Hiver forms | Hive Buildings* |
| **All Hivers (Test)** | Optional test start *(Off by default)* | 1 character of every loaded Playable Hivers race/subrace (1 squad per Hive) | The Hub | `10,000` | All loaded Playable Hivers races | Hive Buildings* |

All four custom starts (**Exiled Queen**, **Exiled Troupe**, **Deadhive Queen**, and **Fog Prince**) begin unarmed with no custom starting gear or inventory.

*\***Hive Buildings** starter research is controlled by **Starts → Starter Hive Buildings research** (default **On**, live on New Game; unlocks automatically for any start whose finalized starting party includes at least one Hiver, including non-Hiver starts such as Nobodies or Wanderer — see [Starts Settings](../settings/reference.md#starts)).*

### Visibility controls

- **Starts → Enable custom Hive starts** (default **On**, live): Hides **Exiled Queen**, **Exiled Troupe**, **Deadhive Queen**, and **Fog Prince** while preserving vanilla **The Hive Exile**.
- **Races → Playable Queens** (default **On**, live): When Off, hides **Exiled Queen**, **Deadhive Queen**, and any detected external Queen-led starts (while keeping **Exiled Troupe**, **Fog Prince**, and **The Hive Exile**) and removes Queens from character creation.
- **Starts → All-Hivers test start** (default **Off**, live): Shows the **All Hivers (Test)** start for inspecting loaded races or testing mod combinations (also appears automatically when `MEITOU_PLAYABLE_HIVERS_DEBUG=1` is set).

## Roleplaying setups (not separate native starts)

- **[Southern Hive Exile (Roleplay Setup)](./exiled-queen-and-troupe.md#southern-hive-exile-roleplay-setup):** Standalone Playable Hivers does not add a separate Southern Hive Exile start, but **Exiled Queen**, **Exiled Troupe**, and **The Hive Exile** all let you choose Southern Hive castes directly in character creation. *(For a dedicated `The Southern Hive Exile` start, see [Universal Wasteland Expansion](../compatibility/overhauls/universal-wasteland-expansion.md).)*
- **Optional-mod scenarios:** External Hive race mods and overhauls add their own starts (such as `Wrath of the Fog` in UWE or starts in Hive Life, Dark Hive, and Visceral Hive). Playable Hivers reconciles those starts automatically — see the relevant [Compatibility](../compatibility/overview.md) guide.
