---
title: Overview
description: Player guide and wiki for Playable Hivers, a Meitou Client mod for Kenshi.
slug: /
---

![Playable Hivers](../_assets/Playable_Hivers_readme_banner.png)

**Playable Hivers** is a [Meitou Client](https://github.com/VlcekM/MeitouClient) mod (`>=0.35.0`, API v9) for Kenshi that makes the **Western Hive**, **Southern Hive**, and **Deadhive (Fogmen)** playable across separate race groups — including playable **Queens** (robotic with active hunger by default, with an optional **Organic Queens** toggle) who can give birth directly into your squad, custom Hive starts, Hive building construction, per-Hive predatory feeding, hostility, recognition, and recruitment mechanics, full **SharedCoop** and **FreeClans** multiplayer support, plus built-in compatibility for 27 popular Hiver Steam Workshop mods.

## What Playable Hivers adds

- **Three native playable Hive groups:** Play as **Western Hive**, **Southern Hive**, and **Deadhive** — each with Worker, Soldier Drone, Prince, and Queen castes. See [Race Overview](../races/overview.md).
- **Playable Queens:** Native playable Queens (`33`/`37`/`41-PlayableHivers.mod`) default to **robotic** physiology (`is robot = true` — Skeleton Repair Kits, Skeleton Repair Beds, Oil) with an active `3.0` hunger rate (rendered and fed natively in Meitou Client `>=0.35.0` via `HungryRobotsEatFix` to fuel births) and a `60–90` movement speed skill range, plus a top-level **Races → Organic Queens** toggle (default **Off**, restart required) to convert all playable Queens (native and external) to organic (`is robot = false`, First Aid Kits, normal beds, organic blood). See [Queens](../races/queens.md).
- **Queen birthing:** Hold right-click on a selected player Queen and choose **Give birth** to open a single-select caste picker showing hunger costs, cooldowns, and live 3D caste previews to spawn new Drones, Soldiers, Princes, and Queens directly into your squad. See [Hive Birth & Reproduction](../mechanics/hive-birth.md).
- **Predatory Feeding & bloodspatter:** Configurable per Hive (enabled by default for Deadhive) to feed on corpses, unconscious targets, and restrained captives — consuming their body parts to restore hunger, complete with eating animations, overhead progress bars, stealth/crime rules, and victim-coloured bloodspatter that dries and washes off in rain or water. See [Predatory Feeding](../mechanics/predatory-feeding.md).
- **Faction relations, trade & recruitment:** Per-Hive **Attacked on sight** hostility (On by default for Deadhive), live **Western Hivers trade with this Hive** toggles (including Western robotics shopkeepers), generalized **NPC Hive recognition**, and guarded **same-Hive NPC recruitment**. See [Faction Relations & Hostility](../mechanics/faction-relations.md) and [Same-Hive Recruitment](../mechanics/recruitment.md).
- **Hive starts & buildings:** Four custom starts (**Exiled Queen**, **Exiled Troupe**, **Deadhive Queen**, **Fog Prince**), expanded **The Hive Exile**, **Hive Buildings** research (`Hive Commune Hut` at 16 Building Materials (fallback when unoverridden) & `Hive Queen Throne` at vanilla 4 Building Materials, plus default-On Hive building mod integration), and an optional vendor blueprint roll. See [Scenario Overview](../scenarios/overview.md) and [Hive Buildings & Blueprints](../mechanics/hive-buildings-and-blueprints.md).
- **Extensive Workshop mod compatibility:** Load-order-independent compatibility for 27 Hiver race, overhaul, equipment, visual, animation, unlocker, and building mods — with automatic mid-campaign mod-removal recovery. See the [Compatibility Overview & Supported Mods Matrix](../compatibility/overview.md).
- **Localized in 10 languages:** English plus all 9 non-English Kenshi Steam languages (German, Spanish, French, Italian, Japanese, Korean, Portuguese (Brazil), Russian, and Simplified Chinese).

## Where to go next

| If you want to… | Start here |
| --- | --- |
| Install the mod and verify checksums | [Installation & Requirements](./installation.md) |
| Jump straight into your first Hive campaign | [Quick Start](./quick-start.md) |
| Understand the native playable Hives and Queens | [Race Overview](../races/overview.md) |
| Learn exact Queen birth or Predatory Feeding rules | [Hive Birth & Reproduction](../mechanics/hive-birth.md) · [Predatory Feeding](../mechanics/predatory-feeding.md) |
| Look up any setting's exact default, range, or restart rule | [Settings Reference](../settings/reference.md) |
| Combine Playable Hivers with Hiver Workshop mods | [Compatibility Overview & Supported Mods Matrix](../compatibility/overview.md) |
| Fix an issue or collect diagnostic logs | [Troubleshooting](../help/troubleshooting.md) |
