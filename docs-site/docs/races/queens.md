---
title: Queens
description: Native playable robotic Queens with hunger in Playable Hivers: physiology, stats, birthing role, and visibility controls.
---

Playable Hivers introduces playable **Queens** for all three native Hives:

- **Hive Queen** (Western Hive, using the base `57335-Newwworld.mod` race added to the `Hive` race group)
- **Southern Hive Queen** (Southern Hive, created at startup from the merged base Queen record)
- **Deadhive Queen** (Deadhive / Fogmen, created at startup from the merged base Queen record)

:::note Looking for Praetorians or alternate Queen meshes?
Standalone Playable Hivers provides only the three native Queens above. Giant **Praetorians** and alternate Southern/Fog Queen meshes come from optional Steam Workshop mods documented under [Compatibility](../compatibility/overview.md) (see [Hives Expanded](../compatibility/equipment-visuals/hives-expanded.md) and [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md)).
:::

## Robotic Queen physiology with hunger

In vanilla Kenshi, the Hive Queen (`57335-Newwworld.mod`) is flagged as a robot (`is robot = true`) with a `3.0` hunger rate and slow movement speed (`20–30`). Playable Hivers keeps player Queens robotic while preserving their `3.0` hunger rate and applying a per-character run-speed uplift (`3x`, taking vanilla `20–30` to `60–90`) to player Queens only so wild NPC Queens stay untouched:

| Property | Vanilla NPC Queen | Playable Hivers Player Queen |
| --- | --- | --- |
| Playable | No | **Yes** (toggled live via **Races → Playable Queens**) |
| Physiology (`is robot`) | Robot (`true`) | **Robot (`true`)** (heals with Skeleton Repair Kits, bleeds Oil) |
| Hunger rate | `3.0` | **`3.0`** (eats food to fuel births) |
| Movement speed skill range | Slow NPC pace (`20–30`) | **`60` min – `90` max** (player-only modifier; wild NPCs untouched) |
| Shared Hiver traits | - | Acid immunity and raw foods diet (both live per-character toggles) |
| Visual appearance | Western Hive Queen | Western Hive Queen *(optional distinct Southern/Fog Queen visuals via [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md))* |

Because Queens keep their `3.0` hunger rate, they consume food substantially faster than ordinary Hivers, making food logistics a central strategic pillar of any Queen-led colony or roaming brood.

## Campaign role

- **Squad reproduction:** Selected living player Queens unlock the hold-right-click **Give birth** action, allowing you to grow your Hive from a single Queen without relying on bar recruits. See [Hive Birth & Reproduction](../mechanics/hive-birth.md).
- **Same-Hive leadership:** Queens count as leader castes alongside Princes for [Same-Hive Recruitment](../mechanics/recruitment.md) when enabled.
- **Queen starts:** Two custom starts - [Exiled Queen](../scenarios/exiled-queen-and-troupe.md#exiled-queen) and [Deadhive Queen](../scenarios/deadhive-queen.md) - begin with a Queen leading your squad.

## Hiding playable Queens

If you want to play Southern Hive or Deadhive characters **without** playable Queens available in character creation or New Game starts, turn **Races → Playable Queens** **Off** (live setting; see [Races Settings](../settings/reference.md#races)):

- Removes all playable Queens from character creation across every race group and start.
- Hides **Exiled Queen** and **Deadhive Queen** from the New Game list.
- Does **not** remove existing Queens or block birthing in active saves (use **Birth → Allow Queen births** to disable birthing itself).
