# Playable Hivers — behavioral specification

This document is the authoritative **BDD North Star** for `Playable Hivers`: observable behaviors drive implementation, verification gates, and higher-level `README.md` features.

## Overview & scope

`Playable Hivers` is a clean-room Meitou `apiVersion: 3` data + C# code mod (`PlayableHivers.mod` + `PlayableHivers.dll`) making Hive, Southern Hive, and Fogmen playable across separate race groups with organic Queens capable of giving birth into the player squad, Hive Buildings research, optional vendor blueprint rolls, optional `QueenRetexture.mod` visual borrowing, and the `OffspringHub` extension contract.

- **Explicit non-goals:** No bundling or loading of the original RE_Kenshi `QueenBirth.dll` / `QueenBirth.mod` or Workshop `QueenRetexture` files; no softlinking Workshop directories into `$KENSHI_PATH/mods`; no hard dependency on `Kenshi Kids` (child counterparts live in [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)).

---

## Behavioral specification

### `B-01` Nine playable Hiver races cloned at runtime

- **Given** `PlayableHivers.mod` is loaded,
- **When** `IModDataPhase.EditData` (`HiverRaceData.Populate`) runs before world boot,
- **Then** nine stub `RACE` records (`playable = true`) clone all fields in `StringComparer.Ordinal` order from clean `LoadOrder.BaseGame(install)` (fallback `context.Data`):
  - `33-PlayableHivers.mod` (`Hive Queen` ← `57335-Newwworld.mod`)
  - `34`–`37-PlayableHivers.mod` (`Southern Hive Worker Drone` / `Praetorian` / `Prince` / `Queen`)
  - `38`–`41-PlayableHivers.mod` (`Fog Worker Drone` / `Praetorian` / `Prince` / `Queen`)
- **Shared Hiver traits (`ApplyHiverTraits`):** All 9 races copy `weather immunity*` ints from `18960-gamedata.base` (acid/weather protection) and ensure `special food` contains `50567-rebirth.mod` (Foul Raw Meat) and `42243-rebirth.mod` (Raw Meat). All 3 Queens (`33`, `37`, `41`) set `is robot = false`, `speed min skill = 60`, and `speed max skill = 90`.
- **Guards:** Throws `InvalidOperationException` if base Hive Worker (`18960-gamedata.base`) or any source race record is missing.

### `B-02` Separate Hive, Southern Hive & Fogmen race groups

- **Given** `PlayableHivers.mod` merges race groups during data load,
- **When** character creation or race groups resolve,
- **Then**
  - `42901-rebirth.mod` (`Hive`, `Flags = 1` merge) appends `33` (`Hive Queen`) and removes `57770`/`57771`/`57772-Newwworld.mod`, `18915-small_changes_otto.mod`, `42031`/`42027-rebirth.mod`, and `1535109-Hiver_Expansion.mod` so western `Hive` never duplicates Southern/Fog forms.
  - `1533856-rebirth.mod` (`Southern Hive`, `Flags = 1` merge) removes vanilla NPC Southern races and appends `34`–`37`.
  - `44-PlayableHivers.mod` (`Fogmen`) holds `38`–`41`.

### `B-03` Playable starts & unlocked research

- **Given** the player opens New Game starts,
- **When** choosing `Exiled Queen`, `Exiled Troupe`, `Fogmen Queen`, or vanilla `The Hive Exile`,
- **Then**
  - **`Exiled Queen`** (`15`, `money = 0`, Hub): starts with `Hive Queen` (`13`) + `Worker Drone` (`12`); `force race` lists all 12 adult Hiver forms.
  - **`Exiled Troupe`** (`49`, `money = 0`, Hub): starts with `Worker Drone` (`12`) + `Praetorian` (`10`) + `Prince` (`11`); `force race` lists all 12 adult Hiver forms.
  - **`Fogmen Queen`** (`67`, `money = 0`, `force start pos = true` at `(-71560, -40153)` in the Fog Islands): starts with 1 `Fog Queen` (`64`, stats/attributes in the 10's via `62`), 1 `Fog Praetorian` (`65`, stats/attributes in the 30's via `63`), and 3 `Fog Worker Drones` (`22`, untouched base stats); `force race` lists the 4 playable Fogmen forms (`38`–`41`).
  - **`The Hive Exile`** (`1533657-rebirth.mod`, `Flags = 1` merge): appends the 9 PH adult races alongside vanilla western Hivers.
  - **Shared starter research (`HiveStartResearch`):** **All four** starts (`Exiled Queen`, `Exiled Troupe`, `Fogmen Queen`, and `The Hive Exile`) receive `_Default Start`, `Small House` (Storm House), and `Hive Buildings` (`47-PlayableHivers.mod`).

### `B-04` Hive Buildings research, costs & live vendor blueprints

- **Given** `Hive Buildings` (`47-PlayableHivers.mod`, `blueprint only = true`, `money = 1200`, `time = 6`, cost `2` Books) unlocks 6 hive structures (`40599-Newwworld.mod`, `96344-Dialogue.mod`, `40615`/`40618`/`40619-Newwworld.mod`, `62859-Newwworld.mod`),
- **When** constructing buildings or rolling vendor blueprint lists (`VendorBlueprintPatch` postfix on `VendorTables.Fetch`),
- **Then**
  - All 6 hive buildings cost `16` Building Materials (`StormHouseBuildMaterials`).
  - Static `Flags = 1` appends `47-PlayableHivers.mod` to 7 town/caravan vendor lists; when `Sell Hive Buildings blueprint` is **Off** (default), `VendorBlueprintPatch` strips `47-PlayableHivers.mod` on fetch; when **On**, it ensures the weighted entry is present for new or refreshed vendor rolls (existing inventories untouched).

### `B-05` Queen birth context menu

- **Given** a player holds right-click on a character,
- **When** `QueenBirthUi.Verbs` evaluates `ContextTarget` and `Selected`,
- **Then** the four birth verbs appear **only** if `Target.IsPlayer`, `Selected.Contains(Target.Id)`, and `Target.Appearance?.Race?.StringId` is one of `33`, `37`, or `41-PlayableHivers.mod`, displaying the live hunger costs from `HiveSettings` (clamped `0`–`300` for caste sliders and `10`–`100%` for Fogmen):
  - `Give birth: Drone (N)` — default Western/Southern `100` (`1.00` hunger); default Fog `33` (`33%`)
  - `Give birth: Praetorian (N)` — default Western/Southern `180` (`1.80` hunger); default Fog `59` (`33%`)
  - `Give birth: Prince (N)` — default Western/Southern `230` (`2.30` hunger); default Fog `76` (`33%`)
  - `Give birth: Queen (N)` — default Western/Southern `230` (`2.30` hunger); default Fog `76` (`33%`)
- **Design rule:** Verbs read `SettingsBridge` live on every right-click and always queue `QueenBirthCommand`; affordability checks happen in simulation (`BirthSystem`) rather than disabling menu rows.

### `B-06` Birth execution, hunger/squad guards & knockout timers

- **Given** `QueenBirthCommand` executes in serial `BirthSystem.Inputs`,
- **When** validating the Queen (`IsPlayer`, `!Dead`, `QueenProfile.IsQueen`), squad (`SquadId >= 0`), `Birth.Of`, and `medical.Hunger >= birth.HungerCost`,
- **Then**
  - Any failed guard or failed `PopulationSystem.SpawnIntoPlayerSquad` (`newborn.IsNone`) posts an explanatory message and **never deducts hunger or knocks out the Queen**.
  - On spawn at `(queenPos.X + 2, queenPos.Z)`:
    - Deducts `birth.HungerCost` from the Queen's `Medical.Hunger`.
    - If `Queen unconscious after birth` (default On) is On, knocks the Queen out for `10f` seconds (`TaskStart.Stand`, zero velocity).
    - Sets `newbornMedical.Hunger = 1.75f` (`175`).
    - Unless a registered `IOffspringProvider` sets `SuppressTimedNewbornKnockOut = true`, knocks the newborn out for `600f` seconds (`300f` for Fogmen) and preserves that timer for editor close.
    - Notifies all registered `INewbornBirthObserver`s (`NotifySpawned`) and queues the recruit editor.

### `B-07` Birth recruit editor handoff & post-close KO

- **Given** a birth succeeded and queued `(newborn, editorKo)` into `BirthEditorGate`,
- **When** `BirthEditorOpenPatch` (`PlayerInterface.DrawGameUi` postfix) sees `!CharacterEditor.EditorOpen` and `newborn` present in `Session.CurrentSnapshot.Characters`,
- **Then** it opens `OpenEditor(EditKind.Recruit, [newborn], CharacterId.None, false)`. When `CharacterEditorPanel.CloseEditor` runs, `BirthEditorClosePatch` queues `NewbornKnockOutCommand(character, seconds)` if `seconds > 0` so confirming the look re-applies timed newborn unconsciousness.

### `B-08` Optional `QueenRetexture.mod` visual borrow & cleanup

- **Given** Workshop `Southern Hive Queen and Fog Queen` (`QueenRetexture.mod`, Workshop `1737749536`) is checked at `IModDataPhase.EditData` (`1535101-QueenRetexture.mod` / `1535099-QueenRetexture.mod`),
- **When** `QueenRetextureAssets.EditData` runs,
- **Then**
  - **When present:** Always hides competing Queen races (`1535101`, `1535099`) by setting `playable = false` and removing them from every `RACE_GROUP` (`HideCompetingQueens`). When `Use alternate Queen meshes` is On (default; read from `meitou.user.json` at data phase, restart required), copies meshes/textures/heads onto Southern (`37`) and Fog (`41`) Queens; when Off, both keep Western Queen visuals.
  - **When absent:** Gracefully falls back to Western Hive Queen visuals for all three Queens, hides the `Compatibility` setting (`QueenRetextureAvailable = false`), and forces `UseAlternateQueenMeshes = false`.

### `B-09` Public `OffspringHub` & `IModDependents` cleanup

- **Given** a downstream mod (such as [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)) registers with `PlayableHiversMod.Offspring`,
- **When** resolving birth spawns or handling `IModDependents.DependentFailed(modId)`,
- **Then** the first non-null `IOffspringProvider.TryOverrideCharacterId` overrides the spawned `CHARACTER` record and optionally suppresses timed KO (`SuppressTimedNewbornKnockOut`), all registered `INewbornBirthObserver.OnNewbornSpawned` listeners fire before editor queueing, and `DependentFailed` cleanly unregisters that `ownerModId` so PH reverts to adult births.

### `B-10` Hiver racial dialogue recognition & Western Hive trade toggle

- **Given** a player character belongs to `Southern Hive` (`34`–`37-PlayableHivers.mod`) or `Fogmen` (`38`–`41-PlayableHivers.mod`), including their Queens (`37`, `41`),
- **When** NPC dialogues expand `/RACENAME/` (`43338-rebirth.mod`) or `/RACENAMEHIVE/` (`47132-Dialogue.mod`), or when talking to Western Hive shopkeepers (`43329`/`43349-rebirth.mod`) and Western Hive robotics shopkeepers (`96223`/`96266-__Southern hive.mod`),
- **Then**
  - `/RACENAME/` (`43342-rebirth.mod`) resolves to `Hive` (never falling through to `63151-rebirth.mod` `Human`), and `/RACENAMEHIVE/` (`47135-Dialogue.mod`) resolves to `Hiveless` / `no-hive`.
  - **When `Western Hivers trade with Southern Hivers & Fogmen` is Off (default):** Custom `DialogueCondition` `400000` (`HiveDialogueConditions.WesternHiveRejectsOtherHivesCode`) passes on `51`–`54-PlayableHivers.mod`, so Western Hive shopkeepers and robotics shopkeepers reject Southern Hivers and Fogmen (including Queens) as Hiveless without opening trade.
  - **When `Western Hivers trade with Southern Hivers & Fogmen` is On (live midgame):** Condition `400000` fails on `51`–`54-PlayableHivers.mod`, so Western Hive shopkeepers and robotics shopkeepers trade normally with Southern Hivers and Fogmen while addressing them as `Hive`.
  - **Western Hive invariance:** Western Hive characters (including `33-PlayableHivers.mod` Western Hive Queen) remain in `42901-rebirth.mod` (`Hive`) and continue to be rejected by Western Hive shopkeepers regardless of this toggle.

### `B-11` Fogmen-only live acid immunity toggle

- **Given** `HiverRaceData.ApplyHiverTraits` copies `weather immunity0 = 2` (`WeatherAffecting.Acid`) onto all port-owned Hiver races,
- **When** `WeatherSystem.SlowWorld` checks `RaceData.ImmuneTo(WeatherAffecting.Acid)` for acid rain, acid water, or acid ground,
- **Then**
  - **When `Fogmen acid immunity` is On (default):** Playable Fogmen (`38`–`41-PlayableHivers.mod` and any registered Fogman child races) remain immune to acid.
  - **When `Fogmen acid immunity` is Off (live midgame):** `FogmenAcidImmunityPatch` overrides `ImmuneTo(WeatherAffecting.Acid)` to `false` for playable Fogmen only, so they take vanilla acid damage across new games and existing saves without restart.
  - **Invariance:** Western Hivers, Southern Hivers, and non-acid weather immunities (`DustStorm`, `Burning`, `Gas`, `Rain`) are never altered.

### `B-12` Race-specific Fogmen attack-on-sight hostility

- **Given** `Fogmen attacked on sight` is evaluated live per character in `AggroSystem` (`RegardsEnemy`, `TakenAsEnemy`, and `LookCensus.HasEnemy`),
- **When** an NPC looker spots a player-faction playable Fogman,
- **Then**
  - **When Off (default):** Normal Kenshi faction relations apply with no extra hostility.
  - **When On (live midgame):** Eligible NPC factions attack individual player Fogmen on sight **regardless of faction alliance** (exempting only Deadhive / NPC Fogmen, animals, hired player contracts, and non-combatant slaves/imprisoned/diplomats), without mutating `FactionRelations` or marking non-Fogman squadmates in a mixed squad hostile.
  - **Toggle Off mid-campaign:** Stops new race-triggered aggression immediately without aborting active combat or undoing crimes/reputation damage already incurred.

### `B-13` Fogmen predatory feeding (corpses, incapacitated & restrained)

- **Given** a selected living, conscious, free player Fogman (`38`–`41-PlayableHivers.mod` or registered Fogman race) holds right-click on an eligible non-robot target,
- **When** `FogmenFeedUi` queues `FogmenFeedCommand` and `FogmenFeedSystem` runs (`TaskType` `400002`),
- **Then**
  - **`Consume corpses` (default On):** Enables `Feed` on eligible non-robot corpses for **all** eligible selected playable Fogmen concurrently.
  - **`Feed on incapacitated` (default On):** Enables `Feed` on eligible non-robot living unconscious or caged/restrained victims (excluding living player-faction squadmates).
  - **Crime & stealth:** Feeding breaks sneaking (`CharacterOrders.Sneak`) while actively eating so the `"eat"` animation plays visibly in plain sight, and automatically re-enables stealth once feeding ends provided the Fogman is neither exposed to an awake non-allied observer nor engaged in combat. Eating any non-criminal, non-bandit body (corpse or living victim) continuously flags pending `CrimeCode.Assault` so witnesses in view report/book the crime, while bandit/lawless/bounty/active-criminal bodies can be consumed freely.
  - **Execution:** Approaches target (or cage floor marker), sheathes weapon, plays native `"eat"` (`cannibaleating`) clip, shows the overhead `Feeding` `ModTaskBar`, fires periodic eating/screaming barks, and degrades real body parts incrementally via `MedicalState.BeingEaten` (including dismemberment and death) while preserving `KoTimer` and `PlayingDead` so feeding never wakes up unconscious victims.
  - **Nutrition & anti-exploit:** Restores feeder `Medical.Hunger` strictly from positive `HealthPart.Flesh` removed (`BaseHungerPerHp * FogmenFeedingEfficiency`, clamped at `MedicalState.MaxHunger = 3.0f`), so partial meals count and reloading or re-feeding never grants unlimited nutrition. Removes exhausted corpses on depletion.
  - **Interruption safety:** Stops cleanly and clears `ActionClip` + owned `ModTaskBar` if the feeder is full, interrupted by player orders/combat, incapacitated, or if the target wakes up, escapes, is carried, or the matching live toggle is turned Off. Persists active sessions deterministically via `IStateHashed` and versioned `IModSaveData` (`'PHF1'`).

### `B-14` Optional NPC Fogman (Deadhive) recognition

- **Given** `NPC Fogmen recognize player Fogmen` (default Off) is evaluated live per character,
- **When** Deadhive (`18893-rebirth.mod`) or vanilla NPC Fogmen (`42027`, `42031`, `18915`) sense, target, kidnap, or scavenge near a mixed player squad,
- **Then**
  - **When On:** NPC Fogmen spare player-faction playable Fogmen in `AggroSystem` (both `Enemies` and `EnemiesAndNeutrals`), `ICombatEngageFilter`, `KidnapSystem.IsVictim`, and `CaptiveSystem.BodyToEat` unless the Fogman provokes them (`MemoryTag.TempEnemy` / active fight), and `PointerView.Hostile` shows non-hostile/Talk interaction for Fogman speakers.
  - **Mixed-squad & faction invariance:** Deadhive-to-player `FactionRelations` remains `-100`, and Human/Shek/Western-Hive/Southern-Hive squadmates remain hostile/kidnappable targets to Deadhive.

### `B-15` Fogman-speaker-only FCS dialogue recruitment

- **Given** `61-PlayableHivers.mod` (`Fogman recruit talk`) attaches to vanilla `DialoguePackage 42043-rebirth.mod` (`fogman`) via `Flags = 1` merge using Kenshi's vanilla `/WREE/!` word swap (`42048-rebirth.mod`) with zero invented prose,
- **When** a player character talks to an eligible non-unique NPC Fogman (`41587`, `42035`, `42028`),
- **Then**
  - Custom `DialogueCondition` `400001` (`HiveDialogueConditions.FogmanSpeakerRecruitmentCode`) checks **`check.Subject` alone** (never squad-wide): passes only when `Allow Fogman recruitment` is On and the initiating speaker is a playable **Fog Prince or Fog Queen** (or any playable Fogman caste when `Any Fogman caste can recruit` is On).
  - Non-Fogman speakers never receive recruitment dialogue even when a Fogman is in their squad.
  - Wild NPC Fogmen remain hostile unless `NPC Fogmen recognize player Fogmen` is On (while caged/imprisoned NPC Fogmen remain talkable when `Allow Fogman recruitment` is On alone).
  - `FogmenOfferScreamMirrorPatch` mirrors the NPC's exact rolled `/WREE/!` scream onto line `58` as `<scream> (recruit)` alongside a `...` leave choice; choosing `<scream> (recruit)` fires line `59` (`/WREE/!`) with native `DA_JOIN_SQUAD_WITH_EDIT` (action `3`), transferring the NPC into the player's squad, race-swapping them from their vanilla NPC Fogman race (`42027` / `42031` / `18915`) to the matching Playable Fogman race (`38` / `39` / `40-PlayableHivers.mod`, preserving stats, health, and gear) via `FogmenRecruitRaceSwapPatch`, and opening the recruit editor.

---

## Settings & defaults

| SubGroup | Setting Label | Property | Type | Default | Visibility / Scope |
| --- | --- | --- | --- | --- | --- |
| `Blueprints` | `Sell Hive Buildings blueprint` | `SellHiveBuildingBlueprints` | `bool` | `false` | Always visible; live midgame (`VendorTables.Fetch`) |
| `Birth` | `Queen unconscious after birth` | `QueenUnconsciousAfterBirth` | `bool` | `true` | Always visible; live midgame |
| `Birth` | `Drone birth hunger cost` | `DroneBirthHungerCost` | `int` (`0`–`300`, step `5`) | `100` | Always visible; live midgame (menu + next birth) |
| `Birth` | `Praetorian birth hunger cost` | `PraetorianBirthHungerCost` | `int` (`0`–`300`, step `5`) | `180` | Always visible; live midgame (menu + next birth) |
| `Birth` | `Prince birth hunger cost` | `PrinceBirthHungerCost` | `int` (`0`–`300`, step `5`) | `230` | Always visible; live midgame (menu + next birth) |
| `Birth` | `Queen birth hunger cost` | `QueenBirthHungerCost` | `int` (`0`–`300`, step `5`) | `230` | Always visible; live midgame (menu + next birth) |
| `Fogmen` | `Fogmen birth cost (%)` | `FogmenBirthCostPercent` | `int` (`10`–`100`, step `1`) | `33` | Always visible; live midgame (menu + next birth) |
| `Fogmen` | `Fogmen attacked on sight` | `FogmenAttackedOnSight` | `bool` | `false` | Always visible; live midgame (per-character `AggroSystem`) |
| `Fogmen` | `Consume corpses` | `FogmenConsumeCorpses` | `bool` | `true` | Always visible; live midgame (`FogmenFeedUi` / `FogmenFeedSystem`) |
| `Fogmen` | `Feed on incapacitated` | `FogmenFeedOnIncapacitated` | `bool` | `true` | Always visible; live midgame (`FogmenFeedUi` / `FogmenFeedSystem`) |
| `Fogmen` | `Feeding efficiency` | `FogmenFeedingEfficiency` | `float` (`0.25`–`3.0`, step `0.25`) | `1.0` | Always visible; live midgame (`FogmenFeedSystem`) |
| `Fogmen` | `Fogmen acid immunity` | `FogmenAcidImmunity` | `bool` | `true` | Always visible; live midgame (`RaceData.ImmuneTo`) |
| `Fogmen` | `NPC Fogmen recognize player Fogmen` | `NpcFogmenRecognizePlayerFogmen` | `bool` | `false` | Always visible; live midgame (`AggroSystem` / `ICombatEngageFilter` / `KidnapSystem` / `CaptiveSystem`) |
| `Fogmen` | `Allow Fogman recruitment` | `AllowFogmanRecruitment` | `bool` | `false` | Always visible; live midgame (`DialogueCondition` `400001`) |
| `Fogmen` | `Any Fogman caste can recruit` | `AnyFogmanCanRecruit` | `bool` | `false` | Visible when `Allow Fogman recruitment` is On; live midgame |
| `Dialogue` | `Western Hivers trade with Southern Hivers & Fogmen` | `WesternHiversTradeWithOtherHives` | `bool` | `false` | Always visible; live midgame (`DialogueCondition` `400000`) |
| `Compatibility` | `Use alternate Queen meshes` | `UseAlternateQueenMeshes` | `bool` | `true` (`false` if absent) | Visible when `QueenRetexture.mod` loaded; requires restart |

---

## Verification matrix

| Behavior ID | Data / Static Gate | Determinism Gate | Playtest / Save Gate |
| --- | --- | --- | --- |
| `B-01`–`B-03` | `--data-check`, `--list-starts`, `FogmenQueenStartTests` | `meitou-tools mod-check` | `Hive`/`Southern Hive`/`Fogmen` groups separate; `Exiled Queen`, `Exiled Troupe`, `Fogmen Queen`, `The Hive Exile` start squads, locations & research |
| `B-04` | `--data-check` | `mod-check` | Building Material cost `16`; `Sell Hive Buildings blueprint` Off vs On vendor roll |
| `B-05`–`B-07` | — | `mod-check` | Queen birth menu on selected PH Queen only; all 4 castes + Fog `1/3×` cost; failed hunger/squad safety; Queen `10s` KO toggle; `600s`/`300s` newborn KO + recruit editor open/close |
| `B-08` | `--data-check`, `--list-starts` | — | With `QueenRetexture.mod`: alternate meshes On vs Western fallback Off & hidden competing races; without `QueenRetexture.mod`: clean Western fallback |
| `B-09` | — | `mod-check` | `MEITOU_PLAYABLE_HIVERS_DEBUG=1` trace check; optional Patch integration via `OffspringHub` |
| `B-10` | `--data-check`, `HiveDialogueRecognitionTests` | `mod-check` | Southern/Fog Hivers (including Queens) addressed as `Hive` (never `Human`); Western Hive general & robotics shopkeepers reject when Off and trade live when On |
| `B-11` | `FogmenAcidImmunityTests` | `mod-check` | Acid rain/water/ground hurts playable Fogmen only when Off; Western/Southern Hivers unaffected; live toggle midgame |
| `B-12` | `FogmenHostilityAndRecognitionTests` | `mod-check` | NPCs attack individual Fogmen regardless of alliance (exempting Deadhive/animals/contracts) without flipping relations or aggroing non-Fogman squadmates; live toggle Off stops new hostility |
| `B-13` | `FogmenFeedingTests` | `mod-check` | Hold right-click `Feed` on corpses/incapacitated/caged; `eat` clip + `Feeding` overhead bar; incremental limb damage → hunger; save/load preserves depletion; interruption safety |
| `B-14`–`B-15` | `--data-check`, `FogmenHostilityAndRecognitionTests`, `FogmenRecruitmentDialogueTests` | `mod-check` | Deadhive spares recognized player Fogmen (not Human squadmates) while staying `-100`; Fog Prince/Queen (or any Fogman caste when enabled) gets mirrored `<scream> (recruit)` + recruit editor join; non-Fogman speakers never qualify |

---

## Mod-page feature derivation

| Behavior IDs | Distilled `README.md` Feature |
| --- | --- |
| `B-01`, `B-02` | Playable `Hive`, `Southern Hive`, and `Fogmen` across separate race groups with matching castes and organic Queens. |
| `B-03`, `B-04` | `Exiled Queen`, `Exiled Troupe`, `Fogmen Queen` (Fog Islands), and `The Hive Exile` starts plus `Hive Buildings` research (`16` Building Materials) and optional vendor blueprints. |
| `B-08` | Optional Workshop `QueenRetexture.mod` compatibility for Southern/Fog Queen visuals (clean Western fallback when absent). |
| `B-05`, `B-06`, `B-07` | Hold right-click Queen births (Drone, Praetorian, Prince, Queen) with caste/Fog hunger scaling, recruit editor, and optional Queen KO. |
| `B-01`, `B-11` | Meat diets (`Raw Meat` / `Foul Raw Meat`) and Hive Worker weather/acid immunities across port-owned Hiver races, with a live Fogmen-only acid immunity toggle. |
| `B-09` | `OffspringHub` extension hook supporting optional [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch). |
| `B-10` | Fixes `/RACENAME/` & `/RACENAMEHIVE/` recognition so Southern Hivers and Fogmen (including Queens) are recognized as `Hive` instead of `Human`, with a live Mods-page toggle controlling whether Western Hive shops trade with them. |
| `B-12`, `B-13`, `B-14`, `B-15` | Configurable live **Fogmen** gameplay options: predatory feeding on corpses and incapacitated/restrained victims (with native eating animation, overhead progress bar, real body degradation, and efficiency scaling), optional race-specific Fogmen attack-on-sight, optional NPC Deadhive recognition, and Fogman-speaker-only dialogue recruitment using vanilla Fogman screams. |
