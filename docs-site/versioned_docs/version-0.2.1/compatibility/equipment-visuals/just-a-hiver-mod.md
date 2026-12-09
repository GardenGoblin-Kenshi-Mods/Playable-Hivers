---
title: Just a Hiver Mod
description: Playable Hivers compatibility guide for Just a Hiver Mod — 57 race-restricted Hiver armors, automatic Hiver Shell helmet and Hiver Exoskeleton shirt rules, and Queen natural armour.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Equipment & Slot Mod** | **Just a Hiver Mod** | [Workshop `1394434292`](https://steamcommunity.com/sharedfiles/filedetails/?id=1394434292) | `Just a Hiver Mod.mod` | Optional (load in any order; also required by Ultimate Hive Mod) |

All 57 Hiver armors, `Hiver Shell`, `Hiver Exoskeleton`, and slot unlock designs belong to the original Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=1394434292) for full credits.

---

## Preserved from Just a Hiver Mod vs. Playable Hivers integration

### Preserved & propagated automatically

- **57 race-restricted Hiver armors:** Playable Hivers propagates all 57 race-restricted Hiver armor items across every built-in and loaded external playable Hive automatically via `EquipmentCompat`, with zero manual patch needed.
- **`Hiver Shell` helmet compatibility on all playable Hivers:** Whenever **any** loaded mod provides `Hiver Shell` (`1532526-Hiver Shell Experiment.mod` — whether from `Just a Hiver Mod.mod`, `Ultimate Hive Mod.mod`, or standalone `Hiver Shell Experiment.mod`), Playable Hivers automatically unlocks `no hats = false` on **all Soldiers, Praetorians, AND Queens**, extends `Hiver Shell` (`AllHivers`) to **all** active playable Hivers (Workers, Soldiers, Princes, Praetorians, and Queens), and keeps normal head-slot (`slot = 3`) helmets excluded from **both Soldiers/Praetorians AND Queens** (except other headgear registered/discovered via `HiverHeadgearRegistry` or ACP-opted-in bone helmets when **Apply ACP Hiver armor overrides** is On). When no targeted Soldier/Queen headgear is loaded, Playable Hivers preserves each race's merged FCS `no hats` flag (forward-compatible with external pure-FCS hat mods).
- **Hiver shirts, `Hiver Exoskeleton` & standardized Queen shirt unlocking:** All active playable **non-Queen** Hivers automatically have `no shirts = false` and can wear Hiver-whitelisted shirts (including `Hiver Exoskeleton` `1532525` and `Hives Expanded` shirts) while remaining excluded from vanilla Human shirts. Whenever `Just a Hiver Mod.mod` — or any other loaded real mod that enables Queen shirts (such as `Ultimate Hive Mod`, `Universal Wasteland Expansion`, or `Visceral Hive`) — sets `no shirts = false` on a Queen, Playable Hivers automatically standardizes `no shirts = false` and Hiver shirt / `Hiver Exoskeleton` access across **all** built-in (`33`, `37`, `41`) and enabled external playable Queens (while enforcing vanilla `no shirts = true` uniformly across all Queens when no Queen shirt unlocker is loaded).

### Configurable integration controls (**Restart** required)

Under **Settings → Mods → Playable Hivers → Compatibility — Just a Hiver Mod** ([Settings Reference](../../settings/reference.md#compatibility-settings)):

1. **Apply Hive Queen natural armour** (default **On**, visible when `Just a Hiver Mod.mod` or `Ultimate Hive Mod.mod` is loaded):
   - Propagates `Hiver Exoskeleton` (`1532525`) and `Hiver Shell` (`1532526`) natural armour onto all active playable Queens (Western `33`, Southern `37`, Deadhive `41`, and enabled external Queens).
