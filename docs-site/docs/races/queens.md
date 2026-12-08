---
title: Queens
description: Native playable Queens in Playable Hivers — robotic hunger-enabled default, Organic Queens toggle, stats, headgear, birthing role, and visibility controls.
---

Playable Hivers introduces playable **Queens** for all three native Hives:

- **Hive Queen** (Western Hive)
- **Southern Hive Queen** (Southern Hive)
- **Deadhive Queen** (Deadhive / Fogmen)

:::note Looking for Praetorians or alternate Queen meshes?
Standalone Playable Hivers provides only the three native Queens above. Giant **Praetorians**, alternate Southern/Fog Queen meshes, and zero-hunger robotic Queen overrides come from optional Steam Workshop mods documented under [Compatibility](../compatibility/overview.md) (see [Hives Expanded](../compatibility/equipment-visuals/hives-expanded.md), [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md), and [Unlocked Subraces](../compatibility/unlockers/race-unlockers.md)).
:::

## Queen physiology (Robotic default + Organic Queens toggle)

In vanilla Kenshi, the NPC Hive Queen (`57335-Newwworld.mod`) is a **robotic** Hiver (`is robot = true`, `hunger rate = 3.0`) with slow NPC movement speed (`20–30`). Playable Hivers ships three explicit playable Queen records (`33`, `37`, `41-PlayableHivers.mod`) while leaving vanilla's NPC boss Queen untouched:

| Property | Vanilla NPC Queen | Playable Hivers Native Queen (Default) | With **Races → Organic Queens** On |
| --- | --- | --- | --- |
| Playable | No | **Yes** (toggled live via **Races → Playable Queens**) | **Yes** |
| Physiology (`is robot`) | Robot (`true`) | **Robotic (`true`)** — heals with Skeleton Repair Kits & Skeleton Repair Beds, bleeds Oil | **Organic (`false`)** — heals with First Aid Kits & normal beds, organic blood |
| Hunger rate | `3.0` | **`3.0`** (eats food to fuel births; displayed in the medical panel) | **`3.0`** |
| Movement speed skill range | `20–30` | **`60` min – `90` max** | **`60` min – `90` max** |
| Headgear (`no hats`) | Restricted | **`no hats = true`** by default; automatically unlocks when explicit Queen or All-Hiver headgear (such as *Hiver Shell*) is loaded | Same generalized headgear rule |
| External Queens | — | Preserves each external mod's authored `is robot` setting | Converts all playable Queens (native & external) to organic |
| Shared Hiver traits | — | Acid immunity (live player-only toggle), raw foods diet (live player-only toggle) | Same |
| Visual appearance | Western Hive Queen | Western Hive Queen *(optional distinct Southern/Fog Queen visuals via [Queen Retexture](../compatibility/equipment-visuals/queen-retexture.md))* | Same |

Because playable Queens keep a `3.0` hunger rate regardless of robotic or organic physiology, they consume food substantially faster than ordinary Hivers — making food logistics a central strategic pillar of any Queen-led colony or roaming brood. Deadhive Queens remain eligible for predatory feeding whenever their `hunger rate > 0`.

Toggle **Races → Organic Queens** (default **Off**, requires a game restart) if you prefer organic Queens healed with First Aid Kits and normal beds instead of Skeleton Repair Kits.

## Campaign role

- **Squad reproduction:** Selected living, conscious player Queens unlock the hold-right-click **Give birth** action, allowing you to grow your Hive from a single Queen without relying on bar recruits. See [Hive Birth & Reproduction](../mechanics/hive-birth.md).
- **Same-Hive leadership:** Queens count as leader castes alongside Princes for [Same-Hive Recruitment](../mechanics/recruitment.md) when enabled.
- **Queen starts:** Two custom starts — [Exiled Queen](../scenarios/exiled-queen-and-troupe.md#exiled-queen) and [Deadhive Queen](../scenarios/deadhive-queen.md) — begin with a Queen leading your squad.

## Hiding playable Queens

If you want to play Southern Hive or Deadhive characters **without** playable Queens available in character creation or New Game starts, turn **Races → Playable Queens** **Off** (live setting; see [Races Settings](../settings/reference.md#races)):

- Removes all playable Queens from character creation across every race group and start.
- Hides **Exiled Queen** and **Deadhive Queen** from the New Game list.
- Does **not** remove existing Queens or block birthing in active saves (use **Birth → Allow Queen births** to disable birthing itself).
