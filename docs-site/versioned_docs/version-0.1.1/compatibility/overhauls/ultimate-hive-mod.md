---
title: Ultimate Hive Mod (UHM)
description: Playable Hivers compatibility guide for Ultimate Hive Mod — Eastern & Northern lineages, weather immunities, Queen/Hive rebalance, Praetorian half-HP balance, and preserved NPC campaigns.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Compilation / Overhaul** | **Ultimate Hive Mod** | [Workshop `3178825357`](https://steamcommunity.com/sharedfiles/filedetails/?id=3178825357) | `Ultimate Hive Mod.mod` | Optional (load in any order) |
| **Upstream Dependency (by UHM)** | **Just a Hiver Mod** | [Workshop `1394434292`](https://steamcommunity.com/sharedfiles/filedetails/?id=1394434292) | `Just a Hiver Mod.mod` | Required by UHM itself (also supported by Playable Hivers) |

All Ultimate Hive Mod content, lore, factions, campaigns, and rebalances belong to the original author(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=3178825357) for full credits.

---

## Integration summary

**Ultimate Hive Mod (UHM)** is a major Hiver compilation and rebalance overhaul adding new Hives, per-Hive weather immunities, Queen self-healing and stat overhauls, Praetorian HP rebalancing, and faction campaigns. Playable Hivers integrates UHM load-order-independently and lets you toggle each UHM mechanic category individually under **Compatibility — Ultimate Hive Mod** (plus shared `Hiver Shell` and Queen natural armour controls under **Compatibility — Just a Hiver Mod**).

## Lineages included or touched by UHM

- **[Eastern Hive](../lineages/eastern-hive.md):** Cloned into Playable Hivers (Worker, Soldier, Prince; UHM does not ship an Eastern Queen or Praetorian).
- **[Northern Hive](../lineages/northern-hive.md):** UHM's Northern Hive (`23`) and Northern Hive Titan (`22`) are automatically correlated with standalone `Northern Hive Race.mod` and `UWE` (`Northern Hive Race.mod` > UWE > UHM), with UHM Titan serving as Praetorian fallback if no standalone/UWE Praetorian is loaded.
- **External Hive interactions ([Pearl](../lineages/pearl-hive.md), [Dark](../lineages/dark-hive.md), [Primordial](../lineages/primordial-hive.md)):**
  - When `Pearl Hive Praetorian.mod` is loaded, Playable Hivers suppresses UHM's duplicate `Pearl Hive Executor` (`5007342`). Without `Pearl Hive Praetorian.mod`, `Pearl Hive Executor` stays registered under Pearl Hive so per-Hive settings still apply.
  - Turning **Apply UHM Hive & Queen stat rebalance** Off cleanly restores Dark Praetorian `self healing = true`, Pearl Hive's `4.0–5.0` heal rate / `0.15` bleed rate, and Primordial Hive baselines.

## Preserved from UHM vs. Playable Hivers integration

### Preserved natively from UHM

- **UHM non-Western Hive shopkeepers:** Eastern, Northern, Dark, and Primordial Hive robotics/town shopkeepers remain completely untouched to preserve UHM lore.
- **`Primordial Crusade` campaign & NPC factions:** Left untouched.

### Propagated & controlled by Playable Hivers

All settings below are **Restart**-scoped ([Settings Reference](../../settings/reference.md#compatibility-settings)):

- **Per-Hive weather immunities** (**Compatibility — Ultimate Hive Mod → Apply UHM per-Hive weather immunities**, default **On**): Propagates `Gas` on Western/Praetorians, `Burning` on Southern/Praetorians, `Gas + Burning + DustStorm` on Queens, `DustStorm` on Dark Hive, and `Gas + Burning` on Primordial Hive. Turning Off strips UHM-added non-Acid immunities while keeping each source mod's native immunities.
- **Hive & Queen stat rebalance** (**Compatibility — Ultimate Hive Mod → Apply UHM Hive & Queen stat rebalance**, default **On**): Propagates UHM's Queen `self healing` / `100` HP / `100` blood / vision and Southern/Deadhive/Praetorian/external stat rebalances. Turning Off restores vanilla and external source-mod baselines cleanly.
- **Shirt slot unlocks** (**Compatibility — Ultimate Hive Mod → Apply UHM equipment slot unlocks**, default **On**): Propagates `no shirts = false` on Deadhive, Queens, and Praetorians.
- **Praetorian ~half-HP balance** (**Compatibility — Ultimate Hive Mod → Normalize Praetorian HP (UHM half-HP balance)**, default **On** when any Praetorian is loaded): Normalizes all registered playable Praetorians to UHM's ~half-HP scale (`300` Head / `250` Body standard, `250/200` Deadhive, `350/300` Dark Hive) regardless of load order. Turning Off restores full Hives Expanded Praetorian HP (`600/400/350` standard, `400/300/250` Deadhive, `500/400/350` Dark Hive).
- **Shared `Hiver Shell` helmets & Queen natural armour:** Controlled under **Compatibility — Just a Hiver Mod** (**Allow Hiver Shell helmets on Soldiers & Praetorians** and **Apply Hive Queen natural armour**, both default **On**) — see [Just a Hiver Mod](../equipment-visuals/just-a-hiver-mod.md).

### Redundant UHM overlaps handled automatically

- Duplicate `Dead Hive` group (`333-Ultimate Hive Mod.mod`) and competing race unlocks are auto-suppressed from character creation.

## Related guides

- [Eastern Hive Lineage Guide](../lineages/eastern-hive.md)
- [Northern Hive Lineage Guide](../lineages/northern-hive.md)
- [Just a Hiver Mod](../equipment-visuals/just-a-hiver-mod.md)
- [Settings Reference — Compatibility Settings](../../settings/reference.md#compatibility-settings)
