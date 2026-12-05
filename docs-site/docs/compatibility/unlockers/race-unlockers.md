---
title: Race Unlockers & Incompatible Mods
description: Compatibility notes for Playable Races Unlocked, Unlocked Subraces, and hard-incompatible RE_Kenshi DLL birthing mods.
---

This page covers overlapping race-unlocker mods that Playable Hivers automatically deduplicates, as well as RE_Kenshi native DLL birthing mods that are **hard-incompatible** on Meitou Client.

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Status |
| --- | --- | --- | --- | --- |
| **Overlapping Race Unlocker** | **Playable Races Unlocked** | [Workshop `1701635693`](https://steamcommunity.com/sharedfiles/filedetails/?id=1701635693) | `pru.mod` | Supported (auto-deduplicated) |
| **Overlapping Race Unlocker** | **Unlocked Subraces** | [Workshop `1704271042`](https://steamcommunity.com/sharedfiles/filedetails/?id=1704271042) | `UnlockedSubraces.mod` | Supported (auto-deduplicated + opt-in robotic Queen) |
| **Replaced Native DLL Mod** | **Queen Start with Birthing** | [Workshop `3777203526`](https://steamcommunity.com/sharedfiles/filedetails/?id=3777203526) | `QueenBirth.mod` (+ `QueenBirth.dll`) | **Hard-Incompatible — Disable** |
| **Replaced Native DLL Mod** | **Dark Hive Queen Birthing** | [Workshop `3786129514`](https://steamcommunity.com/sharedfiles/filedetails/?id=3786129514) | `DarkHiveBirthing.mod` (+ `DarkHiveBirthing.dll`) | **Hard-Incompatible — Disable** |

All original mod work belongs to its respective Steam Workshop creators — see the linked Workshop pages for full credits.

---

## Playable Races Unlocked (`pru.mod`) {#playable-races-unlocked}

- **What is preserved:** All non-Hiver race unlocks from `pru.mod` (such as Cannibals, Fishmen, Skeleton variants, and Skeleton MkII) remain 100% untouched.
- **What Playable Hivers deduplicates:** Automatically hides `pru.mod`'s duplicate `Deadhive` group (`11-pru.mod`) and competing vanilla Hive Queen (`57335`) character-creation entry while mirroring Playable Hivers' Deadhive Queen/Praetorian into `11-pru.mod` for dialogue parity — with zero extra settings clutter and in any load order.
- **Existing saves:** Any player-faction character saved on vanilla robotic `Hive Queen` (`57335`) or retired Playable Hivers clone IDs is converted safely onto its matching Playable Hivers race on load without losing stats, injuries, prosthetics, or gear. Non-player NPCs are untouched.

---

## Unlocked Subraces (`UnlockedSubraces.mod`) {#unlocked-subraces}

- **What is preserved:** All non-Hiver subrace unlocks remain untouched.
- **Auto-ignored duplicates (no clutter):** Deadhive acid immunity, Raw/Foul Raw Meat, Human Teeth (governed natively per Hive by `<Hive> → Consume raw foods (meat, teeth, fish)`), duplicate `Dead Hive` group (`1535111-UnlockRaces.mod`), and competing vanilla Hiver/Queen creation entries are deduplicated cleanly.
- **Opt-in robotic Queen (**Compatibility — Unlocked Subraces → Use Unlocked Subraces robotic Queen**, default **Off**, **Restart**):**
  - Left **Off** by default so Playable Hivers' native organic birthing Queens keep their hunger bar and birthing loop.
  - Turning it **On** applies `UnlockedSubraces.mod`'s robotic zero-hunger Queen physiology (`is robot = true`, `hunger rate = 0`, speed `50–100`) strictly to Playable Hivers' vanilla-derived Queens (`Hive Queen`, `Southern Hive Queen`, `Deadhive Queen`).
  - :::warning Birthing interaction
    Robotic Queens cannot eat food to replenish hunger. If you enable **Use Unlocked Subraces robotic Queen**, set your Queen's per-Hive birth hunger costs to `0` (or turn **Allow Queen births** Off) if you still want them to birth without permanently depleting hunger.
    :::

See [Settings Reference — Compatibility Settings](../../settings/reference.md#compatibility-settings).

---

## Incompatible RE_Kenshi DLL mods {#incompatible-re_kenshi-dll-mods}

Meitou Client intentionally does **not** load Windows native RE_Kenshi `.dll` plugins. Playable Hivers is a clean-room Meitou-native replacement for both of the following mods and detects them explicitly at startup (`IncompatibleModDetector`):

- **`QueenBirth.mod` (`3777203526`, `Queen Start with Birthing`):** Logs an actionable error (`INCOMPATIBLE MOD DETECTED`) and shows a one-time startup warning telling you to disable `QueenBirth.mod` in `mods.cfg`.
- **`DarkHiveBirthing.mod` (`3786129514`, `Dark Hive Queen Birthing`):** Logs an actionable error, shows a one-time startup warning, and repairs its conflicting `"Dark Hive DQuen"` race rename on `Dark Hive Queen` (`5010537-Dark Hive.mod`). **Disable `DarkHiveBirthing.mod`** and keep **`Dark Hive.mod`** enabled — Playable Hivers provides native Dark Hive Queen birthing out of the box (see [Dark Hive](../lineages/dark-hive.md)).
