---
title: Western Hive
description: Playable Western Hive castes, playable Hive Queen, trade rules, and default settings in Playable Hivers.
---

The **Western Hive** (`Hive` race group) extends Kenshi's vanilla playable Western Hivers by adding a playable **Hive Queen** (robotic with `3.0` hunger by default, or organic via **Races → Organic Queens**) alongside the vanilla Worker Drone, Soldier Drone, and Prince castes.

## Castes

| Caste | Role & Baseline Notes |
| --- | --- |
| **Hive Worker Drone** | Fast runner and laborer; agile but low limb health. Vanilla playable baseline. |
| **Hive Soldier Drone** | Frontline bruiser with reinforced head durability and `no hats = true` by default (preserving pure-FCS hat mods and auto-unlocking for `Hiver Shell` or Soldier-targeting Hiver helmet mods, while excluding human and Worker-intended helmets). Vanilla playable baseline. |
| **Hive Prince** | Balanced leader and specialist caste; qualifies as a default recruiter when [Same-Hive Recruitment](../mechanics/recruitment.md) is enabled. Vanilla playable baseline. |
| **[Hive Queen](./queens.md)** | Playable Queen (`33-PlayableHivers.mod`; robotic by default with `is robot = true`, Skeleton Repair Kits/Beds, Oil, `hunger rate = 3.0`, speed skill `60–90`, `no hats = true` — or organic via **Races → Organic Queens**) capable of birthing new Western Hive Drones, Soldier Drones, Princes, and Queens directly into your squad. |

Playable Hivers preserves vanilla NPC Western Hive race-group memberships intact so vanilla dialogue checks (`DC_IS_SAME_RACE_AS_ME`) continue working without breaking Western Hive villages or caravans.

## Gameplay behavior & defaults

- **Western Hive shopkeepers:** Like vanilla exiled Hivers, Western Hive player characters default to **Western Hivers trade with this Hive = Off**, meaning Western Hive general and robotics shopkeepers reject them as Hiveless. Enable **Western Hive → Western Hivers trade with this Hive** live midgame if you want Western Hive traders (including robotics shops) to trade with your Western Hivers.
- **Acid immunity:** **On** by default (live player-only toggle via `ModifierTable`).
- **Raw foods diet:** **On** by default (`Raw Meat`, `Foul Raw Meat`, `Human Teeth`, and loaded raw foods; **live** midgame player-only toggle via **Western Hive → Consume all raw foods (meat, teeth, fish)** using `ModifierTable` — turning it Off restores merged FCS caste defaults without restarting).
- **Hostility & predatory feeding:** **Attacked on sight**, **Consume corpses**, and **Feed on incapacitated** are all **Off** by default, though you can turn any of them On live for custom roleplay runs.
- **Birth costs & recovery:** Default hunger costs are `100` (Drone), `180` (Soldier Drone), `230` (Prince), and `230` (Queen), with `600 s` newborn recovery unconsciousness.

## Settings & related guides

- Configure Western Hive options under **Settings → Mods → Playable Hivers → Western Hive** — see [Per-Hive Settings](../settings/reference.md#per-hive-settings).
- Recommended starts: [Exiled Queen & Exiled Troupe](../scenarios/exiled-queen-and-troupe.md) or vanilla **The Hive Exile**.
- Learn how birthing works in [Hive Birth & Reproduction](../mechanics/hive-birth.md).
