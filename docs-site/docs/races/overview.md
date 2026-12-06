---
title: Race Overview
description: Overview of the three native playable Hive groups, four native castes, and shared Hiver traits in Playable Hivers.
---

Standalone Playable Hivers makes three distinct Hive lineages playable in **separate race groups** during character creation and New Game starts:

- **[Western Hive](./western-hive.md)** (`Hive` group)
- **[Southern Hive](./southern-hive.md)** (`Southern Hive` group)
- **[Deadhive / Fogmen](./deadhive-fogmen.md)** (`Deadhive` group)

Each native Hive includes **four playable castes**: **Worker Drone**, **Soldier Drone**, **Prince**, and a robotic hunger-enabled **[Queen](./queens.md)**.

:::note Native vs. optional-mod races
This section covers **only** the three native Hives and four castes built into standalone Playable Hivers. Giant **Praetorians** and external Hive lineages (such as Pearl, Dark, Primordial, Northern, Veil, Eastern, Midland, Ashen, Visceral, and Hive Life lineages) come from optional Steam Workshop mods documented under [Compatibility](../compatibility/overview.md).
:::

## Native Hive comparison

| Hive | Race Group | Native Castes | Default Birth Costs (W / S / Pr / Q) | Default Newborn KO | Default Attacked on Sight | Default Feeding (Corpse / Incap.) |
| --- | --- | --- | --- | --- | --- | --- |
| **[Western Hive](./western-hive.md)** | `Hive` | Worker Drone, Soldier Drone, Prince, Hive Queen | `100 / 180 / 230 / 230` | `600 s` | Off | Off / Off |
| **[Southern Hive](./southern-hive.md)** | `Southern Hive` | Southern Hive Worker Drone, Soldier Drone, Prince, Queen | `100 / 180 / 230 / 230` | `600 s` | Off | Off / Off |
| **[Deadhive](./deadhive-fogmen.md)** | `Deadhive` | Deadhive Worker, Soldier, Prince, Queen | **`50 / 90 / 115 / 115`** | **`300 s`** | **On** | **On / On** |

All three native Hives default to **Acid immunity = On**, **Consume raw foods (meat, teeth, fish) = On**, and **Western Hivers trade with this Hive = Off**.

## Shared native Hiver traits

Playable Hivers marks the base Southern Hive, Deadhive, and Western Queen races playable in place from the merged game database (adding only Southern and Deadhive Queens at startup) and applies player-only Acid immunity, raw-food diets, and Queen speed through MeitouClient's per-character modifier table:

- **Raw foods diet:** Controlled per Hive by **Consume raw foods (meat, teeth, fish)** (default **On**, requires restart). When On, playable Hivers can eat `Raw Meat`, `Foul Raw Meat`, `Human Teeth`, and any loaded raw special food (`item function = 15`). Turning it Off for a Hive removes raw foods from that Hive's playable castes.
- **Acid immunity:** Controlled live per Hive by **Acid immunity** (default **On**). Protects against acid rain, acid water, and acid ground without affecting non-acid weather immunities.
- **Soldier helmet rule:** Playable Soldier castes (`Hive Soldier Drone`, `Southern Hive Soldier Drone`, `Deadhive Soldier`) follow vanilla's `no hats = true` head-slot restriction.
- **Shirt & vanilla Hive gear parity:** Vanilla Hive shirts work on Southern Hivers as well as Western Hivers, and human-restricted shirts/helmets remain properly excluded.
- **Racial dialogue recognition:** NPC dialogue word swaps recognize Southern Hivers, Deadhive, and Queens as **Hive** (and **Hiveless** / **no-hive** where applicable) instead of falling through to vanilla's **Human** fallback.

## Per-Hive customization

Every native Hive has its own collapsible settings panel under **Settings → Mods → Playable Hivers → `<Hive>`**, allowing you to tune birth hunger costs, newborn recovery duration, Western Hive shopkeeper trade, attack-on-sight hostility, predatory feeding, acid immunity, and raw foods independently for each Hive. See [Per-Hive Settings](../settings/reference.md#per-hive-settings).
