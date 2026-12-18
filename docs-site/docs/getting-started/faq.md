---
title: FAQ
description: Frequently asked questions about Playable Hivers mechanics, settings, compatibility, and saves.
---

## General & installation

### Does Playable Hivers work on vanilla Kenshi (without Meitou Client)?

No. Playable Hivers is a Meitou Client `apiVersion: 9` (`>=0.35.0`) C# code + data mod. It uses Meitou's native modding API instead of RE_Kenshi native DLL hooks (with full SharedCoop and FreeClans multiplayer support).

### Do I need `QueenRetexture.mod` (`Southern Hive Queen and Fog Queen`)?

No, it is optional. Without it, Playable Hivers runs cleanly and gives Southern Hive and Deadhive Queens the Western Hive Queen visual mesh. Installing [QueenRetexture.mod](../compatibility/equipment-visuals/queen-retexture.md) adds distinct Southern Hive Queen and Fog Queen appearances and optional stat/dialogue traits.

### Does load order matter with other Hiver mods?

No. Playable Hivers' compatibility layer runs in two passes (`EditData` and `EditLateData`) and works identically whether loaded before or after any of the 27 supported Workshop mods *(note: if you use **`Animation - Collection Pack.mod`**, still place it above external race, armor, and overhaul mods per its author's load-order guide)*. See the [Compatibility Overview](../compatibility/overview.md).

## Races, Queens & birthing

### Why is my Queen hungry? Aren't vanilla Hive Queens robots?

In vanilla Kenshi, the unplayable NPC Hive Queen (`57335-Newwworld.mod`) actually defines `is robot = true` **with** `hunger rate = 3.0`, though vanilla Kenshi hid the hunger bar on robotic races. Playable Hivers' native Queens (`33`/`37`/`41-PlayableHivers.mod`) keep **robotic physiology by default** (`is robot = true` — Skeleton Repair Kits, Skeleton Repair Beds, Oil) with that active `3.0` hunger rate rendered and fed natively in Meitou Client `>=0.35.0` (`HungryRobotsEatFix`) so they eat food to fuel births (and robotic Deadhive Queens can still use predatory feeding).

Players who prefer organic Queens (First Aid Kits, normal beds, organic blood) can enable **Races → Organic Queens** (default **Off**, restart required), which converts all native and external playable Queens to `is robot = false`.

*(If you also install **Unlocked Subraces**, the opt-in **Compatibility — Unlocked Subraces → Use Unlocked Subraces robotic Queen** toggle (default **Off**, restart) specifically applies Unlocked Subraces' **zero-hunger** robotic Queen (`hunger rate = 0`, speed `50–100`) to vanilla-derived Queens — and is automatically hidden and ignored when **Races → Organic Queens** is On. See [Race Unlockers](../compatibility/unlockers/race-unlockers.md#unlocked-subraces).)*

### Why doesn't the `Give birth` option appear when I right-click my Queen?

Check all five requirements:
1. **Allow Queen births** is **On** under **Settings → Mods → Playable Hivers → Birth**.
2. You have the Queen **selected** before holding right-click on her.
3. The Queen is **alive**, **conscious**, and belongs to the player faction.
4. You are **holding right-click** (opening the context verb menu), not tapping right-click.
5. The character is a registered Playable Hivers Queen.

### Why are my newborns unconscious after I close the Character Editor?

By default, **Newborn unconscious after birth** is **On** (`600 s` for Western/Southern Hivers, `300 s` for Deadhive). While the Character Editor is open, the newborn stands cleanly on the platform so you can customize their look; once you close the editor, the recovery timer is re-applied. **Birth → Queen unconscious after birth** defaults to **Off**, though leaving it Off does not prevent a Queen from going unconscious from malnutrition if birth drains her hunger too low. You can shorten or disable birth recovery live in [Birth Settings](../settings/reference.md#birth) and [Per-Hive Settings](../settings/reference.md#per-hive-settings).

### Where are Praetorians? Why don't I see them in character creation or the birth menu?

Praetorians are **not** part of standalone vanilla Kenshi or standalone Playable Hivers. They appear automatically once you install a mod that adds them — such as [Hives Expanded](../compatibility/equipment-visuals/hives-expanded.md), [Universal Wasteland Expansion](../compatibility/overhauls/universal-wasteland-expansion.md), or an external Hive lineage with a Praetorian caste or companion patch.

## Hostility, feeding & trade

### Why are towns attacking my Deadhive character even though my faction is neutral or allied?

Deadhive has **Attacked on sight = On** by default. Non-exempt NPCs attack individual player characters of any Hive with **Attacked on sight** enabled — regardless of faction standing — without changing your faction relations or making your non-Deadhive squadmates hostile. You can toggle this live at any time under **Settings → Mods → Playable Hivers → Deadhive → Attacked on sight**. See [Faction Relations & Hostility](../mechanics/faction-relations.md).

### Why won't Western Hive shopkeepers trade with my Hivers?

Every Hive (including Western Hive, matching vanilla exile behavior) defaults to **Western Hivers trade with this Hive = Off**, so Western Hive general and robotics shopkeepers reject them as Hiveless. Turn **Western Hivers trade with this Hive** **On** for any Hive to open trade live midgame — including Western Hive robotics shops.

### Why can't my Deadhive character feed on a body?

Common causes:
- The feeder is already full (`>= 298 / 300` effective hunger including food currently digesting in their stomach), carrying someone, in combat, or imprisoned.
- The feeder is a **zero-hunger robotic race** (`is robot = true` with `hunger rate <= 0`, such as Unlocked Subraces' zero-hunger Queen). Playable Hivers' default robotic Deadhive Queen (`hunger rate = 3.0`) **can** feed normally.
- The target is a robot (Skeletons / robotic races), being carried, or a living player-faction squadmate.
- The matching per-Hive toggle (**Consume corpses** or **Feed on incapacitated**) is **Off** for that character's Hive.

See [Predatory Feeding — Troubleshooting and limitations](../mechanics/predatory-feeding.md#troubleshooting-and-limitations).

### Can I disable feeding bloodspatter, or make it fade faster?

Yes. Under **Settings → Mods → Playable Hivers → Predatory Feeding**, you can toggle **Feeding bloodspatter** Off live (immediately restoring native blood colour) or adjust **Feeding bloodspatter buildup** and **Feeding bloodspatter decay**. Walking into water washes bloodspatter clean in about 12 game seconds at default decay.

## Saves & troubleshooting

### Is it safe to change settings mid-save?

Most settings apply **live** mid-campaign without restarting. Settings marked **Restart** in the [Settings Reference](../settings/reference.md) are read at game startup from `meitou.user.json` and require restarting Meitou Client.

### What happens if I remove a compatible Hive race mod mid-campaign?

Playable Hivers automatically detects missing race IDs (including retired clone IDs from older Playable Hivers versions, external races, `Pearl Hive Executor`, and broken embedded stubs) and missing character templates during save load. Legacy clone saves migrate seamlessly onto direct base/external race IDs (posting a distinct one-time informational migration notice on load); removed or disabled mods recover affected characters onto their original source race or a matching surviving built-in Hiver caste while preserving 100% of stats, medical injuries, fitted prosthetics, and inventory. See [Save Safety & Mid-Campaign Mod Removal](../compatibility/save-safety.md).

### Can I remove Playable Hivers itself from an existing save?

No. If you remove `PlayableHivers.mod` from a save that still contains Playable Hivers characters, Playable Hivers is no longer loaded to recover their race IDs. Import without Playable Hivers characters or start a new game first.
