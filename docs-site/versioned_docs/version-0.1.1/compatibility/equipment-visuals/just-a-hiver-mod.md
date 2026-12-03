---
title: Just a Hiver Mod
description: Playable Hivers compatibility guide for Just a Hiver Mod — 57 race-restricted Hiver armors, shirt slot unlocks, standardized Hiver Shell helmets, and Queen natural armour.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Equipment & Slot Mod** | **Just a Hiver Mod** | [Workshop `1394434292`](https://steamcommunity.com/sharedfiles/filedetails/?id=1394434292) | `Just a Hiver Mod.mod` | Optional (load in any order; also required by Ultimate Hive Mod) |

All 57 Hiver armors, `Hiver Shell`, `Hiver Exoskeleton`, and slot unlock designs belong to the original Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=1394434292) for full credits.

---

## Preserved from Just a Hiver Mod vs. Playable Hivers integration

### Preserved & propagated automatically

- **57 race-restricted Hiver armors:** Playable Hivers propagates all 57 race-restricted Hiver armor items across every built-in and cloned external playable Hive automatically via `EquipmentCompat`, with zero manual patch needed.

### Configurable integration controls (**Restart** required)

All three toggles live under **Settings → Mods → Playable Hivers → Compatibility — Just a Hiver Mod** ([Settings Reference](../../settings/reference.md#compatibility-settings)):

1. **Apply Just a Hiver Mod equipment slot unlocks** (default **On**, visible when `Just a Hiver Mod.mod` is loaded):
   - Propagates `Just a Hiver Mod`'s shirt-slot unlocks (`no shirts = false` on Deadhive and Queens) onto Playable Hivers' vanilla-derived Hivers (`33`, `37`–`41`).
   - Turning Off keeps vanilla `no shirts` restrictions intact.
2. **Allow Hiver Shell helmets on Soldiers & Praetorians** (default **On**, visible when `Just a Hiver Mod.mod` or `Ultimate Hive Mod.mod` is loaded):
   - Base Playable Hivers standardizes every playable Hive Soldier and Praetorian (`18961`, `35`, `39`, `68`–`70`, and all external Soldiers & Praetorians) to vanilla `no hats = true`.
   - When `Hiver Shell` (`1532526`) is present and this setting is **On**, Playable Hivers unlocks `no hats = false` and extends **`Hiver Shell`** compatibility across **all** playable Soldiers and Praetorians while keeping normal head-slot (`slot = 3`) helmets strictly excluded!
   - When **Off**, Playable Hivers normalizes all Soldiers and Praetorians (including vanilla `Hive Soldier Drone`) back to `no hats = true`.
3. **Apply Hive Queen natural armour** (default **On**, visible when `Just a Hiver Mod.mod` or `Ultimate Hive Mod.mod` is loaded):
   - Propagates `Hiver Exoskeleton` (`1532525`) and `Hiver Shell` (`1532526`) natural armour onto Playable Hivers' vanilla-derived Queens (`33`, `37`, `41`).
