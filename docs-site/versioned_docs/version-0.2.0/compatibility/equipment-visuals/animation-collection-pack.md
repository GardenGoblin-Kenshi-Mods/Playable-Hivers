---
title: MEGA All-In-One Compatibility Pack
description: Playable Hivers compatibility guide for MEGA All-In-One Compatibility Pack (Animation - Collection Pack.mod, Workshop 3066628535) — load order, phantom-stub isolation, explicit Queen animation inheritance, and opt-in ACP Hiver armor overrides.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Animations & Mega-Compatibility Pack** | **MEGA All-In-One Compatibility Pack** *(by Anrhaa)* | [Workshop `3066628535`](https://steamcommunity.com/sharedfiles/filedetails/?id=3066628535) | `Animation - Collection Pack.mod` | Optional (load **above** external race, armor, and overhaul mods) |

All animation wiring, armor cross-references, and mega-pack data belong to **Anrhaa** and the respective animation creators — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=3066628535) for full credits.

---

## Required load order

:::warning Place `Animation - Collection Pack.mod` near the top of your load order
Per Anrhaa's official load-order instructions, **`Animation - Collection Pack.mod` must load ABOVE race mods, armor/equipment mods, visual patches, and overhauls** (only optional `More Combat Stance` rule mods go above it):

1. `More Combat Stance` *(optional, if used)*
2. **`Animation - Collection Pack.mod`** *(MEGA All-In-One Compatibility Pack)*
3. Individual animation mods
4. Race & external Hive mods (`QueenRetexture.mod`, `Dark Hive.mod`, `Pearl Hive.mod`, `Northern Hive Race.mod`, `Hiver_Expansion.mod`, `Universal Wasteland Expansion.mod`, `Ultimate Hive Mod.mod`, etc.)
5. Armor & equipment mods (`Just a Hiver Mod.mod`, `Hive Prosthetics.mod`, etc.)
6. `PlayableHivers.mod` *(can sit anywhere relative to `Animation - Collection Pack.mod` when playing base game alone, or anywhere after `Animation - Collection Pack.mod` when using external Hive mods)*

**Why this matters:** `Animation - Collection Pack.mod` pre-declares ~1,882 third-party `Race` records and ~6,327 `Armour` records as full stub definitions (`Flags = 0xC040` / `0xBD00`) with placeholder meshes and empty textures so animation and armor references merge without requiring 200 hard dependencies. Loading it **after** a real Hiver mod causes those stubs to overwrite that mod's meshes, textures, stats, and armors.

If Playable Hivers detects `Animation - Collection Pack.mod` loaded below any supported Hiver race, visual, equipment, or overhaul mod, it automatically logs an actionable `LOAD ORDER WARNING` naming the affected mod(s) in `log.txt` and displays a one-time startup warning banner.
:::

---

## How it works with Playable Hivers

**MEGA All-In-One Compatibility Pack** integrates automatically out of the box, plus exposes one opt-in armor override toggle under **Settings → Mods → Playable Hivers → Compatibility — Animation Collection Pack** ([Settings Reference](../../settings/reference.md#compatibility-settings)):

- **Opt-in ACP Hiver armor overrides** (**Compatibility — Animation Collection Pack → Apply ACP Hiver armor overrides**, default **Off**, **Restart**):
  - **Off (default):** Reverts ACP's Queen and Prince race additions on 34 Hives Expanded, Pearl Hive, and UHM plate chestplates & helmets, restricts `Northern Hive Berserker Plate Armor` (`88-Ultimate Hive Mod.mod`) strictly to Soldiers & Praetorians, and reverts ACP's Queen additions on 4 Hives Expanded bone armors/helmets (`1535112`, `1535145`, `1535115`, `1535252`) when UHM or UWE is loaded.
  - **On:** Keeps ACP's Hiver armor overrides, extends them consistently across all active playable Queens (and across Princes + Queens on `Northern Hive Berserker Plate Armor` `88`), and preserves ACP-opted-in Hives Expanded bone helmets (`1535115`, `1535252`) through headgear reconciliation (Pass 4).
- **Phantom-stub isolation:** Because `Animation - Collection Pack.mod` pre-declares stub records for uninstalled mods — including all 13 external Hive lineages, companion Queen/Praetorian patches, `QueenRetexture.mod`, `Hives Expanded`, and `Hiver Head Shell` (`1532526-Hiver Shell Experiment.mod`) — Playable Hivers filters out every stub record that has no real owning mod loaded. Uninstalled Hives never appear as phantom settings sections or broken races, and generalized `HiverHeadgearRegistry` discovery ensures phantom stubs never falsely unlock `no hats = false` on Soldiers, Praetorians, or Queens unless a real loaded mod provides `Hiver Shell`, another registered/FCS Hiver-only Soldier or Queen helmet, or a pure-FCS hat-unlocking mod.
- **Preserves real mod provenance when loaded first:** When `Animation - Collection Pack.mod` sits at the top of your load order (as recommended), real race and armor mods load after it and fill in their true meshes, textures, and stats. Playable Hivers looks past `Animation - Collection Pack.mod`'s initial stub definition to recognize the real owning mod (`Hiver_Expansion.mod`, `Universal Wasteland Expansion.mod`, `Just a Hiver Mod.mod`, `Pearl Hive.mod`, etc.), keeping cross-mod armor and shirt propagation 100% intact.
- **Explicit Queen animation inheritance:** Vanilla and external direct-edited Hivers inherit `Animation - Collection Pack.mod`'s 100+ `animation files` references automatically. During `EditLateData`, Playable Hivers also copies all `animation files` references from vanilla `Hive Queen` (`57335-Newwworld.mod`, plus real `QueenRetexture.mod` donors if loaded) onto Playable Hivers' three explicit playable Queens (`33`, `37`, `41-PlayableHivers.mod`) — so custom combat, idle, and furniture animations work on Queens too (this also benefits standalone animation mods!).
- **Deadhive `Gas` & live `Acid` immunity:** `Animation - Collection Pack.mod` adds `Gas` weather immunity alongside `Acid` on vanilla Deadhive castes. Playable Hivers preserves `Gas` immunity non-destructively while keeping `Acid` immunity controlled live by **`Deadhive → Acid immunity`**.
- **Works seamlessly with `Juryrigged - All Races Playable`:** If you also run [Juryrigged - All Races Playable](../unlockers/race-unlockers.md#juryrigged-all-races-playable) (`3544471746`), which depends on `Animation - Collection Pack.mod`, Playable Hivers deduplicates all overlapping Hiver unlocks cleanly while keeping all non-Hiver race unlocks intact.
