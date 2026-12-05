---
title: Veil Hive
description: Playable Hivers lineage guide for Veil Hive and its optional companion Praetorian patch.
---

## Mod links & attribution {#companion-patch}

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Lineage Mod** | **Veil Hive** | [Workshop `3187090661`](https://steamcommunity.com/sharedfiles/filedetails/?id=3187090661) | `Veil_Hive.mod` | Required for Veil Hive (load in any order) |
| **Companion Praetorian Patch** | **Veil Hive Praetorian** | [Workshop `3749818588`](https://steamcommunity.com/sharedfiles/filedetails/?id=3749818588) | `Veil_Hive_Praetorian.mod` | Optional — adds playable & birthable Veil Hive Praetorian |

All Veil Hive visuals, castes, stats, starts, and Praetorian assets belong to their original Steam Workshop creators — see the linked Workshop pages above for full credits.

---

## Castes & companion unlocks

| Caste | Source Mod | Notes |
| --- | --- | --- |
| **Veil Worker, Soldier, Prince, Queen** | `Veil_Hive.mod` | All four castes (including a built-in organic Queen) activate directly in-place. |
| **Veil Hive Praetorian** | `Veil_Hive_Praetorian.mod` | Activated directly as a playable & birthable giant Praetorian when the companion patch is loaded. |

## Signature traits & gameplay feel

### Preserved from Veil Hive

- **Distinctive aesthetics & stats:** Preserves Veil Hive's purple blood, visuals, custom Veil Hive start (`16-Veil_Hive.mod`), and the companion giant Veil Hive Praetorian's heavy stats (`450 / 400 / 250` HP, `heal rate = 1.5`, `no shirts = false`).

### Added & integrated by Playable Hivers

- **Organic Queen birthing:** Veil Hive Queens gain full hold-right-click **Give birth** support for Veil Workers, Soldiers, Princes, Queens, and (when `Veil_Hive_Praetorian.mod` is loaded) giant Veil Praetorians.
- **Cross-mod gear, dialogue & Hiver baseline:** Automatic vanilla, `Hives Expanded`, `Just a Hiver Mod`, and `UWE` armor compatibility, `/RACENAME/` dialogue recognition, Exile start selection, live Acid immunity, and raw foods diet.
- **Standardized Veil Hive settings:** Collapsible **Veil Hive** SubGroup with **`Enable Veil Hive compatibility`** (`On`, Restart) and standard external Hive defaults ([Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Notes

- Because `Veil_Hive.mod` does not define a separate wild NPC Hive faction, **Hive Factions → NPC Hives recognize matching player Hivers** falls back to matching NPC Veil Hive race IDs directly so unprovoked Veil Hive NPCs still recognize your Veil Hive characters.
- **Companion-patch requirement:** `Veil_Hive_Praetorian.mod` requires `Veil_Hive.mod` to be loaded; if loaded alone without base Veil Hive castes, Playable Hivers skips registering it cleanly.
- **Safe mid-save removal:** See [Save Safety](../save-safety.md).
