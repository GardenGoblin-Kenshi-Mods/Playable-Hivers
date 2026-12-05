---
title: Radiant Primordial Hive
description: Playable Hivers lineage guide for Radiant Primordial Hive and its optional companion Praetorian patch.
---

## Mod links & attribution {#companion-patch}

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Lineage Mod** | **Radiant Primordial Hive** | [Workshop `2545328388`](https://steamcommunity.com/sharedfiles/filedetails/?id=2545328388) | `Radiant Ancient Hive.mod` | Required for Primordial Hive |
| **Companion Praetorian Patch** | **Radiant Primordial Hive - Praetorian Patch** | [Workshop `2702675879`](https://steamcommunity.com/sharedfiles/filedetails/?id=2702675879) | `Radiant Primordial Hive - Praetorian Patch.mod` | Optional — adds playable & birthable Primordial Hive Praetorian |

All Radiant Primordial Hive races, textures, amphibious traits, starts, and companion Praetorian content belong to their original Steam Workshop creators — see the linked Workshop pages above for full credits.

---

## Castes & companion unlocks

| Caste | Source Mod | Notes |
| --- | --- | --- |
| **Primordial Worker, Soldier, Prince, Queen** | `Radiant Ancient Hive.mod` | All four castes (including a built-in organic Queen) activate directly in-place. |
| **Primordial Hive Praetorian** | `Radiant Primordial Hive - Praetorian Patch.mod` | Activated directly as a playable & birthable giant Praetorian when the companion patch is loaded. |

## Signature traits & gameplay feel

### Preserved from Radiant Primordial Hive

- **Amphibious mobility (`3.0×` swim speed):** Primordial Hivers swim at three times normal speed, making waterways, swamps, and coastal escapes a major tactical advantage.
- **Organic Queen physiology:** Preserves the source Queen's authored `hunger rate = 2.0` (instead of overwriting it with `3.0`).
- **Companion Praetorian combat & diet:** Preserves the companion Praetorian's `extra attack slots = 2` and fish/teeth diet.

### Added & uplifted by Playable Hivers

- **Praetorian swim speed parity (`Primordial Hive → Propagate Primordial swim speed to Praetorian`, default `On`, Restart):** Propagates Radiant Primordial Hive's signature `3.0×` swim speed onto the companion Primordial Hive Praetorian so your heavy bruiser doesn't get left behind in rivers or coastal raids.
- **Western Hive shopkeeper trade hook:** Gates Radiant Primordial Hive's custom Western Hive shopkeeper rejection lines (`5011818`, `5011824`, `5011835`) on **`Primordial Hive → Western Hivers trade with this Hive`** (default **Off**, **Live**).
- **Standardized Soldier/Praetorian helmet rule:** Follows Playable Hivers' standardized `no hats = true` baseline (automatically unlocking `Hiver Shell` across all playable Hivers whenever any loaded mod provides `Hiver Shell`, while keeping other helmets excluded).
- **Full birthing, gear & per-Hive controls:** Built-in organic Queen birthing (including Praetorians when the companion patch is loaded), cross-mod armor compatibility, Exile start selection, and standardized **Primordial Hive** settings (`Enable Primordial Hive compatibility` = `On`, Restart). See [Per-Hive Settings](../../settings/reference.md#per-hive-settings).

## Cross-mod notes

- **With Ultimate Hive Mod:** UHM adds `Gas + Burning` immunities and stat rebalances to Primordial Hive (and keeps UHM's `Primordial Crusade` campaign intact); toggle UHM's stat rebalance Off in [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md) if you prefer standalone Radiant Primordial Hive baselines.
- **Companion-patch requirement:** `Radiant Primordial Hive - Praetorian Patch.mod` requires `Radiant Ancient Hive.mod` to be loaded; if loaded alone without base Primordial castes, Playable Hivers skips registering it cleanly.
- **Safe mid-save removal:** See [Save Safety](../save-safety.md).
