---
title: Save Safety & Mid-Campaign Mod Removal
description: How Playable Hivers recovers characters if you remove or disable an external Hive mod mid-campaign, and why PlayableHivers.mod itself must stay enabled on active saves.
---

Kenshi normally turns characters into broken empty Greenlander ghosts if a race mod they depend on disappears from `mods.cfg`. Playable Hivers includes an automatic save-recovery layer (`SavedHiverRecoveryPatch`) to protect your campaign when changing optional external Hive mods.

## Removing or disabling an optional compatible Hive mod mid-campaign

If you remove an external Hive mod (or companion Queen/Praetorian patch) from `mods.cfg`, **or** turn off **`Enable <Hive> compatibility`** in Settings and restart, Playable Hivers intercepts any missing runtime-cloned race IDs (`68`–`70` or `100`–`229-PlayableHivers.mod`) and birth character templates while loading your save:

| Scenario | What Playable Hivers Does | Character State Preserved |
| --- | --- | --- |
| **Toggled `Enable <Hive> compatibility` Off** *(external mod still installed)* | Restores each affected character's race cleanly back onto the original source race ID from that external mod. | **100%** — stats, injuries, fitted prosthetics, and inventory intact. |
| **Removed external mod or companion patch from `mods.cfg`** | Maps each affected character onto the matching surviving built-in Playable Hivers caste (Western / Southern / Deadhive) and built-in birth template. | **100%** — stats, injuries, fitted prosthetics, and inventory intact. |

In both cases, Playable Hivers logs a clear recovery message in `log.txt` and displays a one-time in-game notice when the world loads so you know recovery took place.

## Do NOT remove `PlayableHivers.mod` itself mid-campaign

:::danger Unsupported mid-campaign removal
Do **not** remove `PlayableHivers.mod` from `mods.cfg` while loading an existing save that still contains Playable Hivers characters (`33`–`41`, `68`–`70`, or `100`–`229-PlayableHivers.mod`). Once `PlayableHivers.mod` is removed, its recovery hook is no longer loaded and unmodded Meitou Client cannot resolve those race IDs.

Start a **New Game** or **Import** without Playable Hivers characters before disabling `PlayableHivers.mod`.
:::

## Compatibility troubleshooting quick checks

1. **Changed a compatibility toggle and saw no difference?** Every **Compatibility — ...** toggle, **Enable `<Hive>` compatibility** master switch, and per-Hive **Consume raw foods** toggle is a **Restart** setting — restart Meitou Client after changing it.
2. **External Hive didn't appear in Settings or character creation?** Launch with `MEITOU_PLAYABLE_HIVERS_DEBUG=1` and inspect `PlayableHivers:` entries in `log.txt` to verify the `.mod` header was detected (see [Troubleshooting](../help/troubleshooting.md)).
3. **Northern Hive loaded from multiple mods (standalone + UWE + UHM)?** Playable Hivers automatically correlates them in strict priority order (`Northern Hive Race.mod` > `Universal Wasteland Expansion.mod` > `Ultimate Hive Mod.mod`) and suppresses duplicate race groups — see [Northern Hive](./lineages/northern-hive.md).
