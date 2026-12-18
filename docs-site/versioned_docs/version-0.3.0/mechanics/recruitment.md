---
title: Same-Hive Recruitment
description: Optional dialogue recruitment of wild and roaming same-Hive NPCs in Playable Hivers, including caste requirements and safety guards.
---

![Deadhive same-Hive recruitment dialogue](../_assets/screenshots/ph_deadhive_recruitment.webp)

Alongside [Queen birthing](./hive-birth.md), Playable Hivers includes a **Same-Hive NPC Recruitment** mechanic (enabled by default) that lets your Hiver leaders recruit eligible roaming NPCs of their own Hive lineage directly through dialogue.

## Settings

Both settings live under **Settings → Mods → Playable Hivers → Hive Factions** and apply **live midgame** ([Hive Factions Settings](../settings/reference.md#hive-factions)):

1. **Allow NPC Hive recruitment** (default **On**): Enables same-Hive recruitment dialogue lines.
2. **Any Hive caste can recruit** (default **Off**, visible when recruitment is On):
   - When **Off**, only **Princes** and **Queens** of the matching Hive qualify as recruiters.
   - When **On**, any playable caste of that Hive (Worker, Soldier, Prince, Queen — or Praetorian if added by a compatibility mod) can recruit matching NPCs.

:::tip Pairs with NPC Hive recognition for hostile Hives
**Hive Factions → NPC Hives recognize matching player Hivers** is also **On** by default, so unprovoked wild Deadhive and Southern Hive patrols spare your matching characters and let you walk up and right-click talk to them cleanly. If you turn recognition **Off**, you can still recruit captured/caged same-Hive NPCs.
:::

## How recruitment works

1. Walk an eligible player character (by default, a **Prince** or **Queen** of the same Hive) up to an eligible NPC Hiver and initiate dialogue.
2. **Strict speaker matching:** Playable Hivers checks the **exact initiating player character** — a non-matching squadmate standing nearby cannot trigger recruitment, and a Hiver of one lineage (for example Western) can never recruit an NPC of another lineage (for example Southern or Deadhive).
3. Choose the recruitment dialogue reply:
   - **Deadhive:** Mirrors the exact vanilla `/WREE/!` scream rolled by the Fogman NPC as **`<scream> (recruit)`**.
   - **Western Hive, Southern Hive (and enabled external Hives):** Shows **`Join the Hive (recruit)`**.
4. Accepting transfers the NPC directly into your squad, normalizes any competing race alias onto the Hive's canonical race when needed (preserving all stats, health, fitted prosthetics, and equipment), clears stale hostile sense tags, and opens the **Character Editor** so you can rename or customize your new recruit.

## Protected NPCs (safety guards)

To prevent breaking towns, economies, or world states, Playable Hivers strictly blocks recruitment on all of the following NPCs:

- **Traders and shopkeepers** (including any NPC whose dialogue trades or whose squad owns a shop).
- **Plastic surgeons / character-editor service NPCs** (any NPC whose dialogue opens the character editor, such as UWE's *Fog Shaman*).
- **Diplomats.**
- **Unique** and **named** characters (such as faction leaders, NPC Queens, or special named recruits).
- **Dumb** (non-speaking) characters.
- **Non-Hive faction Hivers & hostile rogue Hive factions** (Hiver-race NPCs in non-Hive factions such as Bandits, Slavers, or United Cities, and hostile rogue Hive factions such as UWE's *Savage Hive* and Dark Hive's *Dark Reavers*, *Steel Raiders*, and *Traitors*).
- **NPCs who already have an existing join-squad dialogue** — dedicated bar recruits and NPCs with direct join-squad dialogues are always protected so vanilla or modded recruitable companions keep their authored quests and dialogue intact (while generic wild/faction Hive NPCs whose shared package only carries vanilla rescued-slave join lines remain recruitable).
