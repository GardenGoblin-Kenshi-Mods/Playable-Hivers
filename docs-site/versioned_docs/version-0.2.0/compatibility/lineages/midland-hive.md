---
title: Midland Hive
description: Playable Hivers lineage guide for Midland Hive from Universal Wasteland Expansion (UWE).
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Parent Overhaul** | **Universal Wasteland Expansion** | [Workshop `2142406806`](https://steamcommunity.com/sharedfiles/filedetails/?id=2142406806) | `Universal Wasteland Expansion.mod` | Required for Midland Hive (load in any order) |

All Midland Hive races, factions, starts, and overhaul content belong to the original Universal Wasteland Expansion creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=2142406806) for full credits. For cross-cutting UWE mechanics and settings, see the **[Universal Wasteland Expansion Overhaul Guide](../overhauls/universal-wasteland-expansion.md)**.

---

## Castes (all 5 built-in to UWE)

Playable Hivers activates all five Midland Hive castes directly in-place from `Universal Wasteland Expansion.mod` (`1533845`/`1533844`/`1533843`/`1533847-Midland Hivers.mod` & `5032400-Universal Wasteland Expansion.mod`), synthesizing only newborn birth templates (`225`–`229-PlayableHivers.mod`):

- **Midland Hive Worker, Soldier, Prince**
- **Midland Hive Queen** (built-in)
- **Midland Hive Praetorian** (built-in)

:::note UWE Mechanical Hive is NOT converted
UWE also contains the robotic **Mechanical Hive** (`5007297-Mechanical_Hive.mod`). Playable Hivers intentionally leaves Mechanical Hive untouched as Skeletons rather than converting them into a Playable Hivers Hive lineage.
:::

## Signature traits & gameplay feel

### Preserved from UWE

- **Midland Hive identity, faction & start:** Preserves Midland Hive's stats, visuals, NPC faction (`1533842-Midland Hivers.mod`), custom start (`2758498-Hiver Expansion.mod`), and UWE's Hiver mechanics (governed by your **Compatibility — Universal Wasteland Expansion** toggles).

### Added & integrated by Playable Hivers

- **Queen birthing & playable Praetorian:** Synthesizes Midland newborn birth templates (`225`–`229-PlayableHivers.mod`) and makes **Midland Hive Praetorian** both playable in character creation and birthable by Midland Queens. By default (**Races → Organic Queens = Off**), Playable Hivers preserves Midland Hive Queen's UWE-authored robotic physiology (`is robot = true`) while ensuring `hunger rate > 0` and a `60/90` movement speed floor; turning **Races → Organic Queens** **On** converts Midland Queen to organic (`is robot = false`).
- **Cross-mod gear, headgear rules, live diet/Acid & faction hooks:** Automatic armor propagation, forward-compatible `HiverHeadgearRegistry` rules (keeping UWE Worker-intended multi-caste Hive Helmets excluded from Soldiers & Praetorians, unlocking Soldiers/Praetorians/Queens for `Hiver Shell`, and preserving pure-FCS hat mods when no targeted headgear is loaded), `/RACENAME/` recognition, Exile start selection, live player-only `ModifierTable` controls for **`Midland Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**, UWE Hive trader gating via **`Midland Hive → Western Hivers trade with this Hive`**, and optional same-Hive NPC recognition/recruitment with the Midland Hive faction (explicitly excluding hostile `Savage Hive` `2759716` from both recognition and recruitment).
- **Standardized Midland Hive settings:** Collapsible **Midland Hive** SubGroup with **`Enable Midland Hive compatibility`** (`On`, Restart) and standard external Hive defaults (`100 / 180 / 230 / 230 / 230` birth costs, `600 s` newborn KO; [Per-Hive Settings](../../settings/reference.md#per-hive-settings)).

## Related guides

- [Universal Wasteland Expansion Overhaul Guide](../overhauls/universal-wasteland-expansion.md)
- [Northern Hive Lineage Guide](./northern-hive.md)
- [Save Safety & Mid-Campaign Mod Removal](../save-safety.md)
