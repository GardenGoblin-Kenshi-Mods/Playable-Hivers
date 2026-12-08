---
title: Faction Relations & Hostility
description: Per-Hive attack-on-sight hostility, Western Hive shopkeeper trade toggles, and generalized NPC Hive recognition in Playable Hivers.
---

Playable Hivers gives you fine-grained, per-character control over how towns, Western Hive traders, and wild NPC Hive patrols react to your Hivers — **without corrupting Kenshi's faction relations table**.

## Attacked on sight (per Hive)

- **Setting:** `<Hive> → Attacked on sight` ([Per-Hive Settings](../settings/reference.md#per-hive-settings), live midgame).
- **Defaults:** **On** for **Deadhive**, **Off** for **Western Hive** and **Southern Hive**.

When **Attacked on sight** is **On** for a Hive:

- Non-exempt NPC factions attack individual player-faction characters of that Hive on sight **regardless of faction alliance**.
- **Per-character isolation:** Only characters of the enabled Hive trigger aggression. Squadmates from other races or other Hives are **not** marked hostile, and your global `FactionRelations` score is never mutated.
- **Exemptions:** The following lookers will **not** trigger race-based attack-on-sight:
  - Same-Hive NPCs (for example, wild Deadhive NPCs do not trigger Deadhive attack-on-sight rules — their behavior follows normal faction relations or NPC Hive recognition below).
  - Animals.
  - Hired player contracts (mercenaries/bodyguards currently employed by your faction).
  - Non-combatant slaves, imprisoned NPCs, and freed NPCs.
- **Turning Off mid-campaign:** Immediately stops new race-triggered aggression without aborting fights already in progress or erasing crimes/bounties already committed.

## Western Hive shopkeeper trade (per Hive)

- **Setting:** `<Hive> → Western Hivers trade with this Hive` ([Per-Hive Settings](../settings/reference.md#per-hive-settings), live midgame).
- **Defaults:** **Off** for every Hive — including Western Hive (matching vanilla exiled-Hiver rejection).

When **Off**:

- Western Hive general shopkeepers and Western Hive robotics shopkeepers reject your Hivers of that Hive as *Hiveless* / *lost ones*.
- In mixed squads where a non-Hive character initiates dialogue near a disallowed Hive squadmate, the shopkeeper checks nearby living squadmates and respects the disallowed Hive's rejection rule.

When **On**:

- Western Hive general shopkeepers **and** Western Hive robotics shopkeepers trade normally with characters of that Hive while still recognizing them as **Hive** in dialogue.
- Playable Hivers specifically fixes the vanilla robotics shopkeeper gate (`96267-__Southern hive.mod`) so robotics limbs and repair kits actually open for trade when enabled.

## Generalized NPC Hive recognition

- **Setting:** **Hive Factions → NPC Hives recognize matching player Hivers** ([Hive Factions Settings](../settings/reference.md#hive-factions), default **On**, live midgame).

When **On** (default):

- Unprovoked NPCs of a Hive lineage spare player-faction Hivers of the **exact same Hive** — they will not attack, target, kidnap, or eat your matching Hivers, and the hover cursor/outline will not flag unprovoked wild same-Hive NPCs as hostile.
- **Right-click talking & hostile-faction same-Hive trade/services:** Recognized unprovoked same-Hive NPCs can be talked to directly (useful for [Same-Hive Recruitment](./recruitment.md)), and recognized same-Hive player Hivers can trade and access ally-gated merchant/surgeon dialogues on hostile-faction same-Hive NPCs (such as UWE's `Fog Bone Merchant`, `Fog Shaman`, and Southern Hive armor shopkeepers) without needing a `+50` faction alliance or triggering hostile trader attack redirects.
- **Provocation:** Attacking or provoking a recognized same-Hive squad marks you as a temporary enemy (`TempEnemy`) and they will fight back normally.
- **Player auto-targeting restraint:** Player Hivers also refrain from auto-targeting unprovoked recognized same-Hive NPCs; explicit manual attack orders, defensive retaliation, or active pending crimes still engage normally.
- **Non-Hive & hostile rogue/bandit factions excluded:** Hiver-race NPCs belonging to **non-Hive factions** (such as Bandits, Slavers, or United Cities guards) and **hostile rogue/bandit Hive factions** (such as UWE's *Savage Hive* and Dark Hive's *Dark Reavers*, *Steel Raiders*, and *Traitors*) are explicitly excluded from recognition and remain hostile according to normal faction relations.
- **Mixed squads stay realistic:** Faction relations are not modified, so non-matching squadmates — including Humans, Shek, Skeletons, or Hivers from a *different* Hive — remain normal faction targets for wild patrols.

When **Off**:

- Wild NPC Hives (such as Deadhive Fogmen and Southern Hive patrols) treat your player squad according to standard Kenshi faction relations (meaning wild Fogmen and Southern Hive remain hostile).

## Racial dialogue recognition

Independently of trade or hostility toggles, Playable Hivers fixes Kenshi's `/RACENAME/` and `/RACENAMEHIVE/` dialogue word swaps so NPCs throughout the world recognize Southern Hivers, Deadhive, Queens, and enabled external Hive mods as **Hive** (and **Hiveless** / **no-hive** where applicable) instead of mistakenly addressing them as **Human**.
