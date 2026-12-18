---
title: Race Overview
description: Overview of the three native playable Hive groups, four native castes, and shared Hiver traits in Playable Hivers.
---

Standalone Playable Hivers makes three distinct Hive lineages playable in **separate race groups** during character creation and New Game starts:

- **[Western Hive](./western-hive.md)** (`Hive` group)
- **[Southern Hive](./southern-hive.md)** (`Southern Hive` group)
- **[Deadhive / Fogmen](./deadhive-fogmen.md)** (`Deadhive` group)

Each native Hive includes **four playable castes**: **Worker Drone**, **Soldier Drone**, **Prince**, and **[Queen](./queens.md)** (robotic with active hunger by default, or organic via **Races → Organic Queens**).

:::note Native vs. optional-mod races
This section covers **only** the three native Hives and four castes built into standalone Playable Hivers. Giant **Praetorians** and external Hive lineages (such as Pearl, Dark, Primordial, Northern, Veil, Eastern, Midland, Ashen, Visceral, and Hive Life lineages) come from optional Steam Workshop mods documented under [Compatibility](../compatibility/overview.md).
:::

## Native Hive comparison

| Hive | Race Group | Native Castes | Default Birth Costs (W / S / Pr / Q) | Default Newborn KO | Default Attacked on Sight | Default Feeding (Corpse / Incap.) |
| --- | --- | --- | --- | --- | --- | --- |
| **[Western Hive](./western-hive.md)** | `Hive` | Worker Drone, Soldier Drone, Prince, Hive Queen | `100 / 180 / 230 / 230` | `600 s` | Off | Off / Off |
| **[Southern Hive](./southern-hive.md)** | `Southern Hive` | Southern Hive Worker Drone, Soldier Drone, Prince, Queen | `100 / 180 / 230 / 230` | `600 s` | Off | Off / Off |
| **[Deadhive](./deadhive-fogmen.md)** | `Deadhive` | Deadhive Worker, Soldier, Prince, Queen | **`50 / 90 / 115 / 115`** | **`300 s`** | **On** | **On / On** |

All three native Hives default to **Acid immunity = On**, **Consume all raw foods (meat, teeth, fish) = On**, and **Western Hivers trade with this Hive = Off**.

## Shared native Hiver traits

Playable Hivers unlocks vanilla Southern Hive and Deadhive races directly in-place (`playable = true`), ships complete explicit playable Queen records (`Hive Queen`, `Southern Hive Queen`, `Deadhive Queen` — robotic with `3.0` hunger by default, or organic via **Races → Organic Queens**) without touching vanilla's NPC Queen, and ensures consistent baseline Hiver traits across all playable castes:

- **Raw foods diet:** Controlled **live midgame** per Hive by **Consume all raw foods (meat, teeth, fish)** (default **On**). When On, adds all raw special foods (`Raw Meat`, `Foul Raw Meat`, `Human Teeth`, UWE/modded raw fish, and any loaded `item function = 15` raw food) as edible sources for player Hivers of that Hive via Meitou's `ModifierTable`. Turning it Off removes Playable Hivers' modifier so Meitou defaults natively to each race's merged FCS `special food` list (including Playable Hivers' standardized caste FCS baseline — `Foul Raw Meat` + `Raw Meat` + `Human Teeth` for Workers and Soldiers, `Raw Meat` only for Princes and Queens — and compatible modded Hive race defaults) without touching wild NPCs.
- **Acid immunity:** Controlled live per Hive by **Acid immunity** (default **On**). Applies strictly to **player Hivers** via Meitou's `ModifierTable` without mutating wild NPCs, protecting against acid rain, acid water, and acid ground without affecting non-acid weather immunities.
- **Headgear rules (`no hats`):** Workers and Princes keep `no hats = false`. Soldiers (`Hive Soldier Drone`, `Southern Hive Soldier Drone`, `Deadhive Soldier`), Praetorians (when loaded), and Queens default to `no hats = true` (preserving external pure-FCS hat-unlocking mods if loaded, including forwarding `no hats = false` from vanilla `57335-Newwworld.mod` onto `33`/`37`/`41`), and auto-unlock `no hats = false` whenever **`Hiver Shell`** or any caste-targeting Hiver-only helmet mod / registered headgear (`HiverHeadgearRegistry`) is loaded — while keeping human helmets (e.g., `Karuta` / `Kusari Zukin`) and UWE/Hives Expanded/UHM/Pearl Worker-intended multi-caste helmets excluded.
- **Shirts, shoes & vanilla Hive gear parity:** All non-Queen playable Hivers have `no shirts = false` for Hiver-whitelisted shirts (such as `Hive Vest`, `Leather Hive Vest`, `Hive Chain Shirt`, and Hives Expanded shirts), while vanilla human-restricted shirts and helmets remain properly excluded. **Queens** default to `no shirts = true` and auto-standardize to `no shirts = false` across all active playable Queens whenever a loaded real mod unlocks Queen shirts (e.g., JHM, UHM, UWE, Visceral Hive). **Shoes (`no shoes`):** All Hivers default to vanilla `no shoes = true` while preserving any external shoe/boot-unlocking mod (`no shoes = false`) without overriding it — and automatically propagating detected per-caste vanilla shoe unlocks and `slot == 9` Hiver boot whitelists additively across matching built-in, Praetorian, external, and Queen Hiver castes.
- **Creation-screen standardized names:** By default (**Races → Standardize Hiver race names in character creation = On**, live), New Game character creation displays clean standardized names (translated via the active language catalog while keeping Western Hive as `Hive` and preserving Kenshi's native core Western Hive translations in non-English locales) without altering plastic-surgeon screens, in-game HUD, dialogue, FCS records, or saves.
- **Racial dialogue recognition:** NPC dialogue word swaps recognize Southern Hivers, Deadhive, and Queens as **Hive** (and **Hiveless** / **no-hive** where applicable) instead of falling through to vanilla's **Human** fallback.

## Per-Hive customization

Every native Hive has its own collapsible settings panel under **Settings → Mods → Playable Hivers → `<Hive>`**, allowing you to tune birth hunger costs, newborn recovery duration, Western Hive shopkeeper trade, attack-on-sight hostility, predatory feeding, acid immunity, and raw foods independently for each Hive. See [Per-Hive Settings](../settings/reference.md#per-hive-settings).
