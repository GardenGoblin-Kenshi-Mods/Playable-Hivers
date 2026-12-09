---
title: Pearl Hive
description: Playable Hivers lineage guide for Pearl Hive and its optional companion Queen and Praetorian patches.
---

## Mod links & attribution {#companion-patches}

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Lineage Mod** | **Pearl Hive** | [Workshop `2116555527`](https://steamcommunity.com/sharedfiles/filedetails/?id=2116555527) | `Pearl Hive.mod` | Required for Pearl Hive |
| **Companion Queen Patch** | **Pearl Queen Patch** | [Workshop `2928930643`](https://steamcommunity.com/sharedfiles/filedetails/?id=2928930643) | `Pearl queen patch.mod` | Optional — adds playable & birthing Pearl Hive Queen |
| **Companion Praetorian Patch** | **Pearl Hive Praetorian** | [Workshop `2883970482`](https://steamcommunity.com/sharedfiles/filedetails/?id=2883970482) | `Pearl Hive Praetorian.mod` | Optional — adds playable & birthable Pearl Hive Praetorian |

All Pearl Hive visuals, meshes, factions, lore, and companion castes belong to their original Steam Workshop creators — see the linked Workshop pages above for full credits.

---

## Castes & companion unlocks

Playable Hivers activates only the castes actually provided by your installed mods directly in-place (in any load order):

| Caste | Source Mod | Notes |
| --- | --- | --- |
| **Pearl Worker, Soldier, Prince** | `Pearl Hive.mod` | Activated directly in-place whenever `Pearl Hive.mod` is loaded. |
| **Pearl Hive Queen** | `Pearl queen patch.mod` | Activated directly as a playable birthing Queen (preserving robotic physiology by default when **Races → Organic Queens** is Off, or organic when On) only when the companion Queen patch is loaded. |
| **Pearl Hive Praetorian** | `Pearl Hive Praetorian.mod` | Activated directly as a playable & birthable giant Praetorian only when the companion Praetorian patch is loaded. |

*(If you also run [Ultimate Hive Mod](../overhauls/ultimate-hive-mod.md): loading `Pearl Hive Praetorian.mod` automatically suppresses UHM's duplicate `Pearl Hive Executor` (`5007342`). Without `Pearl Hive Praetorian.mod`, `Pearl Hive Executor` stays registered under Pearl Hive so per-Hive settings still apply.)*

## Signature traits & gameplay feel

### Preserved from Pearl Hive

- **Glass-cannon regeneration:** Pearl Hivers combine fragile limb HP (`68 / 90 / 72`) with unusually fast natural healing (`4.0–5.0`), very low bleed rate (`0.15`), pink blood, and **`DustStorm` weather immunity**.
- **NPC faction & mod starts:** Pearl Hive's NPC faction and custom starts stay intact.

### Added & uplifted by Playable Hivers

- **Companion trait parity (`Pearl Hive → Propagate Pearl traits to Queen & Praetorian`, default `On`, Restart):** Propagates Pearl Hive's signature `DustStorm` immunity, rapid healing (`4.0`), and low bleed (`0.15`) onto the companion Pearl Hive Queen and Pearl Hive Praetorian races so your entire lineage feels consistent.
- **Queen birthing:** When `Pearl queen patch.mod` is loaded, Pearl Queens gain full hold-right-click **Give birth** support (including birthing Pearl Praetorians when `Pearl Hive Praetorian.mod` is also loaded). By default (**Races → Organic Queens = Off**), Playable Hivers preserves Pearl Queen's robotic physiology (`is robot = true`), sets `hunger rate = 3.0`, and enforces a `60/90` speed floor; turning **Races → Organic Queens** **On** converts Pearl Queen to organic (`is robot = false`).
- **Cross-mod gear, headgear rules, ACP/UWE harmonization & live diet/Acid:** Automatic compatibility with vanilla, `Hives Expanded`, `Just a Hiver Mod`, and `UWE` armor; forward-compatible `HiverHeadgearRegistry` rules keep Pearl Hive's Worker-intended multi-caste Hive Helmets excluded from Soldiers & Praetorians, preserve pure-FCS hat mods when no targeted headgear is loaded, and unlock Soldiers, Praetorians, and Queens for `Hiver Shell`; when `Animation - Collection Pack.mod` is loaded with **Apply ACP Hiver armor overrides** Off, ACP's 7 Pearl armor/helmet overrides are cleanly reverted; UWE's default-On external harmonization (`Extend UWE universal mechanics to external Hive mods`) applies when UWE is loaded; `/RACENAME/` recognition, Exile start selection, and live player-only `ModifierTable` controls for **`Pearl Hive → Acid immunity`** and **`Consume all raw foods (meat, teeth, fish)`**.
- **Standardized Pearl Hive settings:** Collapsible **Pearl Hive** SubGroup with **`Enable Pearl Hive compatibility`** (`On`, Restart) and standard external Hive defaults (`100 / 180 / 230 / 230 / 230` birth costs, `600 s` newborn KO, **Attacked on sight = Off**, **Consume corpses = Off**, **Feed on incapacitated = Off**, **Acid immunity = On** (Live), **Consume all raw foods (meat, teeth, fish) = On** (Live)). See [Per-Hive Settings](../../settings/reference.md#per-hive-settings).

## Cross-mod notes & playstyle tips

- **With Ultimate Hive Mod:** If you want Pearl Hive's original `4.0–5.0` heal rate and `0.15` bleed rate instead of UHM's stat rebalance, turn **Compatibility — Ultimate Hive Mod → Apply UHM Hive & Queen stat rebalance** Off and restart.
- **Playstyle:** Pearl Hivers' fragile HP makes early-game skirmishes punishing, so leverage their high healing rate and low bleed to recover rapidly between fights, and use `DustStorm` immunity to travel and settle safely in desert/duststorm zones.
- **Companion-patch requirement:** `Pearl queen patch.mod` and `Pearl Hive Praetorian.mod` require `Pearl Hive.mod` to be loaded; if either companion patch is loaded alone without base Pearl Hive castes, Playable Hivers skips registering it cleanly rather than letting a Pearl Queen birth Western Hivers.
- **Safe mid-save removal:** Toggling **Enable Pearl Hive compatibility** Off or removing Pearl mods recovers characters cleanly via [Save Safety](../save-safety.md).
