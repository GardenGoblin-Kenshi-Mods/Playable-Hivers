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
- **Organic Queen physiology:** Primordial Queen is organic-authored in `Radiant Ancient Hive.mod` (`is robot = false`), so she stays organic in both states of **Races → Organic Queens** and preserves her authored `hunger rate = 2.0` (instead of overwriting it with `3.0`).
- **Companion Praetorian combat & diet:** Preserves the companion Praetorian's `extra attack slots = 2` and fish/teeth diet.

### Added & uplifted by Playable Hivers

- **Praetorian swim speed parity (`Primordial Hive → Propagate Primordial swim speed to Praetorian`, default `On`, Restart):** Propagates Radiant Primordial Hive's signature `3.0×` swim speed onto the companion Primordial Hive Praetorian so your heavy bruiser doesn't get left behind in rivers or coastal raids.
- **Western Hive shopkeeper trade hook:** Gates Radiant Primordial Hive's custom Western Hive shopkeeper rejection lines (`5011818`, `5011824`, `5011835`) on **`Primordial Hive → Western Hivers trade with this Hive`** (default **Off**, **Live**).
- **Forward-compatible headgear rules (`HiverHeadgearRegistry`):** Preserves each race's merged FCS `no hats` flag when no targeted Hiver headgear is loaded — keeping Primordial Soldier's authored `no hats = true` while respecting Primordial Praetorian's and Primordial Queen's authored `no hats = false` as well as pure-FCS hat mods. When `Hiver Shell` or targeted Hiver headgear is loaded, Soldiers, Praetorians, and Queens unlock for matching headgear while non-matching helmets and UWE/HE/UHM/Pearl Worker-intended multi-caste Hive Helmets stay excluded.
- **Full birthing, gear, starts, live diet/Acid & UWE harmonization:** Built-in organic Queen birthing (including Praetorians when the companion patch is loaded), cross-mod armor compatibility, default-On external harmonization when UWE is loaded (`Extend UWE universal mechanics to external Hive mods`), Exile start selection, automatic hiding of Primordial's Queen-led start (`5011720`) when **Races → Playable Queens** is Off, safe faction matching (non-Hive factions never falsely match via race-ID fallback), live player-only `ModifierTable` controls for **`Primordial Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, and standardized **Primordial Hive** settings (`Enable Primordial Hive compatibility` = `On`, Restart). See [Per-Hive Settings](../../settings/reference.md#per-hive-settings).

## Cross-mod notes

- **With Ultimate Hive Mod:** UHM adds `Gas + Burning` immunities and stat rebalances to Primordial Hive (and keeps UHM's `Primordial Crusade` campaign intact); toggle **Apply UHM Hive & Queen stat rebalance** Off if you prefer standalone Radiant Primordial Hive stat baselines, or toggle **Apply UHM per-Hive weather immunities** Off to opt out of UHM's `Gas + Burning` immunities — see [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md).
- **Companion-patch requirement:** `Radiant Primordial Hive - Praetorian Patch.mod` requires `Radiant Ancient Hive.mod` to be loaded; if loaded alone without base Primordial castes, Playable Hivers skips registering it cleanly.
- **Safe mid-save removal:** See [Save Safety](../save-safety.md).
