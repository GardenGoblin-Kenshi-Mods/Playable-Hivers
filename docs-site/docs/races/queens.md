---
title: Queens
description: Native playable organic Queens in Playable Hivers — physiology, stats, birthing role, and visibility controls.
---

Playable Hivers introduces playable **organic Queens** for all three native Hives:

- **Hive Queen** (Western Hive)
- **Southern Hive Queen** (Southern Hive)
- **Deadhive Queen** (Deadhive / Fogmen)

:::note Looking for Praetorians or alternate Queen meshes?
Standalone Playable Hivers provides only the three native Queens above. Giant **Praetorians**, alternate Southern/Fog Queen meshes, and robotic Queen overrides come from optional Steam Workshop mods documented under [Compatibility](../compatibility/overview.md) (see [Hives Expanded](../compatibility/equipment-visuals/hives-expanded.md), [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md), and [Unlocked Subraces](../compatibility/unlockers/race-unlockers.md)).
:::

## Organic Queen physiology

In vanilla Kenshi, the NPC Western Hive Queen (`57335-Newwworld.mod`) is flagged as a robot (`is robot = true`) with zero hunger drain and very slow movement speed (`20–30`). Playable Hivers ships three complete explicit organic playable Queen records (`33`, `37`, `41-PlayableHivers.mod`) while leaving vanilla's robotic NPC Queen untouched:

| Property | Vanilla NPC Queen | Playable Hivers Native Queen |
| --- | --- | --- |
| Playable | No | **Yes** (toggled live via **Races → Playable Queens**) |
| Physiology (`is robot`) | Robot (`true`) | **Organic (`false`)** |
| Hunger rate | `0.0` (no hunger bar) | **`3.0`** (eats food to fuel births) |
| Movement speed skill range | Slow NPC pace | **`60` min – `90` max** |
| Shared Hiver traits | — | Acid immunity (live toggle), raw foods diet (restart toggle) |
| Visual appearance | Western Hive Queen | Western Hive Queen *(optional distinct Southern/Fog Queen visuals via [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md))* |

Because Queens are organic with a `3.0` hunger rate, they consume food substantially faster than ordinary Hivers — making food logistics a central strategic pillar of any Queen-led colony or roaming brood.

## Campaign role

- **Squad reproduction:** Selected living, conscious player Queens unlock the hold-right-click **Give birth** action, allowing you to grow your Hive from a single Queen without relying on bar recruits. See [Hive Birth & Reproduction](../mechanics/hive-birth.md).
- **Same-Hive leadership:** Queens count as leader castes alongside Princes for [Same-Hive Recruitment](../mechanics/recruitment.md) when enabled.
- **Queen starts:** Two custom starts — [Exiled Queen](../scenarios/exiled-queen-and-troupe.md#exiled-queen) and [Deadhive Queen](../scenarios/deadhive-queen.md) — begin with a Queen leading your squad.

## Hiding playable Queens

If you want to play Southern Hive or Deadhive characters **without** playable Queens available in character creation or New Game starts, turn **Races → Playable Queens** **Off** (live setting; see [Races Settings](../settings/reference.md#races)):

- Removes all playable Queens from character creation across every race group and start.
- Hides **Exiled Queen** and **Deadhive Queen** from the New Game list.
- Does **not** remove existing Queens or block birthing in active saves (use **Birth → Allow Queen births** to disable birthing itself).
