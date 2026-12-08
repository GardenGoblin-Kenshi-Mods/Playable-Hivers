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
| **Veil Worker, Soldier, Prince, Queen** | `Veil_Hive.mod` | All four castes (including a built-in Queen) activate directly in-place. |
| **Veil Hive Praetorian** | `Veil_Hive_Praetorian.mod` | Activated directly as a playable & birthable giant Praetorian when the companion patch is loaded. |

## Signature traits & gameplay feel

### Preserved from Veil Hive

- **Distinctive aesthetics & stats:** Preserves Veil Hive's purple blood, visuals, custom Veil Hive start (`16-Veil_Hive.mod`), and the companion giant Veil Hive Praetorian's heavy stats (`450 / 400 / 250` HP, `heal rate = 1.5`, `no shirts = false`).

### Added & integrated by Playable Hivers

- **Queen birthing:** Veil Hive Queens gain full hold-right-click **Give birth** support for Veil Workers, Soldiers, Princes, Queens, and (when `Veil_Hive_Praetorian.mod` is loaded) giant Veil Praetorians (synthesizing newborn birth templates `145`–`149-PlayableHivers.mod`). By default (**Races → Organic Queens = Off**), Playable Hivers preserves Veil Queen's mod-authored physiology while ensuring `hunger rate > 0` and a `60/90` movement speed floor; turning **Races → Organic Queens** **On** converts her to organic (`is robot = false`).
- **Cross-mod gear, dialogue, live diet/Acid & UWE harmonization:** Automatic vanilla, `Hives Expanded`, `Just a Hiver Mod`, and `UWE` armor compatibility, default-On external harmonization when UWE is loaded (`Extend UWE universal mechanics to external Hive mods`), `/RACENAME/` dialogue recognition, Exile start selection, and live player-only `ModifierTable` controls for **`Veil Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**.
- **Standardized Veil Hive settings:** Collapsible **Veil Hive** SubGroup with **`Enable Veil Hive compatibility`** (`On`, Restart) and standard external Hive defaults ([Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Notes

- Because `Veil_Hive.mod` does not define a separate wild NPC Hive faction, **Hive Factions → NPC Hives recognize matching player Hivers** falls back to matching NPC Veil Hive race IDs **only on factionless NPCs** (never on explicit non-Hive factions such as United Cities, Bandits, Slavers, or Tech Hunters).
- **Companion-patch requirement:** `Veil_Hive_Praetorian.mod` requires `Veil_Hive.mod` to be loaded; if loaded alone without base Veil Hive castes, Playable Hivers skips registering it cleanly.
- **Safe mid-save removal:** See [Save Safety](../save-safety.md).
