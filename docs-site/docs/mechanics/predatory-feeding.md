---
title: Predatory Feeding
description: Complete player guide to Predatory Feeding in Playable Hivers — eligible targets, lifecycle, exact hunger formulas, bloodspatter, stealth/crime rules, and strategies.
---

![Deadhive Hivers using Predatory Feeding](../_assets/screenshots/deadhive_eating.webp)

## Overview

**Predatory Feeding** lets hungry Hivers sustain themselves directly on fallen enemies, unconscious targets, and restrained captives by consuming their body parts to restore hunger.

Out of the box, Predatory Feeding is enabled by default for **[Deadhive (Fogmen)](../races/deadhive-fogmen.md)** (**Consume corpses = On** and **Feed on incapacitated = On**) and disabled by default for Western and Southern Hives. Because both toggles are exposed per Hive and apply **live midgame**, you can enable Predatory Feeding on any native Hive for custom campaigns or turn it off on Deadhive at any time.

:::note Standalone native behavior
This article describes only standalone Playable Hivers feeding mechanics. Optional-mod interactions (such as prosthetic compatibility with `Hive Prosthetics` or Praetorian feeding with `Hives Expanded`) are documented under [Compatibility](../compatibility/overview.md).
:::

---

## Eligible targets

Every target must be **organic** (`is robot = false`), **not currently being carried**, and have remaining consumable biological tissue (`> 0.01 HP` above `-MaxHp`). Robotic characters (such as Skeletons) and already-picked-clean bodies are never eligible.

Target eligibility is split into three distinct cases controlled by two per-Hive settings:

### 1. Corpses (`Consume corpses`)

- **Setting:** `<Hive> → Consume corpses` (default **On** for Deadhive, **Off** for Western/Southern).
- **Eligibility:** Any dead organic character on the ground (including fallen NPCs, bandits, animals, or deceased squadmates) that is not being carried and still has edible tissue remaining.
- **Outcome:** Degrades the corpse's remaining biological body parts until either the feeder reaches full hunger (`300 / 300`) or the corpse is depleted. When a corpse's edible tissue is exhausted, **the depleted corpse is removed from the world**.

### 2. Unconscious characters (`Feed on incapacitated`)

- **Setting:** `<Hive> → Feed on incapacitated` (default **On** for Deadhive, **Off** for Western/Southern).
- **Eligibility:** Any living organic character lying incapacitated/unconscious on the ground (`HeldState.None` and `Incapacitated`), not being carried, belonging to NPCs or (in `FreeClans` multiplayer) a rival player clan.
- **Friendly-fire & multiplayer protection:** Living own-faction (`SharedCoop` teammate) characters are always excluded to prevent accidental cannibalism of your own downed characters. In `FreeClans`, feeding on a rival clan's living character follows Meitou's unprovoked-attack guards (`MutualWar` + `PvpZone` rules and faction leadership requirements before declaring war upon reaching the target).
- **KO preservation:** Unlike vanilla Fogman pole feeding (which wakes bound victims to scream), feeding on an unconscious target **preserves their existing KO timer** so biting them does not accidentally wake them up mid-meal.
- **Death transition:** If a living victim dies while you are feeding on them:
  - If your feeder's Hive has **Consume corpses = On**, feeding continues seamlessly on the corpse until the feeder is full or the body is depleted.
  - If **Consume corpses = Off**, feeding stops immediately once the victim dies.

### 3. Prisoners & restrained captives (`Feed on incapacitated`)

- **Setting:** `<Hive> → Feed on incapacitated` (default **On** for Deadhive, **Off** for Western/Southern).
- **Eligibility:** Any living organic character held inside a cage, prisoner pole, or other restraint fixture (`IsImprisoned` with an active cage/pole fixture), belonging to NPCs or (in `FreeClans` multiplayer) a rival player clan.
- **Approach & reactions:** Feeders path cleanly to the cage/pole's floor marker (`AtCage`). Because restrained captives can be awake, conscious victims periodically fire vanilla torture screams (`ScreamingTorture`) and limb-loss cries when limbs are severed.

---

## Feeding lifecycle

1. **Initiation:** Select one or more eligible Hivers, **hold right-click** on an eligible target, and click **Feed**.
   - In mixed-Hive squads, Playable Hivers filters **per character and per target type** — only selected characters whose Hive has the matching toggle (**Consume corpses** or **Feed on incapacitated**) enabled and who are eligible to feed receive the order.
2. **Approach:** Eligible feeders run to the target (within `15` world units on open ground, or to the cage/pole floor marker). If the destination is inaccessible, the order cancels cleanly.
3. **Active feeding:**
   - The feeder sheathes their drawn weapon, faces the target, breaks sneaking (see [Player controls](#player-controls)), and plays the humanoid eating animation (`cannibaleating`).
   - An overhead **Feeding** progress bar appears above the feeder, tracking progress toward whichever happens first: reaching `300 / 300` hunger or exhausting the target's edible tissue.
   - After a staggered initial delay (`0.25–3.0` game seconds) and at randomized intervals (`6–14` game seconds) thereafter, the feeder emits vanilla Fogman eating-sound emotes (`*crunch*`, `*munch*`, `*grind*`, `*crack*`, `*snap*`, `*gurgle*`, `*bite*`, `*squelch*`) unless unseen indoors.
   - Body parts are consumed incrementally via Meitou's biological `BeingEaten` simulation. Original biological limbs can be severed (when Kenshi dismemberment is not set to *Never*); **replaced robotic prosthetics are skipped** and left untouched. Unconscious, comatose, and dead targets stay completely silent — only awake targets (such as conscious restrained captives) emit torture screams or limb-loss cries.
4. **Bloodspatter buildup:** When feeding on a bleeding victim (`BleedRate > 0`), victim-coloured bloodspatter builds up on the feeder's **head (`100%`)**, **arms (`85%`)**, **chest (`55%`)**, and **stomach (`25%`)** (legs stay clean), reaching full coverage after **`80 HP`** of flesh consumed at `1.0×` buildup (~`5.7 s` against a 0-Toughness target).
   - Fresh wet spatter dries and darkens over **`180 s`** of game time, fades naturally over **`1,800 s`**, washes off in full rain or acid rain in **`120 s`** (indoors shelters you from rain), and washes off in **`12 s`** while wading or swimming in water (all scaled by **Feeding bloodspatter decay**).
   - Bloodspatter is **purely visual** — it never alters health or simulation hashes, and turning **Feeding bloodspatter** Off immediately restores native blood colour.
5. **Completion & interruptions:** Feeding stops cleanly whenever:
   - The feeder reaches full hunger (`300 / 300`, including food digesting in their stomach).
   - The target's edible tissue is exhausted (exhausted corpses are removed).
   - The target dies while **Consume corpses** is Off, recovers from unconsciousness on open ground, or is picked up/carried away.
   - You issue another manual order, the feeder enters combat, becomes incapacitated/imprisoned/carried, or the Hive's feeding toggle is turned Off.

---

## Hunger and nutrition

Playable Hivers ties hunger restoration strictly to **actual biological flesh removed** — there is no free-hunger exploit from biting already-mangled or prosthetic limbs.

### Exact formulas

All formulas below match the live simulation in `FogmenFeedTypes` and `FogmenFeedSystem`:

1. **Consumable flesh per organic body part:**

   ```text
   Consumable HP (part) = max(0, (Flesh - 1.1 * Stun) - (-MaxHp))
   ```

   *(Summed across all original biological parts; missing or robotic prosthetic limbs contribute `0 HP`.)*

2. **Tissue consumption rate (HP per game second):**

   ```text
   Eat Rate (HP/s) = 14 * (1 - 0.5 * clamp(Toughness * StatScale / 100, 0, 1)) * FeedingSpeed
   ```

   - At **`0` Toughness** and `1.0×` speed: **`14.0 HP/s`**.
   - At **`50` Toughness** and `1.0×` speed: **`10.5 HP/s`**.
   - At **`100` Toughness** and `1.0×` speed: **`7.0 HP/s`** (high Toughness halves bite speed).

3. **Hunger restored (on Kenshi's `0–300` displayed hunger bar):**

   ```text
   Hunger Restored (display) = FleshRemovedHp * 0.5 * FeedingEfficiency
   ```

   - At `1.0×` efficiency, **`1 HP` of flesh = `0.5` displayed hunger** (`0.005` on the internal `0–3.0` scale), so **`400 HP` of flesh restores `200` displayed hunger**, and **`600 HP` restores a full `300` hunger bar**.

### Worked numerical examples

Suppose a hungry Deadhive character at **`150 / 300`** hunger needs **`+150` displayed hunger** to reach full (`300 / 300`), feeding on a standard humanoid target (`StatScale = 1.0`) with at least `300 HP` of edible tissue remaining:

- **Default (`1.0×` Speed, `1.0×` Efficiency) vs. `0` Toughness bandit (`14.0 HP/s`):**
  - Flesh required: `150 / 0.5 = 300 HP`
  - Time to fill: `300 / 14.0 ≈ 21.4` game seconds.
- **Default (`1.0×` Speed, `1.0×` Efficiency) vs. `50` Toughness soldier (`10.5 HP/s`):**
  - Flesh required: `300 HP`
  - Time to fill: `300 / 10.5 ≈ 28.6` game seconds.
- **Default (`1.0×` Speed, `1.0×` Efficiency) vs. `100` Toughness veteran (`7.0 HP/s`):**
  - Flesh required: `300 HP`
  - Time to fill: `300 / 7.0 ≈ 42.9` game seconds.
- **Vanilla-pole pace (`0.15×` Speed, `1.0×` Efficiency) vs. `0` Toughness bandit (`2.1 HP/s`):**
  - Flesh required: `300 HP`
  - Time to fill: `300 / 2.1 ≈ 142.9` game seconds (~2.4 minutes).

### Speed vs. efficiency comparison table

*Assumptions: single feeder gaining `+150` displayed hunger (`150 → 300`) from a `0`-Toughness (`14 HP/s` base) vs. `50`-Toughness (`10.5 HP/s` base) organic target with `StatScale = 1.0` and sufficient remaining tissue.*

| Feeding Speed | Feeding Efficiency | Flesh Needed for `+150` Hunger | Time at `0` Toughness | Time at `50` Toughness | Gameplay Feel |
| --- | --- | --- | --- | --- | --- |
| `0.15×` | `1.0×` | `300 HP` | `142.9 s` | `190.5 s` | Vanilla prisoner-pole pace; risky in contested areas |
| `0.50×` | `1.0×` | `300 HP` | `42.9 s` | `57.1 s` | Deliberate battlefield scavenging |
| **`1.00×` (default)** | **`1.0×` (default)** | **`300 HP`** | **`21.4 s`** | **`28.6 s`** | Balanced default (~20–30 s per half-bar meal) |
| `1.00×` | `0.5×` | `600 HP` | `42.9 s` | `57.1 s` | Scarcity mode — bodies yield half as much nutrition |
| `1.00×` | `2.0×` | `150 HP` | `10.7 s` | `14.3 s` | High-yield meals — one body feeds more Hivers |
| `2.00×` | `1.0×` | `300 HP` | `10.7 s` | `14.3 s` | Rapid hit-and-run scavenging |

Notice that **Feeding speed** and **Feeding efficiency** are completely independent: raising **Speed** consumes flesh faster without changing total nutrition per corpse, while raising **Efficiency** extracts more hunger per HP of flesh without changing bite damage per second.

---

## Player controls

- **Manual only:** Feeding is initiated manually by holding right-click on an eligible target and choosing **Feed**. Playable Hivers does not add an automatic idle AI job that sends squadmates wandering off to eat bodies unprompted.
- **Feeder requirements:** A selected Hiver can start feeding only if they can eat (organic Hivers, or robotic Hivers with `hunger rate > 0` such as Playable Hivers' default robotic Queens — zero-hunger robots cannot feed), alive, conscious, **below `298 / 300` effective hunger** (current hunger plus food currently digesting in their stomach), not in combat, not imprisoned, not being carried, and not carrying someone. When every selected feeding-capable Hiver is free to act but already full (`≥ 298 / 300`), **Feed** still appears **greyed out** (`Unavailable`) so you can tell feeding is enabled and the target is valid.
- **Stealth break and automatic resume:**
  - Starting active feeding automatically turns **Sneak Off** so the eating animation plays visibly in plain sight.
  - When feeding ends, Playable Hivers **automatically restores Sneak** *only* if the feeder is not in combat, not fleeing, not incapacitated/imprisoned/carried, has no witnessed pending crime, was not detected within the last `30` ticks, and no awake non-allied NPC currently has line of sight.
- **Crime & retaliation rules:**
  - Biting a **living** victim triggers Meitou's native combat/retaliation consequences (`CombatSystem.ModBlow` and `DeathSite.Eaten` on kill) — applying faction relation losses, alerting the victim's nearby squadmates, and attributing unique kills properly.
  - Eating any **lawful target** (not a bandit, not from a lawless or already-hostile faction, no active bounty, and not wanted/pending crime) continuously maintains a pending **`Assault`** crime while you are feeding (even while wearing a disguise). Unwitnessed corpse feeding stays stealthy; booking police factions (such as UC, Holy Nation, and Shek) apply their native bounty/fine/arrest rules, while non-booking guards and witnesses with line of sight (such as Swampers, Tech Hunters, and Nomads) immediately flag the feeder as an aggressor/temporary enemy and raise the town alarm.
  - Feeding on **bandits, lawless factions, hostile war enemies, or wanted criminals** does not trigger an `Assault` crime.

---

## Settings and tradeoffs

All feeding settings apply **live midgame** (including to feeding sessions already in progress):

- **Per-Hive permissions** ([Per-Hive Settings](../settings/reference.md#per-hive-settings)):
  - **Consume corpses** and **Feed on incapacitated** can be toggled independently per Hive. Turning **Consume corpses** Off while keeping **Feed on incapacitated** On lets you feed on live prisoners/downed foes while stopping automatically the moment they die.
- **Global pacing & nutrition** ([Predatory Feeding Settings](../settings/reference.md#feeding)):
  - **Feeding speed** (`0.05–3.0×`, default `1.0×`) controls risk exposure while feeding in dangerous territory without altering how many Hivers one corpse can feed.
  - **Feeding efficiency** (`0.25–3.0×`, default `1.0×`) controls how far each defeated enemy stretches to feed a large Queen-led brood.
- **Visual bloodspatter** ([Predatory Feeding Settings](../settings/reference.md#feeding)):
  - **Feeding bloodspatter**, **Feeding bloodspatter buildup**, and **Feeding bloodspatter decay** tune the cosmetic blood-coating effect with zero gameplay penalty.

---

## Practical strategies

- **Fueling a Deadhive Queen in the Fog Islands:** Because a Deadhive Queen has a `3.0` hunger rate and births Drones for `50` hunger (`90` Soldier, `115` Prince/Queen), downed bandits and fallen enemies become your primary mobile food supply — feed your Queen directly after skirmishes so she can immediately birth reinforcements without carrying backpacks of dried meat.
- **Captive larder at a base:** Placing captured bandits on prisoner poles or in cages lets your Hivers walk up to the fixture and feed on demand using **Feed on incapacitated**. Remember that tough captives (`50+` Toughness) take longer to chew through, and conscious captives will scream during feeding.
- **Multi-feeder cleanup:** Select several hungry Deadhive Workers and hold right-click **Feed** on the same corpse — they will converge and split its remaining edible tissue until everyone tops out or the corpse vanishes.
- **Stealth scavenging:** You can sneak up to a battlefield corpse; your Hiver will break stealth while biting, and if nobody spots them before they finish, they will automatically drop back into Sneak when done. Avoid feeding on lawful faction corpses within guard sightlines to avoid `Assault` bounties.
- **Washing off bloodspatter:** Want a clean squad portrait after a feast? Wade through shallow water for ~`12` game seconds or stand outdoors in rain (~`120` game seconds).

---

## Troubleshooting and limitations

- **`Feed` verb does not appear on right-click:**
  - Confirm at least one selected Hiver belongs to a Hive with **Consume corpses** (for dead targets) or **Feed on incapacitated** (for living downed/caged targets) enabled.
  - Confirm the feeder is not a **zero-hunger robot** (`is robot = true` with `hunger rate <= 0`, such as when opting into **Use Unlocked Subraces robotic Queen** — Playable Hivers' default hunger-enabled robotic Queens with `hunger rate > 0` can feed normally).
  - Confirm the feeder is below `298 / 300` effective hunger (including stomach food still digesting) and is not in combat, carrying a body, or imprisoned.
  - Confirm the target is not a robot/Skeleton, not being carried, and (if alive) not a member of the player faction.
- **`Nothing edible remains on this body.` notice:** The target's original biological parts have already been degraded to `-MaxHp` (or the remaining limbs are robotic prosthetics).
- **Feeding stops early:** Any manual move/attack order, entering combat, target waking up on open ground, target being picked up, or turning the Hive's feeding toggle Off immediately halts feeding safely.
- **Save-game behavior:** Active feeding sessions and bloodspatter states persist deterministically across save/load (capped at `512` concurrent entries; stale/gone targets are pruned automatically on load).

## Related guides

- [Deadhive (Fogmen)](../races/deadhive-fogmen.md)
- [Deadhive Queen Scenario](../scenarios/deadhive-queen.md)
- [Settings Reference — Predatory Feeding](../settings/reference.md#feeding)
- [Hive Birth & Reproduction](./hive-birth.md)
