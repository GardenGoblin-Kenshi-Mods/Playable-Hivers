---
title: Compatibility Overview & Supported Mods Matrix
description: Canonical directory of all 27 supported Steam Workshop mods and companion patches, plus overlapping and incompatible mods in Playable Hivers.
---

![Playable Hivers compatible Hive races lineup](../_assets/screenshots/ph_compat_races_lineup_2.webp)

Playable Hivers includes built-in, **load-order-independent** two-pass compatibility (`EditData` + `EditLateData`) for **27 Hiver Steam Workshop mods and companion patches** — spanning external Hive lineages, major overhauls, equipment/visual/caste/animation packs, Hive building mods, and race unlockers.

- Want to understand how direct in-place integration, duplicate suppression, and per-Hive header switches work? Read [How Compatibility Works](./how-compatibility-works.md).
- Removing or toggling off a mod mid-campaign? Read [Save Safety & Mid-Campaign Mod Removal](./save-safety.md).
- Looking for exact setting defaults and visibility rules? See [Settings Reference — Compatibility Settings](../settings/reference.md#compatibility-settings).

:::info Attribution
Playable Hivers never bundles or redistributes third-party mod files or assets. Every mod below is created and owned by its original Steam Workshop author(s); click any Workshop link below to view the original listing, subscribe, and support the creators.
:::

:::tip Request compatibility with another mod
Don't see a Hiver race, equipment, overhaul, or building mod listed below? Check [existing GitHub Issues](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues) first, then open a **[Mod compatibility request](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues/new?template=mod_compatibility.yml)** on the Playable Hivers repository with the mod's Steam Workshop / Nexus link, `.mod` filename(s), and what currently conflicts or is missing.
:::

---

## Supported Mods Matrix (27 Workshop mods & patches)

All 27 mods and companion patches below work in **any load order** relative to `PlayableHivers.mod` *(note: **`Animation - Collection Pack.mod`** must still be placed **above** external race, armor, and overhaul mods per its author's upstream load-order instructions)*:

| Mod | Workshop Link | `.mod` File | Category | Detailed Guide |
| --- | --- | --- | --- | --- |
| **Southern Hive Queen and Fog Queen** *(Recommended)* | [Workshop `1737749536`](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536) | `QueenRetexture.mod` | Visuals / Queen Traits | [Queen Retexture](./equipment-visuals/queen-retexture.md) |
| **Hives Expanded** | [Workshop `1688546539`](https://steamcommunity.com/sharedfiles/filedetails/?id=1688546539) | `Hiver_Expansion.mod` | Castes / Armor / Content | [Hives Expanded & Praetorian Fix](./equipment-visuals/hives-expanded.md) |
| **Praetorian fix for Hives expanded ENG** | [Workshop `3645062602`](https://steamcommunity.com/sharedfiles/filedetails/?id=3645062602) | `Praetorian fix.mod` | Visual / Slot Patch | [Hives Expanded & Praetorian Fix](./equipment-visuals/hives-expanded.md#praetorian-fix) |
| **Hive Prosthetics** | [Workshop `1820566492`](https://steamcommunity.com/sharedfiles/filedetails/?id=1820566492) | `Hive Prosthetics.mod` | Equipment / Prosthetics | [Hive Prosthetics](./equipment-visuals/hive-prosthetics.md) |
| **Just a Hiver Mod** | [Workshop `1394434292`](https://steamcommunity.com/sharedfiles/filedetails/?id=1394434292) | `Just a Hiver Mod.mod` | Equipment / Slots | [Just a Hiver Mod](./equipment-visuals/just-a-hiver-mod.md) |
| **[standalone] Hiver boots** | [Workshop `3776863139`](https://steamcommunity.com/sharedfiles/filedetails/?id=3776863139) | `[standalone] Hiver boots.mod` | Equipment / Footwear | [How Compatibility Works](./how-compatibility-works.md) |
| **Playable Races Unlocked** | [Workshop `1701635693`](https://steamcommunity.com/sharedfiles/filedetails/?id=1701635693) | `pru.mod` | Race Unlocker | [Race Unlockers & Overlaps](./unlockers/race-unlockers.md#playable-races-unlocked) |
| **Unlocked Subraces** | [Workshop `1704271042`](https://steamcommunity.com/sharedfiles/filedetails/?id=1704271042) | `UnlockedSubraces.mod` | Race Unlocker | [Race Unlockers & Overlaps](./unlockers/race-unlockers.md#unlocked-subraces) |
| **MEGA All-In-One Compatibility Pack** | [Workshop `3066628535`](https://steamcommunity.com/sharedfiles/filedetails/?id=3066628535) | `Animation - Collection Pack.mod` | Animations / Mega-Compat Pack | [MEGA All-In-One Compatibility Pack](./equipment-visuals/animation-collection-pack.md) |
| **Juryrigged - All Races Playable** | [Workshop `3544471746`](https://steamcommunity.com/sharedfiles/filedetails/?id=3544471746) | `Juryrigged - All Races Playable.mod` | Race Unlocker | [Race Unlockers & Overlaps](./unlockers/race-unlockers.md#juryrigged-all-races-playable) |
| **Pearl Hive** | [Workshop `2116555527`](https://steamcommunity.com/sharedfiles/filedetails/?id=2116555527) | `Pearl Hive.mod` | Hive Lineage | [Pearl Hive](./lineages/pearl-hive.md) |
| **Pearl Queen Patch** | [Workshop `2928930643`](https://steamcommunity.com/sharedfiles/filedetails/?id=2928930643) | `Pearl queen patch.mod` | Companion Queen Patch | [Pearl Hive](./lineages/pearl-hive.md#companion-patches) |
| **Pearl Hive Praetorian** | [Workshop `2883970482`](https://steamcommunity.com/sharedfiles/filedetails/?id=2883970482) | `Pearl Hive Praetorian.mod` | Companion Praetorian Patch | [Pearl Hive](./lineages/pearl-hive.md#companion-patches) |
| **Radiant Primordial Hive** | [Workshop `2545328388`](https://steamcommunity.com/sharedfiles/filedetails/?id=2545328388) | `Radiant Ancient Hive.mod` | Hive Lineage | [Radiant Primordial Hive](./lineages/primordial-hive.md) |
| **Radiant Primordial Hive - Praetorian Patch** | [Workshop `2702675879`](https://steamcommunity.com/sharedfiles/filedetails/?id=2702675879) | `Radiant Primordial Hive - Praetorian Patch.mod` | Companion Praetorian Patch | [Radiant Primordial Hive](./lineages/primordial-hive.md#companion-patch) |
| **Northern Hive Race** | [Workshop `3061446030`](https://steamcommunity.com/sharedfiles/filedetails/?id=3061446030) | `Northern Hive Race.mod` | Hive Lineage | [Northern Hive](./lineages/northern-hive.md) |
| **Northern Hive Race Praetorian** | [Workshop `3454920805`](https://steamcommunity.com/sharedfiles/filedetails/?id=3454920805) | `Northern Hive Race Praetorian.mod` | Companion Praetorian Patch | [Northern Hive](./lineages/northern-hive.md#companion-patch) |
| **Dark Hive** | [Workshop `1909887188`](https://steamcommunity.com/sharedfiles/filedetails/?id=1909887188) | `Dark Hive.mod` | Hive Lineage | [Dark Hive](./lineages/dark-hive.md) |
| **Veil Hive** | [Workshop `3187090661`](https://steamcommunity.com/sharedfiles/filedetails/?id=3187090661) | `Veil_Hive.mod` | Hive Lineage | [Veil Hive](./lineages/veil-hive.md) |
| **Veil Hive Praetorian** | [Workshop `3749818588`](https://steamcommunity.com/sharedfiles/filedetails/?id=3749818588) | `Veil_Hive_Praetorian.mod` | Companion Praetorian Patch | [Veil Hive](./lineages/veil-hive.md#companion-patch) |
| **Hive Life** *(4 distinct lineages)* | [Workshop `2041421799`](https://steamcommunity.com/sharedfiles/filedetails/?id=2041421799) | `hivelife.mod` | Hive Lineage Pack | [Ashland](./lineages/ashland-hive.md) · [Feral](./lineages/feral-hive.md) · [Sandstorm](./lineages/sandstorm-hive.md) · [Swampland](./lineages/swampland-hive.md) |
| **Ashen Hive** *(distinct from Ashland Hive)* | [Workshop `3260477992`](https://steamcommunity.com/sharedfiles/filedetails/?id=3260477992) | `Ashen_HIve.mod` | Hive Lineage | [Ashen Hive](./lineages/ashen-hive.md) |
| **Visceral Hive** | [Workshop `3338584075`](https://steamcommunity.com/sharedfiles/filedetails/?id=3338584075) | `Ashen_Hive.mod` *(or `Visceral_hive.mod`)* | Hive Lineage | [Visceral Hive](./lineages/visceral-hive.md) |
| **Universal Wasteland Expansion (UWE)** | [Workshop `2142406806`](https://steamcommunity.com/sharedfiles/filedetails/?id=2142406806) | `Universal Wasteland Expansion.mod` | Major Overhaul | [UWE Overhaul](./overhauls/universal-wasteland-expansion.md) · [Midland Hive](./lineages/midland-hive.md) · [Northern Hive](./lineages/northern-hive.md) |
| **Ultimate Hive Mod (UHM)** | [Workshop `3178825357`](https://steamcommunity.com/sharedfiles/filedetails/?id=3178825357) | `Ultimate Hive Mod.mod` | Major Overhaul / Compilation | [UHM Overhaul](./overhauls/ultimate-hive-mod.md) · [Eastern Hive](./lineages/eastern-hive.md) · [Northern Hive](./lineages/northern-hive.md) |
| **Hive Buildings** *(by CamelSpyd3r)* | [Workshop `1828950009`](https://steamcommunity.com/sharedfiles/filedetails/?id=1828950009) | `HiveBuildings.mod` | Buildings & Research | [Hive Building Mods](./buildings/hive-building-mods.md#hive-buildings-hivebuildingsmod) |
| **Hoser's Hive Buildings** | [Workshop `2390756295`](https://steamcommunity.com/sharedfiles/filedetails/?id=2390756295) | `Hoser_Hive_Buildings.mod` | Buildings & Research | [Hive Building Mods](./buildings/hive-building-mods.md#hosers-hive-buildings-hoser_hive_buildingsmod) |

---

## Incompatible & Redundant Mods

| Mod | Workshop Link | `.mod` File | Status | Recommended Action |
| --- | --- | --- | --- | --- |
| **Queen Start with Birthing** | [Workshop `3777203526`](https://steamcommunity.com/sharedfiles/filedetails/?id=3777203526) | `QueenBirth.mod` (+ `QueenBirth.dll`) | **Hard-Incompatible (RE_Kenshi DLL)** | **Disable.** Playable Hivers replaces it natively and logs an error + startup warning if active. See [Race Unlockers & Overlaps](./unlockers/race-unlockers.md#incompatible-re_kenshi-dll-mods). |
| **[Meitou Client] Queen Birthing Port** *(by dxseba)* | [Workshop `3844431111`](https://steamcommunity.com/sharedfiles/filedetails/?id=3844431111) | `QueenBirthing.mod` (+ `QueenBirthing.dll`, id `dxseba.queenbirthing`) | **Hard-Incompatible (Conflicting Meitou Code Mod)** | **Disable** (along with `QueenBirth.mod`). Declared in `meitou.json` `incompatible` (flagged in the Meitou Launcher and refused by `ModHost` in either load order so both DLLs never collide) and logged with an explicit error + startup warning. See [Race Unlockers & Overlaps](./unlockers/race-unlockers.md#incompatible-re_kenshi-dll-mods). |
| **Dark Hive Queen Birthing** | [Workshop `3786129514`](https://steamcommunity.com/sharedfiles/filedetails/?id=3786129514) | `DarkHiveBirthing.mod` (+ `DarkHiveBirthing.dll`) | **Hard-Incompatible (RE_Kenshi DLL)** | **Disable.** Keep `Dark Hive.mod` enabled — Playable Hivers gives Dark Hive Queens full birthing natively. See [Dark Hive](./lineages/dark-hive.md). |
| **Playable Hive Praetorian Race for Hives Expanded** | [Workshop `1850402269`](https://steamcommunity.com/sharedfiles/filedetails/?id=1850402269) | `Playable Hive Praetorian Race for Hives Expanded.mod` | **Redundant (Auto-Deduplicated)** | **Safe to disable** (harmless if left in a collection). See [Hives Expanded](./equipment-visuals/hives-expanded.md#redundant-collection-patches). |
| **Dark Hive - Hives Expanded Compatibility Patch** | [Workshop `1910886039`](https://steamcommunity.com/sharedfiles/filedetails/?id=1910886039) | `Dark Hive_Hiver Expansion compatibility patch.mod` | **Redundant (Benign)** | **Safe to disable** (harmless if bundled in a collection). See [Hives Expanded](./equipment-visuals/hives-expanded.md#redundant-collection-patches). |

---

## Browse by integration type

- **Hive Lineages (13 guides):** Distinct playable Hives (and their companion Queen/Praetorian patches) under **Compatibility → Hive Lineages** in the sidebar.
- **Major Overhauls:** [Universal Wasteland Expansion](./overhauls/universal-wasteland-expansion.md) and [Ultimate Hive Mod](./overhauls/ultimate-hive-mod.md).
- **Equipment, Visuals & Castes:** [Hives Expanded & Praetorian Fix](./equipment-visuals/hives-expanded.md), [Queen Retexture](./equipment-visuals/queen-retexture.md), [Just a Hiver Mod](./equipment-visuals/just-a-hiver-mod.md), [Hive Prosthetics](./equipment-visuals/hive-prosthetics.md), and [MEGA All-In-One Compatibility Pack](./equipment-visuals/animation-collection-pack.md).
- **Buildings & Research:** [Hive Building Mods](./buildings/hive-building-mods.md).
- **Race Unlockers & Overlaps:** [Race Unlockers & Incompatible Mods](./unlockers/race-unlockers.md).
- **Technical reference:** The repository also maintains the concise technical reference in [`docs/wiki/mod-compatibility.md`](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/blob/main/docs/wiki/mod-compatibility.md).
