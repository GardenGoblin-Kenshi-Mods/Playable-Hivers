---
title: Hive Building Mods
description: Compatibility guide for Hive Buildings (HiveBuildings.mod) and Hoser's Hive Buildings — structures, research progression, and starter research toggles.
---

Playable Hivers already includes its own native **[Hive Buildings research](../../mechanics/hive-buildings-and-blueprints.md)** (6 vanilla Hive structures at `16` Building Materials). If you want expanded Hive architecture and custom Hive research trees, Playable Hivers provides built-in, load-order-independent compatibility for two popular Hive building mods.

## Mod links & attribution

| Role | Mod | Creator / Attribution | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- | --- |
| **Buildings & Research Mod** | **Hive Buildings** | CamelSpyd3r *(verified in mod metadata)* | [Workshop `1828950009`](https://steamcommunity.com/sharedfiles/filedetails/?id=1828950009) | `HiveBuildings.mod` | Optional (load in any order) |
| **Buildings Mod** | **Hoser's Hive Buildings** | See Workshop listing | [Workshop `2390756295`](https://steamcommunity.com/sharedfiles/filedetails/?id=2390756295) | `Hoser_Hive_Buildings.mod` | Optional (load in any order) |

All custom structures, meshes, interiors, and research trees belong to their original authors.

---

## Hive Buildings (`HiveBuildings.mod`) {#hive-buildings-hivebuildingsmod}

### What the original mod provides

- Adds expanded buildable Hive structures governed by custom research technologies: **`Hive Technology`** (`4999122-HiveBuildings.mod`) and **`Campfire Cooking`** (`4999301-HiveBuildings.mod`).

### How Playable Hivers integrates it

- **Header-gated detection:** Playable Hivers checks specifically for `HiveBuildings.mod` in the loaded mod headers (`GameDatabase.Headers`) so stray embedded copies of its records in unrelated mods (such as `Pearl Hive.mod`) never trigger false positives.
- **Natural progression by default:** By default, Hive starts do **not** unlock `Hive Technology` or `Campfire Cooking` at New Game so you can research them naturally through your tech bench.
- **Optional starter unlock:** When `HiveBuildings.mod` is loaded, Playable Hivers exposes **Starts → Starter Hive Technology research** (default **Off**, live on New Game — see [Starts Settings](../../settings/reference.md#starts)). Turning it **On** unlocks `Hive Technology` and `Campfire Cooking` on Hive starts automatically via `StarterHiveResearchPatch` without mutating any mod's FCS `research` lists.
- **Test start behavior:** On the optional **All Hivers (Test)** start, enabling **Starter Hive Technology research** unlocks all loaded `HiveBuildings.mod` research so you can inspect every structure immediately.

---

## Hoser's Hive Buildings (`Hoser_Hive_Buildings.mod`) {#hosers-hive-buildings-hoser_hive_buildingsmod}

### What the original mod provides

- Adds **13** buildable Hive structures attached directly to Kenshi's vanilla research tree (starting from `_Default Start`).

### How Playable Hivers integrates it

- **Works out of the box with zero extra toggles:** Because Playable Hivers preserves `_Default Start` on all Hive starts and grants starter Hive research cleanly in a new-game postfix (`StarterHiveResearchPatch`), all 13 of Hoser's structures appear in your build menu normally as you progress through vanilla research.
- **Test start behavior:** On the optional **All Hivers (Test)** start, when **Starts → Starter Hive Buildings research** is **On**, Playable Hivers also unlocks all research tied to loaded `Hoser_Hive_Buildings.mod` buildings for convenient testing.

---

## Key differences at a glance

| Aspect | Native Playable Hivers | `HiveBuildings.mod` (`1828950009`) | `Hoser_Hive_Buildings.mod` (`2390756295`) |
| --- | --- | --- | --- |
| **Structures added** | 6 vanilla Hive structures (`16` Building Materials) | Expanded custom Hive structures | 13 Hive structures |
| **Research requirement** | `Hive Buildings` (unlocked at start when **Starter Hive Buildings research** is On) | Custom `Hive Technology` & `Campfire Cooking` | Vanilla research (`_Default Start` onward) |
| **Starter unlock setting** | **Starts → Starter Hive Buildings research** (default **On**) | **Starts → Starter Hive Technology research** (default **Off**) | Automatic (no extra setting needed) |
| **Safe to use together?** | Yes | Yes | Yes |
