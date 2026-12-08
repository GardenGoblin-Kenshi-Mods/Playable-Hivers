---
title: Deadhive (Fogmen)
description: Playable Deadhive (Fogmen) castes, lore-accurate survival defaults, predatory feeding, hostility, and recruitment.
---

The **Deadhive** (`Deadhive` race group) makes Kenshi's Fogmen playable as a full four-caste Hive — **Deadhive Worker**, **Deadhive Soldier**, **Deadhive Prince**, and a playable **Deadhive Queen** (robotic with `3.0` hunger by default, or organic via **Races → Organic Queens**) — with lore-accurate defaults tuned for an aggressive, predatory swarm playstyle.

## Castes

| Caste | Role & Baseline Notes |
| --- | --- |
| **Deadhive Worker** | Fragile, expendable Fogman worker unlocked directly from vanilla Deadhive Worker (`42027-rebirth.mod`) with Hiver raw-food diet, non-Queen Hiver shirt support, and acid immunity. |
| **Deadhive Soldier** | Fog Heavy equivalent unlocked directly from vanilla Deadhive Soldier (`42031-rebirth.mod`) with standardized `no hats = true` (preserving pure-FCS hat mods and auto-unlocking for `Hiver Shell` or any Soldier-targeting Hiver helmet mod, while excluding human and Worker-intended helmets). |
| **Deadhive Prince** | Fog Prince equivalent unlocked directly from vanilla Deadhive Prince (`18915-small_changes_otto.mod`); qualifies as a default Deadhive recruiter when [Same-Hive Recruitment](../mechanics/recruitment.md) is enabled. |
| **[Deadhive Queen](./queens.md)** | Complete explicit playable Deadhive Queen (`41-PlayableHivers.mod`; robotic by default with `is robot = true`, Skeleton Repair Kits/Beds, Oil, `hunger rate = 3.0`, speed skill `60–90`, `no hats = true` — still eligible for predatory feeding — or organic with Deadhive purple blood via **Races → Organic Queens**) able to rapidly replenish the swarm at half the default hunger cost of Western/Southern Queens. Uses Western Queen visuals by default unless an optional visual mod is installed (see [Compatibility](../compatibility/equipment-visuals/queen-retexture.md)). |

## Lore-accurate Deadhive defaults

Unlike Western and Southern Hives, Deadhive starts with four distinctive default behaviors active out of the box (every one of which can be adjusted live midgame):

1. **50% birth hunger costs & faster newborn recovery:**
   - Worker Drone: **`50`** hunger (vs `100`)
   - Soldier Drone: **`90`** hunger (vs `180`)
   - Prince: **`115`** hunger (vs `230`)
   - Queen: **`115`** hunger (vs `230`)
   - Newborn recovery unconsciousness: **`300 s`** (vs `600 s`)
2. **Attacked on sight (`On` by default):** Non-exempt NPC factions attack your Deadhive characters on sight regardless of faction alliance — without lowering your faction reputation or pulling non-Deadhive squadmates into automatic aggro. See [Faction Relations & Hostility](../mechanics/faction-relations.md).
3. **Predatory Feeding (`Consume corpses = On` and `Feed on incapacitated = On` by default):** Deadhive characters can hold right-click eligible non-robot corpses, unconscious victims, and restrained captives to **Feed** — consuming body parts to restore hunger and building up victim-coloured bloodspatter. See [Predatory Feeding](../mechanics/predatory-feeding.md).
4. **Acid immunity (`On` by default) & raw foods (`On` by default):** Both are **live** midgame player-only toggles via `ModifierTable` — protecting against acid hazards while allowing raw meat, human teeth, and loaded raw foods (turning raw foods Off restores merged FCS caste defaults without restarting).

## Wild Fogmen recognition & recruitment

Both **Hive Factions** settings default to **On** out of the box (and can be toggled Off live midgame for a hardcore outcast run):

- **Hive Factions → NPC Hives recognize matching player Hivers** (**On** by default): Unprovoked wild Fogmen spare your Deadhive characters instead of attacking, kidnapping, or eating them (non-Deadhive squadmates are still fair game for wild Fogmen!).
- **Hive Factions → Allow NPC Hive recruitment** (**On** by default): Deadhive Princes and Queens (or any Deadhive caste when **Any Hive caste can recruit** is On) can talk to wild Fogmen and mirror their `/WREE/!` scream (`<scream> (recruit)`) to recruit them directly into your squad.

## Settings & related guides

- Tune Deadhive rules live under **Settings → Mods → Playable Hivers → Deadhive** — see [Per-Hive Settings](../settings/reference.md#per-hive-settings).
- Play the dedicated Fog Islands start in [Deadhive Queen Scenario](../scenarios/deadhive-queen.md).
- Master the nutrition formulas, crime rules, and strategies in [Predatory Feeding](../mechanics/predatory-feeding.md).
