---
title: Hive Building Mods
description: Compatibility guide for Hive Buildings (HiveBuildings.mod) and Hoser's Hive Buildings — structures, research progression, and starter research toggles.
---

Playable Hivers already includes its own native **[Hive Buildings research](../../mechanics/hive-buildings-and-blueprints.md)** (`Hive Commune Hut` at a `16` Building Materials fallback when unoverridden, and `Hive Queen Throne` at vanilla `4` Building Materials). If you want expanded Hive architecture and custom Hive research trees, Playable Hivers provides built-in, load-order-independent compatibility for two popular Hive building mods.

## Mod links & attribution

| Role | Mod | Creator / Attribution | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- | --- |
| **Buildings & Research Mod** | **Hive Buildings** | CamelSpyd3r *(verified in mod metadata)* | [Workshop `1828950009`](https://steamcommunity.com/sharedfiles/filedetails/?id=1828950009) | `HiveBuildings.mod` | Optional (load in any order) |
| **Buildings Mod** | **Hoser's Hive Buildings** | See Workshop listing | [Workshop `2390756295`](https://steamcommunity.com/sharedfiles/filedetails/?id=2390756295) | `Hoser_Hive_Buildings.mod` | Optional (load in any order) |

All custom structures, meshes, interiors, and research trees belong to their original authors.

> **Native building-cost fallback:** During `EditLateData` (`BuildingModsCompat`), Playable Hivers lowers `Hive Commune Hut` (`40599-Newwworld.mod`) from vanilla `50` to `16` Building Materials only as a non-destructive fallback when no third-party cost/materials override is present; `Hive Queen Throne` (`62859-Newwworld.mod`) is left untouched at its vanilla `4` Building Materials.

---

## Hive Buildings (`HiveBuildings.mod`) {#hive-buildings-hivebuildingsmod}

### What the original mod provides

- Adds expanded buildable Hive structures governed by custom research technologies: **`Hive Technology`** (`4999122-HiveBuildings.mod`) and **`Campfire Cooking`** (`4999301-HiveBuildings.mod`).

### How Playable Hivers integrates it

- **Header-gated detection:** Playable Hivers checks specifically for `HiveBuildings.mod` in the loaded mod headers (`GameDatabase.Headers`) so stray embedded copies of its records in unrelated mods (such as `Pearl Hive.mod`) never trigger false positives.
- **Included in Hive Buildings tech by default:** When `HiveBuildings.mod` is loaded, **Compatibility — Hive Buildings → Include Hive Buildings mod in Hive Buildings tech** (default **On**, restart required — see [Compatibility Settings](../../settings/reference.md#compatibility-settings)) merges the buildings and items unlocked by `Hive Technology` and `Campfire Cooking` directly into Playable Hivers' **Hive Buildings** research (`47-PlayableHivers.mod`). That way, any new game starting with at least one Hiver (including Hive starts and non-Hiver starts such as Nobodies or Wanderer) begins with them unlocked (when **Starter Hive Buildings research** is On) and the **Hive Buildings** blueprint grants them too.
- **Natural progression option:** Turn **Include Hive Buildings mod in Hive Buildings tech** **Off** (and restart) to leave those buildings purely on `HiveBuildings.mod`'s own research tree.

---

## Hoser's Hive Buildings (`Hoser_Hive_Buildings.mod`) {#hosers-hive-buildings-hoser_hive_buildingsmod}

### What the original mod provides

- Adds **13** buildable Hive structures attached directly to Kenshi's vanilla research tree (starting from `_Default Start`).

### How Playable Hivers integrates it

- **Included in Hive Buildings tech by default:** When `Hoser_Hive_Buildings.mod` is loaded, **Compatibility — Hoser's Hive Buildings → Include Hoser's Hive Buildings in Hive Buildings tech** (default **On**, restart required — see [Compatibility Settings](../../settings/reference.md#compatibility-settings)) merges all of Hoser's research-enabled hive huts, towers, walls, and gates directly into Playable Hivers' **Hive Buildings** research (`47-PlayableHivers.mod`) without leaking unrelated vanilla building/wall research tiers onto Hive starts.
- **Vanilla progression option:** Turn **Include Hoser's Hive Buildings in Hive Buildings tech** **Off** (and restart) to leave Hoser's structures purely on vanilla research progression (`_Default Start` onward).

---

## Key differences at a glance

| Aspect | Native Playable Hivers | `HiveBuildings.mod` (`1828950009`) | `Hoser_Hive_Buildings.mod` (`2390756295`) |
| --- | --- | --- | --- |
| **Structures added** | 2 vanilla Hive structures (`Hive Commune Hut` at `16` Building Materials fallback when unoverridden; `Hive Queen Throne` at vanilla `4` Building Materials) | Expanded custom Hive structures | 13 Hive structures |
| **Research requirement** | `Hive Buildings` (unlocked at start when **Starter Hive Buildings research** is On) | Custom `Hive Technology` & `Campfire Cooking` | Vanilla research (`_Default Start` onward) |
| **Compatibility / unlock setting** | **Starts → Starter Hive Buildings research** (default **On**) | **Compatibility — Hive Buildings → Include Hive Buildings mod in Hive Buildings tech** (default **On**) | **Compatibility — Hoser's Hive Buildings → Include Hoser's Hive Buildings in Hive Buildings tech** (default **On**) |
| **Safe to use together?** | Yes | Yes | Yes |
