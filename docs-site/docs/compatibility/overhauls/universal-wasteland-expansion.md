---
title: Universal Wasteland Expansion (UWE)
description: Playable Hivers compatibility guide for Universal Wasteland Expansion — races, bundled Praetorians, combat/anatomy toggles, traders, Wrath of the Fog, and Mechanical Hive.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Primary Overhaul** | **Universal Wasteland Expansion** | [Workshop `2142406806`](https://steamcommunity.com/sharedfiles/filedetails/?id=2142406806) | `Universal Wasteland Expansion.mod` | Optional (load in any order) |

All overhaul content, races, factions, starts, animations, items, and world-state campaigns belong to the original Universal Wasteland Expansion creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=2142406806) for full credits.

---

## Integration summary

**Universal Wasteland Expansion (UWE)** touches nearly every aspect of Kenshi's Hives: new Hive lineages, bundled giant Praetorians, unarmed weapons, weather immunities, anatomy rebalances, cosmetics, traders, and Hive starts. Playable Hivers integrates UWE cleanly in **any load order**, exposing granular opt-out toggles (all **On** by default, including extending universal UWE mechanics to external Hive mods) under **Compatibility — Universal Wasteland Expansion**.

## Lineages included in UWE

Rather than duplicating lineage details here, see the dedicated guides for each UWE-touched lineage:

- **[Midland Hive](../lineages/midland-hive.md):** Activated directly in-place with all 5 castes (Worker, Soldier, Prince, Queen — robotic as authored by UWE by default, or organic when **Races → Organic Queens** is On — and giant Midland Hive Praetorian).
- **[Northern Hive](../lineages/northern-hive.md):** UWE's Northern Hive (`5007825`, full 5 castes) is automatically correlated with standalone `Northern Hive Race.mod` and `Ultimate Hive Mod.mod` in priority order (`Northern Hive Race.mod` > UWE > UHM), suppressing duplicate groups cleanly.
- **Bundled Western, Southern & Deadhive Praetorians:** UWE ships Hives Expanded's giant Praetorian editor limits and meshes, so Playable Hivers activates playable and birthable giant Praetorians for Western, Southern, and Deadhive automatically (controlled live via **Races → Playable Praetorians** and **Birth → Queen Praetorian births**).
- **Mechanical Hive (intentionally preserved as Skeletons):** UWE's robotic **Mechanical Hive** (`5007297-Mechanical_Hive.mod`) is **not** converted into an organic playable Hive lineage — Playable Hivers leaves it untouched as Skeletons so its robotic lore and mechanics remain intact.

## Preserved / inherited from UWE vs. Playable Hivers integration

### Preserved natively from UWE

- **Mechanical Hive** remains robotic Skeletons.
- **NPC Queen Rescue and Fog-escalation world-state campaigns** remain completely untouched (Playable Hivers never mutates NPC Queen records).
- **Hostile `Savage Hive` raider faction (`2759716`):** Explicitly excluded from **NPC Hives recognize matching player Hivers** so hostile Savage Hive raiders do not falsely treat player Hivers as friendly.
- **UWE equipment & starts:** UWE race-restricted armor/items propagate across all active Playable Hivers races automatically via `EquipmentCompat`, while `HiverHeadgearRegistry` keeps UWE's Worker-intended multi-caste Hive Helmets excluded from Soldiers & Praetorians across all load orders.

### Propagated & controlled by Playable Hivers

Every propagated mechanic below is gated under **Settings → Mods → Playable Hivers → Compatibility — Universal Wasteland Expansion** ([Settings Reference](../../settings/reference.md#compatibility-settings), **Restart** required):

- **Unarmed weapon (`FISTS- hiver`):** Propagates UWE's custom Hiver unarmed weapon onto UWE-touched playable Hivers (**Apply UWE Hiver unarmed weapon (FISTS- hiver)**, default **On**).
- **Gas weather immunity:** Propagates UWE's `Gas` immunity onto Southern Soldier and Deadhive (**Apply UWE Soldier & Deadhive gas immunity**, default **On**).
- **Stat & anatomy overhaul:** Propagates UWE's blood range (`35 / 65–90`), vision, anatomy HP/hit-chance, and Deadhive hunger/skills across Western, Southern, and Deadhive (**Apply UWE Hiver stat & anatomy overhaul**, default **On**; Off restores vanilla `BaseGameData` stats while respecting enabled UHM overrides).
- **Praetorian extra attack slots:** Preserves UWE's `extra attack slots = 2` on UWE-supported playable Praetorians (**Apply UWE Praetorian extra attack slots**, default **On**).
- **Cosmetics & AI:** Propagates UWE's expanded Hiver head variants (`+26` Southern, `+8` Deadhive), body mask, `Leisure Objects` animations, and `get out of bed` AI goal (**Apply UWE Hiver heads, Leisure anims & bed AI**, default **On**; turning Off strips `Leisure Objects` animations, `get out of bed` AI, UWE heads, and body masks from vanilla Hivers, and strips UWE-forwarded heads and body masks from explicit Queens `33`/`37`/`41` and Hives Expanded Praetorians `1535109`/`1535117`/`1535116`).
- **Hive traders, `The Southern Hive Exile`, & `Wrath of the Fog` hooks** (**Apply UWE Hive trader & Wrath of the Fog hooks**, default **On**):
  - Gates UWE's expanded Hive traders, barmen, animal bosses, and bribe traders with each Hive's live **Western Hivers trade with this Hive** toggle.
  - Registers UWE's **`The Southern Hive Exile`** (`5037173`) and **`Wrath of the Fog`** (`5030384`) starts for **Starts → Starter Hive Buildings research**.
  - Aligns Deadhive race-group parity for UWE's **`Wrath of the Fog`** start and recruitment (`DC 65 == 1`) regardless of load order.
- **Extension to non-UWE external Hive mods:** **Extend UWE universal mechanics to external Hive mods** (default **On**) extends enabled universal UWE combat/animation/AI mechanics (`FISTS- hiver`, `Leisure Objects`, `get out of bed`, Praetorian `extra attack slots = 2`) to other loaded external Hive mods without altering their unique lineage stats.

### Running UWE + Ultimate Hive Mod (UHM) together

Both mega-overhauls can run side-by-side in any load order:

- **Northern Hive correlation:** Playable Hivers deduplicates Northern Hive in strict priority order (`Northern Hive Race.mod` > UWE > UHM) so only one clean Northern Hive group appears.
- **Isolated opt-out reversal:** Turning **Apply UWE Hiver stat & anatomy overhaul** Off while **Apply UHM Hive & Queen stat rebalance** stays On preserves UHM's active overhaul (and vice versa) instead of clobbering the enabled sibling overhaul with vanilla `BaseGameData`. Turning both Off restores clean vanilla base-game stats.

### Redundant UWE overlaps handled automatically

- **Duplicate `Dead Hive` group (`5022194`) and vanilla Southern/Deadhive playable unlocks:** Auto-suppressed in character creation so you see one clean entry per caste.
- **UWE raw fish & Human Teeth diets (`Grand Fish`, `Thinfish`, `Human Teeth`):** Handled natively and expansively per Hive via Playable Hivers' built-in `<Hive> → Consume all raw foods (meat, teeth, fish)` (**On** by default, live midgame, applied **player-only via `ModifierTable`**; turning Off restores merged FCS `special food` defaults).

## Related guides

- [Midland Hive Lineage Guide](../lineages/midland-hive.md)
- [Northern Hive Lineage Guide](../lineages/northern-hive.md)
- [Hives Expanded & Praetorian Fix](../equipment-visuals/hives-expanded.md)
- [Settings Reference — Compatibility Settings](../../settings/reference.md#compatibility-settings)
