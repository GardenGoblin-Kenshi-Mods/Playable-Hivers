---
title: Settings Reference
description: Authoritative reference for every Playable Hivers setting — exact names, defaults, ranges, visibility rules, live vs restart scope, and save implications.
---

![Playable Hivers in-game mod settings menu](../_assets/screenshots/ph_mod_settings.webp)

All Playable Hivers options live in-game under **Settings → Mods → Playable Hivers**. This page is the single authoritative reference for every control name, default value, allowed range, visibility rule, and restart/save behavior.

:::info Scope legend
- **Live:** Applies immediately in-game without restarting (for `Starts`, applies on the next **New Game**).
- **Restart:** Data-phase setting read from `meitou.user.json` at game startup. Restart Meitou Client after changing it.
- **Hidden when absent:** Compatibility sub-groups and conditional rows stay hidden whenever the required optional mod or parent toggle is absent, without resetting your saved preference.
:::

---

## Races {#races}

| Setting Label | Type / Range | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Playable Queens** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Shows or hides all playable Queens in character creation and hides Queen-led starts (**Exiled Queen**, **Deadhive Queen**, and any loaded external Queen-led starts) from New Game when Off. Does not affect existing Queens or births in active saves. |
| **Organic Queens** | Toggle (`On` / `Off`) | `Off` | Always visible | **Restart.** When Off (default), native playable Queens keep robotic physiology (Skeleton Repair Kits/Beds, Oil) while retaining their `3.0` hunger rate for births (rendered and fed natively in MeitouClient `>=0.35.0`), and external Queens keep their mod-authored physiology. When On, converts all playable Queens (native and external) to organic physiology (First Aid Kits, normal beds, organic blood). |
| **Playable Praetorians** | Toggle (`On` / `Off`) | `On` | Visible when any loaded mod provides a Praetorian | **Live.** Shows or hides giant Praetorians in character creation and Hive starts. Does not affect existing Praetorians in active saves. |
| **Standardize Hiver race names in character creation** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Normalizes Hiver race and subrace labels in **New Game** character creation only (e.g., `Hive`, `Southern Hive`, `Deadhive`, `Hive Worker Drone`, `Southern Hive Soldier Drone`, `Deadhive Prince`) without altering plastic-surgeon screens, in-game HUD, dialogue, FCS records, or saves. Preserves native localized Kenshi names in non-English locales. |

---

## Starts {#starts}

| Setting Label | Type / Range | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Enable custom Hive starts** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Shows or hides **Exiled Queen**, **Exiled Troupe**, **Deadhive Queen**, and **Fog Prince** in New Game. Vanilla **The Hive Exile** remains available. |
| **Starter Hive Buildings research** | Toggle (`On` / `Off`) | `On` | Always visible | **Live (New Game).** Unlocks **Hive Buildings** research (including any enabled Hive building mod integrations) at start for any new game whose starting party includes at least one Hiver (including non-Hiver starts such as Nobodies or Wanderer). Turn Off for blueprint-only progression. |
| **All-Hivers test start** | Toggle (`On` / `Off`) | `Off` | Always visible | **Live.** Adds the **All Hivers (Test)** start (one character of every loaded Playable Hivers race/subrace grouped one squad per Hive at The Hub). Also enabled when `MEITOU_PLAYABLE_HIVERS_DEBUG=1`. |

---

## Blueprints {#blueprints}

| Setting Label | Type / Range | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Sell Hive Buildings blueprint** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Enables the **Hive Buildings** blueprint in town construction/adventure/rare/Hive shops and Hive caravans on new or refreshed vendor rolls (does not alter stock already generated). |
| **Hive Buildings blueprint rarity** | Slider (`0.25–5.0×`, step `0.25`) | `1.0×` | Visible when **Sell Hive Buildings blueprint** is On | **Live.** Multiplies the blueprint's roll weight across all 7 vendor lists on new/refreshed vendor rolls (minimum weight `1`). |

---

## Birth {#birth}

See [Hive Birth & Reproduction](../mechanics/hive-birth.md) for full gameplay details.

| Setting Label | Type / Range | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Allow Queen births** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Enables the hold-right-click **Give birth** verb and birth modal on selected living player Queens. Does not remove existing Queens. |
| **Allow Queen offspring** | Toggle (`On` / `Off`) | `On` | Visible when **Allow Queen births** is On | **Live.** Allows Queens to give birth to new Queens. |
| **Queen Praetorian births** | Toggle (`On` / `Off`) | `On` | Visible when **Allow Queen births** is On & any Hive has Queen + Praetorian | **Live.** Adds the **Praetorian** card to the birth modal for Queens whose Hive has a loaded Praetorian caste. |
| **Queen unconscious after birth** | Toggle (`On` / `Off`) | `Off` | Visible when **Allow Queen births** is On | **Live (next birth).** Knocks the Queen out after a successful birth for **Queen recovery duration (s)** (Queen stays conscious when Off). Does not prevent Queens from going unconscious due to malnutrition after giving birth. |
| **Queen recovery duration (s)** | Slider (`1–300 s`, step `1`) | `10 s` | Visible when **Allow Queen births** & **Queen unconscious after birth** are On | **Live (next birth).** Seconds the Queen remains unconscious after giving birth. |
| **Newborn unconscious after birth** | Toggle (`On` / `Off`) | `On` | Visible when **Allow Queen births** is On | **Live (next birth).** Applies each Hive's **Newborn recovery duration (s)** on spawn and re-applies it when closing the Character Editor. |
| **Newborn starting hunger** | Slider (`50–300`, step `5`) | `175` | Visible when **Allow Queen births** is On | **Live (next birth).** Starting displayed hunger (`50–300`) of newly birthed Hivers. |
| **Birth cooldown (hours)** | Slider (`0–72 h`, step `1`) | `0 h` | Visible when **Allow Queen births** is On | **Live & save-persisted.** Minimum in-game hours each Queen must wait between births (`0` = no cooldown). Tracked per Queen in saves. |

---

## Predatory Feeding {#feeding}

See [Predatory Feeding](../mechanics/predatory-feeding.md) for exact formulas and gameplay tradeoffs.

| Setting Label | Type / Range | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Feeding efficiency** | Slider (`0.25–3.0×`, step `0.25`) | `1.0×` | Always visible | **Live.** Multiplier for displayed hunger restored per HP of consumed flesh (`0.5 × efficiency` hunger/HP). Independent of feeding speed. |
| **Feeding speed** | Slider (`0.05–3.0×`, step `0.05`) | `1.0×` | Always visible | **Live (including active sessions).** Multiplier for tissue consumption rate (`14 HP/s` base at 0 Toughness; `~0.15×` matches vanilla prisoner-pole speed). Independent of feeding efficiency. |
| **Feeding bloodspatter** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Applies display-only victim-coloured bloodspatter to the feeder's head, arms, chest, and stomach while eating. Turning Off immediately restores native blood colour. |
| **Feeding bloodspatter buildup** | Slider (`0.25–5.0×`, step `0.25`) | `1.0×` | Visible when **Feeding bloodspatter** is On | **Live.** Scales how rapidly bloodspatter accumulates per bite (`80 HP` flesh for full coverage at `1.0×`). |
| **Feeding bloodspatter decay** | Slider (`0.25–5.0×`, step `0.25`) | `1.0×` | Visible when **Feeding bloodspatter** is On | **Live.** Scales drying (`180 s`), natural fade (`1800 s`), rain wash (`120 s`), and water wash (`12 s`). |

---

## Hive Factions {#hive-factions}

See [Faction Relations & Hostility](../mechanics/faction-relations.md) and [Same-Hive Recruitment](../mechanics/recruitment.md).

| Setting Label | Type / Range | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **NPC Hives recognize matching player Hivers** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Unprovoked NPCs of any mapped Hive spare player Hivers of the **same** Hive (no attacking, kidnapping, or eating; non-hostile talk cursor), without modifying faction relations or sparing non-matching squadmates. |
| **Allow NPC Hive recruitment** | Toggle (`On` / `Off`) | `On` | Always visible | **Live.** Allows matching-Hive Princes and Queens to recruit eligible non-unique, non-trader NPC Hivers of their own Hive via dialogue. |
| **Any Hive caste can recruit** | Toggle (`On` / `Off`) | `Off` | Visible when **Allow NPC Hive recruitment** is On | **Live.** Expands same-Hive NPC recruitment from Princes/Queens to all playable castes of that Hive. |

---

## Standardized Per-Hive Settings {#per-hive-settings}

**Western Hive**, **Southern Hive**, **Deadhive**, and every loaded external Hive mod (**Pearl Hive**, **Primordial Hive**, **Northern Hive**, **Dark Hive**, **Veil Hive**, **Eastern Hive**, **Ashland Hive**, **Feral Hive**, **Sandstorm Hive**, **Swampland Hive**, **Ashen Hive**, **Visceral Hive**, **Midland Hive**) share the exact same standardized settings layout inside their own collapsible SubGroup.

- **External Hive header toggle:** Loaded external Hives display **`Enable <Hive> compatibility`** (default **`On`**, **Restart**) in their collapsible header. Turning it Off hides child settings and leaves that external mod's races untouched by Playable Hivers (any saved characters on retired Playable Hivers clone IDs or missing templates recover cleanly on load; re-enabling a boot-disabled Hive keeps child settings hidden until you restart Meitou Client).

| Setting Label | Type / Range | Western / Southern / External Default | Deadhive Default | Visibility | Scope |
| --- | --- | --- | --- | --- | --- |
| **Drone birth hunger cost** | Slider (`0–300`, step `5`) | `100` | **`50`** | **Allow Queen births** On & Hive has Queen | **Live** |
| **Soldier Drone birth hunger cost** | Slider (`0–300`, step `5`) | `180` | **`90`** | **Allow Queen births** On & Hive has Queen | **Live** |
| **Prince birth hunger cost** | Slider (`0–300`, step `5`) | `230` | **`115`** | **Allow Queen births** On & Hive has Queen | **Live** |
| **Queen birth hunger cost** | Slider (`0–300`, step `5`) | `230` | **`115`** | **Allow Queen births** & **Allow Queen offspring** On & Hive has Queen | **Live** |
| **Praetorian birth hunger cost** | Slider (`0–300`, step `5`) | `230` | **`115`** | **Allow Queen births** & **Queen Praetorian births** On & Hive has Queen + Praetorian | **Live** |
| **Newborn recovery duration (s)** | Slider (`0–1800 s`, step `30`) | `600 s` | **`300 s`** | **Allow Queen births** & **Newborn unconscious after birth** On & Hive has Queen | **Live (next birth)** |
| **Western Hivers trade with this Hive** | Toggle (`On` / `Off`) | `Off` | `Off` | Hive enabled | **Live** |
| **Attacked on sight** | Toggle (`On` / `Off`) | `Off` | **`On`** | Hive enabled | **Live** |
| **Consume corpses** | Toggle (`On` / `Off`) | `Off` | **`On`** | Hive enabled | **Live** |
| **Feed on incapacitated** | Toggle (`On` / `Off`) | `Off` | **`On`** | Hive enabled | **Live** |
| **Acid immunity** | Toggle (`On` / `Off`) | `On` | `On` | Hive enabled | **Live** (player-only via `ModifierTable`: On grants acid rain/water/ground immunity; Off applies vanilla acid damage without altering wild NPCs) |
| **Consume all raw foods (meat, teeth, fish)** | Toggle (`On` / `Off`) | `On` | `On` | Hive enabled | **Live** (player-only via `ModifierTable`: On adds all raw special foods; Off keeps pure FCS defaults) |

### Lineage-specific compatibility toggles inside Hive SubGroups

| SubGroup | Setting Label | Default | Visibility | Scope & Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Pearl Hive** | **Propagate Pearl traits to Queen & Praetorian** | `On` | Pearl compat On & companion Queen or Praetorian loaded | **Restart.** Propagates Pearl Hive's `DustStorm` immunity, `4.0` heal rate, and `0.15` bleed rate onto companion Pearl Queen and Praetorian races. |
| **Primordial Hive** | **Propagate Primordial swim speed to Praetorian** | `On` | Primordial compat On & Praetorian loaded | **Restart.** Propagates Radiant Primordial Hive's amphibious `3.0×` swim speed onto the companion Primordial Praetorian race. |

---

## Compatibility Settings {#compatibility-settings}

All settings below are **Restart**-scoped data-phase controls and stay completely hidden unless their source mod is loaded. See the [Compatibility Overview](../compatibility/overview.md) for detailed explanations of each integration.

| SubGroup | Setting Label | Default | Visibility Condition | Gameplay Effect |
| --- | --- | --- | --- | --- |
| **Compatibility — Animation Collection Pack** | **Apply ACP Hiver armor overrides** | `Off` | `Animation - Collection Pack.mod` loaded | When Off (default), reverts ACP's Queen/Prince additions on Hives Expanded, Pearl Hive, and UHM plate armors and helmets (including Northern Hive Berserker Plate Armor) to match vanilla and owning mods. When On, keeps ACP's Hiver armor overrides and extends them consistently across all active Queens (and Princes on Northern Hive Berserker Plate Armor). |
| **Compatibility — Queen Retexture** | **Use alternate Queen meshes** | `On` | `QueenRetexture.mod` loaded | Copies Southern Hive Queen and Fog Queen body textures/heads onto Playable Hivers' matching Queens. Off keeps Western Queen visuals. |
| **Compatibility — Queen Retexture** | **Use Queen Retexture stats & traits** | `On` | `QueenRetexture.mod` loaded | Propagates `QueenRetexture.mod`'s custom Queen stats (`hunger 1.5`, speed `70–140`, bleed `0.1`, max blood `75`), lineage blood colours, and severed limbs onto Southern and Deadhive Queens. |
| **Compatibility — Unlocked Subraces** | **Use Unlocked Subraces robotic Queen** | `Off` | `UnlockedSubraces.mod` loaded & `Races → Organic Queens` Off | Opt-in conflicting physiology: applies `is robot = true`, `hunger rate = 0`, speed `50–100` to Playable Hivers' vanilla-derived Queens. *(Zero-hunger Queens cannot eat to replenish non-zero birth hunger costs.)* |
| **Compatibility — Just a Hiver Mod** | **Apply Hive Queen natural armour** | `On` | `Just a Hiver Mod.mod` or `Ultimate Hive Mod.mod` loaded | Propagates `Hiver Exoskeleton` and `Hiver Shell` natural armour onto Playable Hivers' explicit Queens (`33`, `37`, `41`). *(Note: `Hiver Shell` helmet compatibility on all playable Hivers & Soldiers/Praetorians and non-Queen Hiver shirt rules apply automatically whenever a mod provides `Hiver Shell` or Hiver shirts.)* |
| **Compatibility — Praetorian Fix** | **Apply Praetorian fix body morph** | `On` | `Praetorian fix.mod` & any Praetorian loaded | Replaces qualifying Praetorian races' `editor limits` with `fixed_prae` proportions (persisting across character creation, Randomise, Reset, Plastic Surgeon, and generated NPCs; excluding custom-limit Visceral Apex & Dark Praetorian) and applies `fixed_prae.bod2` to qualifying Queen-born Praetorians. |
| **Compatibility — Ultimate Hive Mod** | **Apply UHM per-Hive weather immunities** | `On` | `Ultimate Hive Mod.mod` loaded | Propagates UHM's per-Hive weather immunities (`Gas` Western, `Burning` Southern, `Gas/Burning/DustStorm` Queens, `DustStorm` Dark, `Gas/Burning` Primordial). Off strips UHM-added non-Acid immunities while keeping source-mod immunities. |
| **Compatibility — Ultimate Hive Mod** | **Apply UHM Hive & Queen stat rebalance** | `On` | `Ultimate Hive Mod.mod` loaded | Propagates UHM's Queen self-healing/physiology and Western/Southern/Deadhive/Praetorian/external stat rebalance. Off restores vanilla (`BaseGameData`), Hives Expanded Praetorian, and external Hive source-mod baselines (including Dark Praetorian `self healing = true` and Pearl healing rate) without clobbering enabled UWE overrides. |
| **Compatibility — Ultimate Hive Mod** | **Normalize Praetorian HP (UHM half-HP balance)** | `On` | `Ultimate Hive Mod.mod` & any Praetorian loaded | Normalizes all registered playable Praetorians to UHM's ~half-HP scale (`300/250` standard, `250/200` Deadhive, `350/300` Dark) regardless of load order. Off restores full Hives Expanded Praetorian HP (`600/400/350`, `400/300/250`, `500/400/350`); leaves UHM's Northern Hive Titan untouched in both states. |
| **Compatibility — Universal Wasteland Expansion** | **Apply UWE Hiver unarmed weapon (FISTS- hiver)** | `On` | `Universal Wasteland Expansion.mod` loaded | Propagates UWE's `FISTS- hiver` unarmed weapon onto UWE-touched playable Hivers. Off reverts to vanilla fists. |
| **Compatibility — Universal Wasteland Expansion** | **Apply UWE Soldier & Deadhive gas immunity** | `On` | `Universal Wasteland Expansion.mod` loaded | Propagates UWE's `Gas` weather immunity onto Southern Soldier and Deadhive lineages. |
| **Compatibility — Universal Wasteland Expansion** | **Apply UWE Hiver stat & anatomy overhaul** | `On` | `Universal Wasteland Expansion.mod` loaded | Propagates UWE's blood range (`35/65–90`), vision, anatomy HP/hit-chance, and Deadhive hunger/skills onto Western, Southern, and Deadhive races. Off restores vanilla `BaseGameData` stats (respecting enabled UHM overrides). |
| **Compatibility — Universal Wasteland Expansion** | **Apply UWE Praetorian extra attack slots** | `On` | `Universal Wasteland Expansion.mod` & any Praetorian loaded | Preserves UWE's `extra attack slots = 2` on UWE-supported playable Praetorians. Off resets to `0`. |
| **Compatibility — Universal Wasteland Expansion** | **Apply UWE Hiver heads, Leisure anims & bed AI** | `On` | `Universal Wasteland Expansion.mod` loaded | Propagates UWE's expanded Hiver head variants (`+26` Southern, `+8` Deadhive), body mask, `Leisure Objects` animations, and `get out of bed` AI goal onto UWE-touched Hivers. |
| **Compatibility — Universal Wasteland Expansion** | **Apply UWE Hive trader & Wrath of the Fog hooks** | `On` | `Universal Wasteland Expansion.mod` loaded | Gates UWE's expanded Hive traders/bars/caravans with per-Hive Western trade toggles, registers `The Southern Hive Exile` for starter research, and aligns Deadhive race-group parity for `Wrath of the Fog`. |
| **Compatibility — Universal Wasteland Expansion** | **Extend UWE universal mechanics to external Hive mods** | `On` | `Universal Wasteland Expansion.mod` loaded | Cross-mod harmonization (default On): extends enabled UWE universal combat/animation/AI mechanics (`FISTS- hiver`, `Leisure Objects`, `get out of bed`, Praetorian extra attack slots) to other external playable Hive mods without altering their lineage stats. |
| **Compatibility — Hive Buildings** | **Include Hive Buildings mod in Hive Buildings tech** | `On` | `HiveBuildings.mod` loaded | Merges `HiveBuildings.mod`'s `Hive Technology` and `Campfire Cooking` dwellings, furniture, and campfire cooking unlocks into Playable Hivers' **Hive Buildings** starter/blueprint research. Turn Off to leave them on `HiveBuildings.mod`'s own research tree. |
| **Compatibility — Hoser's Hive Buildings** | **Include Hoser's Hive Buildings in Hive Buildings tech** | `On` | `Hoser_Hive_Buildings.mod` loaded | Merges `Hoser_Hive_Buildings.mod`'s hive huts, towers, walls, and gates into Playable Hivers' **Hive Buildings** starter/blueprint research without unlocking unrelated vanilla research tiers. Turn Off to leave them on vanilla research tiers. |
