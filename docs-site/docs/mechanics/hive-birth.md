---
title: Hive Birth & Reproduction
description: How player Queen birthing works in Playable Hivers — context menu, birth modal, hunger costs, cooldowns, recovery KO, and recruit editor handoff.
---

<div className="screenshot-row">

![Queen birth picker modal](../_assets/screenshots/ph_birth_menu.webp)

![Deadhive Queen birth picker modal](../_assets/screenshots/ph_deadhive_birthing.webp)

</div>

Player Queens can expand your Hive directly into your squad without recruiting outsiders from bars. Both default robotic Queens (`is robot = true`, `hunger rate = 3.0` when **Races → Organic Queens** is Off) and organic Queens (**Organic Queens = On**) can give birth — however, zero-hunger robotic Queens (for example if **Compatibility — Unlocked Subraces → Use Unlocked Subraces robotic Queen** is opted in) cannot eat to replenish non-zero birth hunger costs. All birthing rules below apply to standalone Playable Hivers' three native Queens (**Hive Queen**, **Southern Hive Queen**, and **Deadhive Queen**).

## How to give birth

1. Make sure **Birth → Allow Queen births** is **On** (default).
2. **Select** a living, **conscious** player-faction Queen in your squad (unconscious Queens do not show **Give birth** in the context menu).
3. **Hold right-click** directly on that Queen and select **Give birth**.
4. The **Give birth** modal opens, automatically pausing the game in single-player (in multiplayer, time keeps running while you choose).
5. Inspect the header and caste cards:
   - **Header:** Shows the Queen's live portrait, name, current hunger bar (`current / 300`), and any remaining cooldown timer (or unconscious warning if she falls unconscious while the modal is open).
   - **Caste cards:** Lists each enabled caste with a character portrait preview, its live hunger cost, and either your Queen's hunger remaining **After birth** (in green) or how much more hunger you need (in red).
   - *(In Experimental Multiplayer, portraits in the Queen birth picker may not appear or may not be correct due to an upstream Meitou Client issue — see [Known Issues & Limitations](../help/known-limitations.md#known-issues).)*
6. Click **one** caste card to select it, then click **Give birth** to confirm (confirm stays disabled if the Queen is unconscious, on cooldown, or lacks hunger — or click **Cancel**, **X**, or **Escape** to close without spending hunger).

:::tip Mixed squads & multiple Queens
The **Give birth** menu verb only appears when the Queen you hold right-click on is currently part of your active selection. If you select a group containing a Queen, holding right-click on that Queen opens her birth modal.
:::

## Native offspring castes & default hunger costs

| Caste | Western & Southern Hive Default Cost | Deadhive Default Cost | Visibility Requirement |
| --- | --- | --- | --- |
| **Drone** (Worker Drone) | `100` | `50` | Always listed when **Allow Queen births** is On |
| **Soldier Drone** | `180` | `90` | Always listed when **Allow Queen births** is On |
| **Prince** | `230` | `115` | Always listed when **Allow Queen births** is On |
| **Queen** | `230` | `115` | Listed when **Allow Queen offspring** is On (default) |

All hunger costs are configurable per Hive from `0` to `300` (step `5`) and apply live to both the birth modal and the next birth.

*(If an optional compatibility mod adds a giant **Praetorian** caste to that Queen's lineage, a fifth **Praetorian** card appears automatically above **Queen** when **Queen Praetorian births** is On — see [Compatibility](../compatibility/overview.md).)*

## Birth lifecycle & recovery

When you confirm a birth, the game checks all requirements before spending any hunger:

1. **Validation guards:** Checks that birthing is enabled, the Queen is alive, conscious, and in a player squad, her cooldown has expired, her hunger meets or exceeds the caste cost, and the squad/faction/terrain can accept a new character.
   - If **any** guard fails (for example, your squad or faction is at its member cap), Playable Hivers posts an explanatory message and **never** deducts hunger, triggers a cooldown, or knocks out the Queen.
2. **Spawn & hunger deduction:**
   - The newborn spawns beside the Queen (`X + 2` world units) in the same squad.
   - The caste's hunger cost is deducted from the Queen's hunger bar.
   - The Queen's birth timestamp is recorded for cooldown tracking (persisted in saves).
   - The newborn starts with hunger set to **Newborn starting hunger** (`50`–`300`, default **`175`**).
3. **Queen recovery knockout:**
   - If **Queen unconscious after birth** is **On** (default **Off**), the Queen is knocked out for **Queen recovery duration (s)** (`1`–`300 s`, default **`10 s`**). When **Off**, Playable Hivers does not apply a birth recovery knockout (though the Queen can still fall unconscious from Kenshi's native malnutrition/starvation if birth hunger spending drops her hunger too low).
4. **Character Editor handoff & newborn recovery:**
   - The **Character Editor** opens automatically on the newborn so you can customize their name and body sliders.
   - While the editor is open, the newborn stands cleanly on the editor platform even though they are recovering from birth.
   - When you close the Character Editor, if **Newborn unconscious after birth** is **On** (default), Playable Hivers re-applies that Hive's **Newborn recovery duration (s)** (default **`600 s`** for Western/Southern Hives, **`300 s`** for Deadhive; `0`–`1800 s`).

## Cooldowns & food logistics

- **Birth cooldown (hours):** Defaults to **`0`** (no cooldown) and can be raised up to **`72` in-game hours** live. Cooldowns are tracked individually per Queen and persist cleanly across save/load.
- **Feeding the Queen:** Because native Queens have a **`3.0` hunger rate** and births draw directly from the `0–300` hunger pool, keep food in a nearby food barrel or backpack before birthing high-cost castes (`230` hunger leaves a `300`-hunger Queen at `70`, dangerously close to malnourishment if no food is nearby).

## Settings & related guides

- Full defaults, ranges, and scopes: [Birth Settings](../settings/reference.md#birth) and [Per-Hive Settings](../settings/reference.md#per-hive-settings).
- Play a Queen-led start: [Deadhive Queen](../scenarios/deadhive-queen.md) or [Exiled Queen](../scenarios/exiled-queen-and-troupe.md#exiled-queen).
- Downstream offspring extensions: Playable Hivers exposes a public `OffspringHub` hook used by optional companion mods such as the [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch) (when installed, birth modal previews and spawns automatically adapt to child offspring).
