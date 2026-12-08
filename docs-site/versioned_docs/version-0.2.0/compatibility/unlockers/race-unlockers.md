---
title: Race Unlockers & Incompatible Mods
description: Compatibility notes for Playable Races Unlocked, Unlocked Subraces, Juryrigged - All Races Playable, and hard-incompatible Queen birthing mods (RE_Kenshi DLLs and conflicting Meitou ports).
---

This page covers overlapping race-unlocker mods that Playable Hivers automatically deduplicates, as well as conflicting Queen birthing mods (RE_Kenshi native DLL mods and standalone Meitou Queen birthing ports) that are **hard-incompatible** with Playable Hivers.

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Status |
| --- | --- | --- | --- | --- |
| **Overlapping Race Unlocker** | **Playable Races Unlocked** | [Workshop `1701635693`](https://steamcommunity.com/sharedfiles/filedetails/?id=1701635693) | `pru.mod` | Supported (auto-deduplicated) |
| **Overlapping Race Unlocker** | **Unlocked Subraces** | [Workshop `1704271042`](https://steamcommunity.com/sharedfiles/filedetails/?id=1704271042) | `UnlockedSubraces.mod` | Supported (auto-deduplicated + opt-in zero-hunger robotic Queen) |
| **Overlapping Race Unlocker** | **Juryrigged - All Races Playable** *(by Wirlocke)* | [Workshop `3544471746`](https://steamcommunity.com/sharedfiles/filedetails/?id=3544471746) | `Juryrigged - All Races Playable.mod` | Supported (auto-deduplicated + phantom-stub safe) |
| **Replaced Native DLL Mod** | **Queen Start with Birthing** | [Workshop `3777203526`](https://steamcommunity.com/sharedfiles/filedetails/?id=3777203526) | `QueenBirth.mod` (+ `QueenBirth.dll`) | **Hard-Incompatible — Disable** |
| **Conflicting Meitou Code Mod** | **[Meitou Client] Queen Birthing Port** *(by dxseba)* | [Workshop `3844431111`](https://steamcommunity.com/sharedfiles/filedetails/?id=3844431111) | `QueenBirthing.mod` (+ `QueenBirthing.dll`, id `dxseba.queenbirthing`) | **Hard-Incompatible — Disable** |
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
- **Auto-ignored duplicates (no clutter):** Deadhive acid immunity, Raw/Foul Raw Meat, Human Teeth (governed natively per Hive by `<Hive> → Consume all raw foods (meat, teeth, fish)`, **On** by default, live midgame), duplicate `Dead Hive` group (`1535111-UnlockRaces.mod`), and competing vanilla Hiver/Queen creation entries are deduplicated cleanly.
- **Opt-in zero-hunger robotic Queen** (**Compatibility — Unlocked Subraces → Use Unlocked Subraces robotic Queen**, default **Off**, **Restart**; hidden and ignored whenever **Races → Organic Queens** is On):
  - Left **Off** by default so Playable Hivers' native **hunger-enabled** robotic birthing Queens (`is robot = true`, `hunger rate = 3.0`, speed `60–90`) keep their hunger bar and birthing loop.
  - Turning it **On** applies `UnlockedSubraces.mod`'s robotic zero-hunger Queen physiology (`is robot = true`, `hunger rate = 0`, speed `50–100`) strictly to Playable Hivers' vanilla-derived Queens (`Hive Queen`, `Southern Hive Queen`, `Deadhive Queen`).
  - :::warning Birthing interaction
    Zero-hunger Queens (`hunger rate = 0`) cannot replenish non-zero birth hunger costs normally. If you enable **Use Unlocked Subraces robotic Queen**, set your Queen's per-Hive birth hunger costs to `0` (or turn **Allow Queen births** Off) if you still want them to birth without permanently depleting hunger.
    :::

See [Settings Reference — Compatibility Settings](../../settings/reference.md#compatibility-settings).

---

## Juryrigged - All Races Playable (`Juryrigged - All Races Playable.mod`) {#juryrigged-all-races-playable}

**Juryrigged - All Races Playable** (by Wirlocke) depends on [MEGA All-In-One Compatibility Pack](../equipment-visuals/animation-collection-pack.md) (`Animation - Collection Pack.mod`) and sets `playable = true` across 1,116 vanilla and modded races.

- **What is preserved:** All non-Hiver race unlocks (Cannibals, Fishmen, Skeleton variants, Flayed Men, and modded non-Hiver races) remain 100% untouched.
- **What Playable Hivers deduplicates:** Competing vanilla `Hive Queen` (`57335-Newwworld.mod`) and `QueenRetexture.mod` Queen entries (`1535099`, `1535101`), as well as correlated external Hive alternates (e.g. duplicate Northern Hive or `Pearl Hive Soldier Executor` when `Pearl Hive Praetorian.mod` is loaded), stay suppressed cleanly in character creation with zero extra settings clutter and in any load order relative to `PlayableHivers.mod`.
- **Live filters stay authoritative:** Turning **Races → Playable Queens** or **Races → Playable Praetorians** **Off** continues to hide playable Queens and Praetorians cleanly in character creation even while `Juryrigged - All Races Playable.mod` is enabled.
- **Phantom-stub safety:** Because `Juryrigged - All Races Playable.mod` touches races from hundreds of optional Workshop mods, Playable Hivers ignores phantom stub records for uninstalled external Hives (whether loaded with or without `Animation - Collection Pack.mod`), so absent mods never create ghost settings sections or broken races.
- **Existing saves:** Any player-faction character saved on vanilla `Hive Queen` (`57335`) or competing `QueenRetexture` Queen IDs converts safely onto its canonical Playable Hivers Queen (`33`, `37`, or `41`) on load while preserving stats, injuries, prosthetics, and gear.

---

## Incompatible Queen birthing mods {#incompatible-re_kenshi-dll-mods}

Playable Hivers is a complete Meitou-native replacement for the following Queen birthing mods and detects all three explicitly at startup (`IncompatibleModDetector`):

- **`QueenBirth.mod` (`3777203526`, `Queen Start with Birthing` — RE_Kenshi DLL):** Meitou Client intentionally does not load Windows native RE_Kenshi `.dll` plugins. Logs an actionable error (`INCOMPATIBLE MOD DETECTED`) and shows a one-time startup warning telling you to disable `QueenBirth.mod` in `mods.cfg`.
- **`QueenBirthing.mod` (`3844431111`, `[Meitou Client] Queen Birthing Port` by `dxseba`, manifest id `dxseba.queenbirthing` — conflicting Meitou code mod):** Standalone Meitou port of `Queen Start with Birthing` that competes directly with Playable Hivers' Queen birthing UI, birth commands, and `Exiled Queen` start (injecting a duplicate inventory `GIVE BIRTH` / `ARRANGE` button, and listing `QueenBirth.mod` as a required item). Playable Hivers declares `"incompatible": ["dxseba.queenbirthing"]` in `meitou.json`, so the Meitou Launcher flags the conflict and Meitou's mod loader refuses whichever code mod loads second (with an explicit error + notice) so both DLLs never run together; when Playable Hivers loads first, `IncompatibleModDetector` also logs `INCOMPATIBLE MOD DETECTED` and displays a one-time localized startup warning telling you to disable `QueenBirthing.mod` (and `QueenBirth.mod`) in `mods.cfg`.
- **`DarkHiveBirthing.mod` (`3786129514`, `Dark Hive Queen Birthing` — RE_Kenshi DLL):** Logs an actionable error, shows a one-time startup warning, and repairs its conflicting `"Dark Hive DQuen"` race rename on `Dark Hive Queen` (`5007287-Dark Hive.mod`). **Disable `DarkHiveBirthing.mod`** and keep **`Dark Hive.mod`** enabled — Playable Hivers provides native Dark Hive Queen birthing out of the box (see [Dark Hive](../lineages/dark-hive.md)).
