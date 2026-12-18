---
title: Known Issues & Limitations
description: Known issues and current limitations for Playable Hivers.
---

This page tracks known issues and current limitations of Playable Hivers.

## Known issues

- **Queen birth picker portraits (multiplayer only):** In Experimental Multiplayer, portraits in the Queen birth picker may not appear or may not be correct due to an upstream Meitou Client issue *(observed on Meitou Client `v0.35.0`)*.
- **Multiplayer mod detection requires matching Playable Hivers settings for connecting players:** Experimental Multiplayer requires players to use the exact Playable Hivers mod settings as the host to avoid mod-data rejections when attempting to connect. Even after syncing to the host's mods and load order players may be rejected if they have different local PH settings enabled  *(observed on Meitou Client `v0.35.0`)*.

## Current limitations

- **Meitou Client only (`>=0.35.0`):** Playable Hivers requires Meitou Client (API v9) and cannot run on original Kenshi or RE_Kenshi.
- **No mid-campaign removal of `PlayableHivers.mod`:** While removing or disabling supported *external* Hive mods mid-campaign is automatically recovered by `SavedHiverRecoveryPatch`, removing `PlayableHivers.mod` itself from a save that still contains Playable Hivers explicit Queens (`33`, `37`, `41-PlayableHivers.mod`) or Playable Hivers birth/start/test character templates (`10`–`24`, `64`–`65`, `71`–`73`, `105`–`229`, `260`–`414-PlayableHivers.mod`) is **not supported**. See [Save Safety & Mid-Campaign Mod Removal](../compatibility/save-safety.md).
- **Manual Predatory Feeding only:** Predatory Feeding is triggered manually via hold-right-click **Feed**. Hivers do not automatically seek out corpses or prisoners as an idle AI job.
- **Data-phase settings require a restart:** **Races → Organic Queens**, external Hive **Enable `<Hive>` compatibility** master switches, per-Hive companion trait propagation toggles (**Propagate Pearl traits to Queen & Praetorian**, **Propagate Primordial swim speed to Praetorian**), and all **Compatibility — ...** toggles modify FCS records at data load and require restarting Meitou Client to take effect. (Per-Hive **Acid immunity** and **Consume all raw foods (meat, teeth, fish)** apply live midgame via Meitou's `ModifierTable`.)
- **Save caps on transient trackers:** Active Queen birth cooldown timestamps (`PHB1`), active feeding sessions (`PHF1`), and display-only feeding bloodspatter records are capped at `512` serialized entries per save (stale/expired entries are pruned automatically).
- **Vendor blueprint changes apply on restock:** Enabling **Sell Hive Buildings blueprint** or changing **Hive Buildings blueprint rarity** affects new or refreshed vendor inventories, not shop stock already generated in an existing save.
- **Non-English localization:** Initial translations for the 9 non-English Kenshi Steam languages are AI-generated for accessibility; community review and pull requests are welcomed via [GitHub Issues](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues).
