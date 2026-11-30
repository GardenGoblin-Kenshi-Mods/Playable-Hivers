# Playable Hivers — behavioral specification

This document is the authoritative **BDD North Star** for `Playable Hivers`: observable behaviors drive implementation, verification gates, and higher-level `README.md` features.

## Overview & scope

`Playable Hivers` is a clean-room Meitou `apiVersion: 3` data + C# code mod (`PlayableHivers.mod` + `PlayableHivers.dll`) making Hive, Southern Hive, and Deadhive playable across separate race groups with organic Queens capable of giving birth into the player squad, Hive Buildings research, optional vendor blueprint rolls, load-order-independent compatibility with popular Hiver Workshop mods (`QueenRetexture.mod`, `Playable Races Unlocked`, `Unlocked Subraces`, `Hives Expanded`, and `Hive Prosthetics`), and the `OffspringHub` extension contract.

- **Explicit non-goals:** No bundling or loading of the original RE_Kenshi `QueenBirth.dll` / `QueenBirth.mod` or third-party Workshop mod files; no softlinking Workshop directories into `$KENSHI_PATH/mods`; no hard dependency on `Kenshi Kids` (child counterparts live in [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)).

---

## Behavioral specification

### `B-01` Nine playable Hiver races cloned at runtime

- **Given** `PlayableHivers.mod` is loaded,
- **When** `IModDataPhase.EditData` (`HiverRaceData.Populate`) runs before world boot,
- **Then** nine stub `RACE` records (`playable = true`) clone all fields in `StringComparer.Ordinal` order from clean `LoadOrder.BaseGame(install)` (fallback `context.Data`):
  - `33-PlayableHivers.mod` (`Hive Queen` ← `57335-Newwworld.mod`)
  - `34`–`37-PlayableHivers.mod` (`Southern Hive Worker Drone` / `Southern Hive Soldier Drone` / `Southern Hive Prince` / `Southern Hive Queen`)
  - `38`–`41-PlayableHivers.mod` (`Deadhive Worker` / `Deadhive Soldier` / `Deadhive Prince` / `Deadhive Queen`)
- **Shared Hiver traits (`ApplyHiverTraits`):** All 9 races copy `weather immunity*` ints from `18960-gamedata.base` (acid/weather protection) and include `96153-rebirth.mod` (`Heal my legs when crippled`, `(4, 100, 0)`) broadly for parity with vanilla Western Hivers and Southern Prince. When `Playable Hiver raw meat diet` is On (default; read from `meitou.user.json` at data phase, restart required), all 9 races include `50567-rebirth.mod` (Foul Raw Meat) and `42243-rebirth.mod` (Raw Meat) in `special food`; when Off, both are removed across all 9 races. All 3 Queens (`33`, `37`, `41`) set `is robot = false`, `speed min skill = 60`, and `speed max skill = 90`.
- **Guards:** Throws `InvalidOperationException` if base Hive Worker (`18960-gamedata.base`) or any source race record is missing.

### `B-02` Separate Hive, Southern Hive & Deadhive race groups

- **Given** `PlayableHivers.mod` merges race groups during data load,
- **When** character creation or race groups resolve,
- **Then**
  - `42901-rebirth.mod` (`Hive`, `Flags = 1` merge) appends `33` (`Hive Queen`) while preserving external NPC race-group membership (`57335`, `1535109`) so all 364 vanilla `DC_IS_SAME_RACE_AS_ME` checks stay intact; competing/NPC IDs are hidden exclusively from character creation (`B-17`).
  - `1533856-rebirth.mod` (`Southern Hive`, `Flags = 1` merge) appends `34`–`37` while preserving vanilla NPC Southern Hivers (`57770`–`57772`) in the group for NPC dialogue/faction checks.
  - `44-PlayableHivers.mod` (`Deadhive`) holds `38`–`41` (plus `70` `Deadhive Praetorian` when `Hives Expanded` is loaded).

### `B-03` Playable starts & unlocked research

- **Given** the player opens New Game starts,
- **When** choosing `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen`, or vanilla `The Hive Exile`,
- **Then**
  - **`Exiled Queen`** (`15`, `money = 0`, Hub): starts with `Hive Queen` (`13`) + `Worker Drone` (`12`); `force race` lists all 12 adult Hiver forms (plus cloned `Hives Expanded` Praetorians when present).
  - **`Exiled Troupe`** (`49`, `money = 0`, Hub): starts with `Worker Drone` (`12`) + `Soldier Drone` (`10`) + `Prince` (`11`); `force race` lists all 12 adult Hiver forms (plus cloned Praetorians when present).
  - **`Deadhive Queen`** (`67`, `money = 0`, `force start pos = true` at `(-71560, -40153)` in the Fog Islands): starts with 1 `Deadhive Queen` (`64`, stats/attributes in the 10's via `62`), 1 `Deadhive Soldier` (`65`, stats/attributes in the 30's via `63`), and 3 `Deadhive Workers` (`22`, untouched base stats); `force race` lists the 4 playable Deadhive forms (`38`–`41`, plus `70` `Deadhive Praetorian` when `Hives Expanded` is present).
  - **`The Hive Exile`** (`1533657-rebirth.mod`, `Flags = 1` merge): appends the 9 PH adult races (plus cloned Praetorians when present) alongside vanilla western Hivers.
  - **Shared starter research (`HiveStartResearch`):** **All four** starts (`Exiled Queen`, `Exiled Troupe`, `Deadhive Queen`, and `The Hive Exile`) receive `_Default Start`, `Small House` (Storm House), and — when `Starter Hive Buildings research` is On (default, live on New Game via `StarterHiveResearchPatch` postfix on `ResearchGate.StartResearch`) — `Hive Buildings` (`47-PlayableHivers.mod`).
  - **Live creation & start visibility (`HiveCreationAndStartsPatch`):**
    - **`Playable Queens` (default On, live):** When Off, `PlayableQueensRaceFilterPatch` removes `33`, `37`, and `41-PlayableHivers.mod` from `PlayableRaces.Of` (all race groups and `force race` lists) and `HiveStartsFilterPatch` + `FrontendScreensRefreshStartsPatch` hide `Exiled Queen` (`15`) and `Deadhive Queen` (`67`) from New Game starts without affecting existing Queens or birth actions in saves, and without leaking any competing Workshop Queen IDs (`57335`, `1535114`, `1535101`, `1535099`).
    - **`Enable custom Hive starts` (default On, live):** When Off, hides `Exiled Queen` (`15`), `Exiled Troupe` (`49`), and `Deadhive Queen` (`67`) from New Game starts while preserving vanilla `The Hive Exile`.

### `B-04` Hive Buildings research, costs & live vendor blueprints

- **Given** `Hive Buildings` (`47-PlayableHivers.mod`, `blueprint only = true`, `money = 1200`, `time = 6`, cost `2` Books) unlocks 6 hive structures (`40599-Newwworld.mod`, `96344-Dialogue.mod`, `40615`/`40618`/`40619-Newwworld.mod`, `62859-Newwworld.mod`),
- **When** constructing buildings or rolling vendor blueprint lists (`VendorBlueprintPatch` postfix on `VendorTables.Fetch`),
- **Then**
  - All 6 hive buildings cost `16` Building Materials (`StormHouseBuildMaterials`).
  - Static `Flags = 1` appends `47-PlayableHivers.mod` to 7 town/caravan vendor lists; when `Sell Hive Buildings blueprint` is **Off** (default), `VendorBlueprintPatch` strips `47-PlayableHivers.mod` on fetch; when **On**, it writes the entry scaled by `Hive Buildings blueprint weight` (`0.25`–`5.0×`, default `1.0×`, floor `1`) for new or refreshed vendor rolls (existing inventories untouched).

### `B-05` Queen birth context menu

- **Given** a player holds right-click on a character,
- **When** `QueenBirthUi.Verbs` evaluates `ContextTarget` and `Selected`,
- **Then** birth verbs appear **only** if `Allow Queen births` is On (default), `Target.IsPlayer`, `Selected.Contains(Target.Id)`, and `Target.Appearance?.Race?.StringId` is one of `33`, `37`, or `41-PlayableHivers.mod`, displaying the live hunger costs from `HiveSettings` (clamped `0`–`300` for caste sliders and `10`–`100%` for Deadhive):
  - `Give birth: Drone (N)` — default Western/Southern `100` (`1.00` hunger); default Deadhive `33` (`33%`)
  - `Give birth: Soldier Drone (N)` — default Western/Southern `180` (`1.80` hunger); default Deadhive `59` (`33%`)
  - `Give birth: Prince (N)` — default Western/Southern `230` (`2.30` hunger); default Deadhive `76` (`33%`)
  - `Give birth: Queen (N)` — shown only when `Allow Queen offspring` is On (default); default Western/Southern `230` (`2.30` hunger); default Deadhive `76` (`33%`)
  - `Give birth: Praetorian (N)` — shown only when `Hives Expanded` is loaded and `Queen Praetorian births` is On (default); default Western/Southern `230` (`2.30` hunger); default Deadhive `76` (`33%`)
- **Design rule:** Verbs read `SettingsBridge` live on every right-click and always queue `QueenBirthCommand`; affordability and cooldown checks happen in simulation (`BirthSystem`) rather than disabling menu rows.

### `B-06` Birth execution, hunger/squad/cooldown guards & knockout timers

- **Given** `QueenBirthCommand` executes in serial `BirthSystem.Inputs`,
- **When** validating `Allow Queen births`, `Allow Queen offspring` (for `BirthKind.Queen`), `Allow Hives Expanded Praetorian births` (for `BirthKind.GiantPraetorian`), the Queen (`IsPlayer`, `!Dead`, `QueenProfile.IsQueen`), squad (`SquadId >= 0`), `Birth.Of`, per-Queen `Birth cooldown (hours)` (`world.GameHours`, persisted via `IStateHashed` + `IModSaveData` `'PHB1'`), and `medical.Hunger >= birth.HungerCost`,
- **Then**
  - Any failed guard or failed `PopulationSystem.SpawnIntoPlayerSquad` (`newborn.IsNone`) posts an explanatory message and **never deducts hunger, updates cooldown, or knocks out the Queen**.
  - On spawn at `(queenPos.X + 2, queenPos.Z)`:
    - Deducts `birth.HungerCost` from the Queen's `Medical.Hunger` and records `world.GameHours` for cooldown tracking.
    - If `Queen unconscious after birth` (default On) is On, knocks the Queen out for `Queen recovery duration (s)` (`1`–`300 s`, default `10 s`, `TaskStart.Stand`, zero velocity).
    - Sets `newbornMedical.Hunger = NewbornStartingHunger / 100f` (`50`–`300`, default `175` = `1.75f`).
    - Unless `Newborn unconscious after birth` is Off, duration is `0`, or a registered `IOffspringProvider` sets `SuppressTimedNewbornKnockOut = true`, knocks the newborn out for `Newborn recovery duration (s)` (default `600 s`) or `Deadhive newborn recovery duration (s)` (default `300 s`) and preserves that timer for editor close.
    - Notifies all registered `INewbornBirthObserver`s (`NotifySpawned`) and queues the recruit editor.

### `B-07` Birth recruit editor handoff & post-close KO

- **Given** a birth succeeded and queued `(newborn, editorKo)` into `BirthEditorGate`,
- **When** `BirthEditorOpenPatch` (`PlayerInterface.DrawGameUi` postfix) sees `!CharacterEditor.EditorOpen` and `newborn` present in `Session.CurrentSnapshot.Characters`,
- **Then** it opens `OpenEditor(EditKind.Recruit, [newborn], CharacterId.None, false)`. When `CharacterEditorPanel.CloseEditor` runs, `BirthEditorClosePatch` queues `NewbornKnockOutCommand(character, seconds)` if `seconds > 0` so confirming the look re-applies timed newborn unconsciousness.

### `B-08` Optional `QueenRetexture.mod` visual borrow & cleanup

- **Given** Workshop `Southern Hive Queen and Fog Queen` (`QueenRetexture.mod`, Workshop `1737749536`) is checked at `IModDataPhase.EditData` (`1535101-QueenRetexture.mod` / `1535099-QueenRetexture.mod`),
- **When** `QueenRetexture.EditData` runs,
- **Then**
  - **When present:** Suppresses competing Queen races (`1535101`, `1535099`) from character creation via `HiverRaceRegistry` + `PlayableQueensRaceFilterPatch` without mutating external records (`B-17`). When `Use alternate Queen meshes` is On (default; read from `meitou.user.json` at data phase, restart required), copies meshes/textures/heads onto Southern (`37`) and Deadhive (`41`) Queens; when Off, both keep Western Queen visuals.
  - **When absent:** Gracefully falls back to Western Hive Queen visuals for all three Queens, hides `Compatibility — Queen Retexture` (`QueenRetextureAvailable = false`), and forces `UseAlternateQueenMeshes = false`.

### `B-09` Public `OffspringHub` & `IModDependents` cleanup

- **Given** a downstream mod (such as [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)) registers with `PlayableHiversMod.Offspring`,
- **When** resolving birth spawns or handling `IModDependents.DependentFailed(modId)`,
- **Then** the first non-null `IOffspringProvider.TryOverrideCharacterId` overrides the spawned `CHARACTER` record and optionally suppresses timed KO (`SuppressTimedNewbornKnockOut`), all registered `INewbornBirthObserver.OnNewbornSpawned` listeners fire before editor queueing, and `DependentFailed` cleanly unregisters that `ownerModId` so PH reverts to adult births.

### `B-10` Hiver racial dialogue recognition & Western Hive trade toggle

- **Given** a player character belongs to `Southern Hive` (`34`–`37-PlayableHivers.mod` + `69`) or `Deadhive` (`38`–`41-PlayableHivers.mod` + `70`), including their Queens (`37`, `41`),
- **When** NPC dialogues expand `/RACENAME/` (`43338-rebirth.mod`) or `/RACENAMEHIVE/` (`47132-Dialogue.mod`), or when talking to Western Hive shopkeepers (`43329`/`43349-rebirth.mod`) and Western Hive robotics shopkeepers (`96223`/`96266-__Southern hive.mod`),
- **Then**
  - `/RACENAME/` (`43342-rebirth.mod`) resolves to `Hive` (never falling through to `63151-rebirth.mod` `Human`), and `/RACENAMEHIVE/` (`47135-Dialogue.mod`) resolves to `Hiveless` / `no-hive`.
  - **When `Western Hivers trade with Southern Hivers & Deadhive` is Off (default):** Custom `DialogueCondition` `400000` (`HiveDialogueConditions.WesternHiveRejectsOtherHivesCode`) passes on `51`–`54-PlayableHivers.mod`, so Western Hive shopkeepers and robotics shopkeepers reject Southern Hivers and Deadhive (including Queens) as Hiveless without opening trade.
  - **When `Western Hivers trade with Southern Hivers & Deadhive` is On (live midgame):** Condition `400000` fails on `51`–`54-PlayableHivers.mod`, so Western Hive shopkeepers and robotics shopkeepers trade normally with Southern Hivers and Deadhive while addressing them as `Hive`.
  - **Western Hive invariance:** Western Hive characters (including `33-PlayableHivers.mod` Western Hive Queen and `68` Western Praetorian) remain in `42901-rebirth.mod` (`Hive`) and continue to be rejected by Western Hive shopkeepers regardless of this toggle.

### `B-11` Deadhive-only live acid immunity toggle

- **Given** `HiverRaceData.ApplyHiverTraits` copies `weather immunity0 = 2` (`WeatherAffecting.Acid`) onto all port-owned Hiver races,
- **When** `WeatherSystem.SlowWorld` checks `RaceData.ImmuneTo(WeatherAffecting.Acid)` for acid rain, acid water, or acid ground,
- **Then**
  - **When `Deadhive acid immunity` is On (default):** Playable Deadhive (`38`–`41-PlayableHivers.mod`, cloned `70` Deadhive Praetorian, and any registered Deadhive child races) remain immune to acid.
  - **When `Deadhive acid immunity` is Off (live midgame):** `FogmenAcidImmunityPatch` overrides `ImmuneTo(WeatherAffecting.Acid)` to `false` for playable Deadhive only, so they take vanilla acid damage across new games and existing saves without restart.
  - **Invariance:** Western Hivers, Southern Hivers, Western/Southern Praetorians, and non-acid weather immunities (`DustStorm`, `Burning`, `Gas`, `Rain`) are never altered.

### `B-12` Race-specific Deadhive attack-on-sight hostility

- **Given** `Deadhive attacked on sight` is evaluated live per character in `AggroSystem` (`RegardsEnemy`, `TakenAsEnemy`, and `LookCensus.HasEnemy`) and `CharacterFacts.RegardsEnemy` (melee cleave, ranged friendly-fire, and combat steering),
- **When** an NPC looker spots a player-faction playable Deadhive character,
- **Then**
  - **When Off (default):** Normal Kenshi faction relations apply with no extra hostility.
  - **When On (live midgame):** Eligible NPC factions attack individual player Deadhive characters on sight **regardless of faction alliance** (exempting only NPC Deadhive / Fogmen, animals, hired player contracts, and non-combatant slaves/imprisoned/diplomats), without mutating `FactionRelations` or marking non-Deadhive squadmates in a mixed squad hostile.
  - **Toggle Off mid-campaign:** Stops new race-triggered aggression immediately without aborting active combat or undoing crimes/reputation damage already incurred.

### `B-13` Deadhive predatory feeding (corpses, incapacitated & restrained)

- **Given** a selected living, conscious, free player Deadhive character (`38`–`41-PlayableHivers.mod`, `70`, or registered Deadhive race) holds right-click on an eligible non-robot target,
- **When** `FogmenFeedUi` queues `FogmenFeedCommand` and `FogmenFeedSystem` runs (`TaskType` `400002`),
- **Then**
  - **`Consume corpses` (default On):** Enables `Feed` on eligible non-robot corpses for **all** eligible selected playable Deadhive characters concurrently (excluding characters already full at `>= 298/300` or digesting stomach food to full, carrying a body, or in combat so full characters never walk toward the body or spam `"Already full."`).
  - **`Feed on incapacitated` (default On):** Enables `Feed` on eligible non-robot living unconscious or caged/restrained victims (excluding living player-faction squadmates and conscious-but-crawling/playing-dead targets).
  - **Crime & stealth:** Feeding breaks sneaking (`CharacterOrders.Sneak`) while actively eating so the `"eat"` animation plays visibly in plain sight, and automatically re-enables stealth once feeding ends provided the feeder is neither exposed to an awake non-allied observer nor engaged in combat. Eating any non-criminal, non-bandit body (corpse or living victim) continuously flags pending `CrimeCode.Assault` so witnesses in view report/book the crime, while bandit/lawless/bounty/active-criminal bodies can be consumed freely.
  - **Execution:** Approaches target (or cage floor marker), sheathes weapon, plays native `"eat"` (`cannibaleating`) clip, shows the overhead `Feeding` `ModTaskBar`, fires periodic vanilla Fogman eating-sound emotes (`42044-rebirth.mod` → `42045-rebirth.mod`: `*crunch*`, `*munch*`, `*grind*`, `*crack*`, `*snap*`, `*gurgle*`, `*bite*`, `*squelch*`) via `DialogueEvent` (plus victim torture screams when conscious), and degrades real biological body parts incrementally via `MedicalState.BeingEaten` (skipping replaced robotic prosthetics, including dismemberment and death) while preserving `KoTimer` and `PlayingDead` so feeding never wakes up unconscious victims.
  - **Nutrition, speed & anti-exploit:** Applies live `Feeding speed` (`0.05`–`3.0×`, step `0.05`, default `1.0×`) to tissue degradation rate (`EatRateForToughness`) independently of `Feeding efficiency`. Restores feeder `Medical.Hunger` strictly from positive `HealthPart.Flesh` removed (`BaseHungerPerHp * DeadhiveFeedingEfficiency`, clamped at `MedicalState.MaxHunger = 3.0f`), so partial meals count, speed never inflates total nutrition, and reloading or re-feeding never grants unlimited nutrition. Removes exhausted corpses on depletion.
  - **Interruption safety:** Stops cleanly and clears `ActionClip` + owned `ModTaskBar` if the feeder is full, interrupted by player orders/combat, incapacitated, or if the target wakes up, escapes, is carried, or the matching live toggle is turned Off. Persists active sessions deterministically via `IStateHashed` and versioned `IModSaveData` (`'PHF1'`).

### `B-14` Optional NPC Deadhive recognition

- **Given** `NPC Deadhive recognize player Deadhive` (default Off) is evaluated live per character,
- **When** Deadhive (`18893-rebirth.mod`) or NPC Deadhive (`42027`, `42031`, `18915`, plus `1535116-Hiver_Expansion.mod` when loaded) sense, target, kidnap, or scavenge near a mixed player squad,
- **Then**
  - **When On:** NPC Deadhive spare player-faction playable Deadhive in `AggroSystem` (both `Enemies` and `EnemiesAndNeutrals`), `CharacterFacts.RegardsEnemy` (melee cleave, ranged friendly-fire, and combat steering), `ICombatEngageFilter`, `KidnapSystem.IsVictim`, and `CaptiveSystem.BodyToEat` unless the player Deadhive provokes them (`MemoryTag.TempEnemy` / active fight), and both `PointerView.Hostile` and `PointerView.StandingHostile` suppress red hostile cursors/outlines and `Attack All` targeting on unprovoked wild NPC Deadhive whenever the nearest selected character (or nearest player character when nothing is selected) is a playable Deadhive.
  - **Mixed-squad & faction invariance:** Deadhive-to-player `FactionRelations` remains `-100`, and Human/Shek/Western-Hive/Southern-Hive squadmates remain hostile/kidnappable targets to Deadhive.

### `B-15` Deadhive-speaker-only FCS dialogue recruitment

- **Given** `61-PlayableHivers.mod` (`Fogman recruit talk`) attaches to vanilla `DialoguePackage 42043-rebirth.mod` (`fogman`) via `Flags = 1` merge using Kenshi's vanilla `/WREE/!` word swap (`42048-rebirth.mod`) with zero invented prose,
- **When** a player character talks to an eligible non-unique NPC Deadhive (`41587`, `42035`, `42028`, or `Hives Expanded` Fog Praetorian),
- **Then**
  - Custom `DialogueCondition` `400001` (`HiveDialogueConditions.FogmanSpeakerRecruitmentCode`) checks **`check.Subject` alone** (never squad-wide): passes only when `Allow Deadhive recruitment` is On and the initiating speaker is a playable **Deadhive Prince or Deadhive Queen** (or any playable Deadhive caste — including `Deadhive Praetorian` — when `Any Deadhive caste can recruit` is On).
  - Non-Deadhive speakers never receive recruitment dialogue even when a Deadhive character is in their squad.
  - Wild NPC Deadhive remain hostile unless `NPC Deadhive recognize player Deadhive` is On (while caged/imprisoned NPC Deadhive remain talkable when `Allow Deadhive recruitment` is On alone).
  - `FogmenOfferScreamMirrorPatch` mirrors the NPC's exact rolled `/WREE/!` scream onto line `58` as `<scream> (recruit)` alongside a `...` leave choice; choosing `<scream> (recruit)` fires line `59` (`/WREE/!`) with native `DA_JOIN_SQUAD_WITH_EDIT` (action `3`), transferring the NPC into the player's squad, race-swapping them from their NPC Deadhive race (`42027` / `42031` / `18915` / `1535116`) to the matching playable Deadhive race (`38` / `39` / `40` / `70-PlayableHivers.mod`, preserving stats, health, fitted prosthetics, and gear) via `HiverRaceSwap`, immediately invalidating stale `SenseEntry` relation tags involving the recruit across nearby characters, and opening the recruit editor.

### `B-16` Deadhive feeding bloodspatter shader

- **Given** a playable Deadhive consumes organic flesh from a bleeding victim (`targetRace.BleedRate > 0`) during `B-13`,
- **When** `Feeding bloodspatter` (`DeadhiveFeedingBloodspatter`, default On, live midgame) is evaluated by `FogmenFeedBloodRuntime` (`GameHost.Drawn` postfix + `CharacterRenderer.WriteMaterials` prefix),
- **Then**
  - **Shader spatter:** Accumulates display-only bloodspatter intensity across the feeder's Head (`1.0×`), Left/Right Arms (`0.85×`), Chest (`0.55×`), and Stomach (`0.25×`) scaled live by `Feeding bloodspatter buildup` (`0.25`–`5.0×`, default `1.0×`) — leaving legs untouched and never mutating real `MedicalState` health or `IStateHashed` — merged byte-wise (`Math.Max`) into `CharacterInstance.Blood` so native body blood (`bloody.png`) and optional Meitou `gearblood` worn-item stains render automatically.
  - **Victim blood colour:** Overrides the feeder's per-appearance `PartMaterial.Colour1` (body, excluding severed stumps) and `GearColour` (worn items) with the victim's `RaceData.BloodColour` (blended proportionally across meals, dried/darkened over `180 s` at `1.0×`, and smoothly blended back toward the feeder's native race blood colour below `0.25` intensity), covering both world meshes and hatless portraits (`HiddenHatLooks.KeyBit`).
  - **Fade, wash-off & live toggle:** Fades naturally over `1800 s` of game time and washes off faster outdoors in rain or acid rain (`120 s` at full strength, read directly from `World.Weather` wetness/affect so acid-immune Deadhive still wash clean while indoors stay sheltered) or water (`12 s` wading/swimming), all scaled live by `Feeding bloodspatter decay` (`0.25`–`5.0×`, default `1.0×`). Clearing spatter or toggling `Feeding bloodspatter` Off midgame restores the feeder's original race blood colour on its materials immediately. Persists display-only spatter state in `'PHF1'` save format v3 (backward-compatible with v1/v2).

### `B-17` Load-order-independent race mapping, visibility filter & player-only normalization (`Playable Races Unlocked` & general)

- **Given** `Playable Races Unlocked` (`pru.mod`, Workshop `1701635693`) or any other mod unlocking competing Hiver/Queen/Deadhive races is loaded in **either** load order (before or after `PlayableHivers.mod`),
- **When** `IModDataPhase.EditData`, `PlayableRaces.Of`, and `HiverCompatNormalizationSystem.Ready` (`IWorldReady`) execute,
- **Then**
  - **Zero duplicate Hiver entries:** `PlayableQueensRaceFilterPatch` suppresses competing Hiver/Queen race IDs (`57335`, `57770`–`57772`, `42027`, `42031`, `18915`, `1535114`, `1535101`, `1535099`, `1535109`, `1535117`, `1535116`) and duplicate Deadhive groups (`11-pru.mod`, `1535111-UnlockRaces.mod`) from `PlayableRaces.Of` while preserving non-Hiver groups (`Cannibal`, `Fishman`, `Skeleton`, `Skeleton MkII`) and leaving all external NPC records and `RACE_GROUP` memberships untouched.
  - **Safe player-only normalization:** On `IWorldReady.Ready` (new game pre-creation and save/import load) and on recruitment (`DialogueSystem.Join`), `HiverRaceSwap.TrySwapPlayerCharacter` converts any player-faction Hiver carrying a competing source race ID onto its mapped Playable Hivers race (`HiverRaceRegistry.TryGetSwapTarget`) while preserving `CharacterStats`, `MedicalState` injuries, fitted prosthetics, inventory, and appearance sliders, initializing a safe hunger (`2.5f`) when converting a starved robot Queen (`IsRobot && Hunger <= 0`) to organic, and setting `cold.LookEdited = true` so the normalized race persists on the next save. Non-player NPCs are never mutated.

### `B-18` Cross-mod dialogue, equipment & start reconciliation

- **Given** vanilla Kenshi and any loaded mods reference vanilla/external Hiver race IDs in `DialogueLine`, `Armour`/`Item`/`LimbReplacement`, or `NewGameStartoff` records,
- **When** `DialogueCompat.EditData`, `EquipmentCompat.EditData`, and `StartCompat.EditData` run post-merge in `IModDataPhase`,
- **Then**
  - **Equipment (`EquipmentCompat`):** Propagates `races` whitelists (including vanilla Hive shirts `1534050`/`1534053`/`1534061`/`1534062` for Southern Hivers `34`–`36`) and `races exclude` blacklists (including Human shirts/helmets and `Hives Expanded` Soldier Plate / Queen restrictions) from mapped source race IDs onto all active Playable Hivers derived race IDs (`HiverRaceRegistry.GetDerivedPlayableIds`) without ever misapplying Worker restrictions to Praetorians or touching unrelated items.
  - **Dialogue (`DialogueCompat`):** Appends active Playable Hivers equivalents to `my race`, `my subrace`, and `target race` references on `DialogueLine` records that reference mapped source race IDs (e.g., vanilla Deadhive lines `42020`, `47089`, `47084`) without polluting Western Hive shopkeeper rejection lines (`43329`/`43349`/`96223`/`96266`, which list only Western Hivers).
  - **Starts (`StartCompat`):** Extends third-party `NewGameStartoff` `force race` lists referencing mapped source races with the corresponding active Playable Hivers race IDs; combined with `IWorldReady` pre-creation normalization, third-party Hiver scenarios start seamlessly on Playable Hivers races.

### `B-19` Optional `Unlocked Subraces` (`UnlockedSubraces.mod`) compatibility

- **Given** `Unlocked Subraces` (`UnlockedSubraces.mod`, Workshop `1704271042`, StringId suffix `-UnlockRaces.mod`) is loaded in either load order,
- **When** `UnlockedSubraces.EditData` and `PlayableQueensRaceFilterPatch` execute,
- **Then**
  - **Duplicates auto-ignored (no setting):** Deadhive acid immunity, Raw/Foul Raw Meat, `96153-rebirth.mod` crippled-leg heal goal, and `1535111-UnlockRaces.mod` (`Dead Hive` group) are ignored without duplicate UI clutter.
  - **Additive (default On):** `Southern & Deadhive eat Human Teeth` (`UnlockedSubracesHumanTeethDiet`, `Compatibility — Unlocked Subraces`, restart required) adds `Human Teeth` (`51372-rebirth.mod`) to `special food` on playable Southern & Deadhive Workers/Soldiers (`34`, `35`, `38`, `39`) when On and removes it when Off, leaving external NPC records untouched.
  - **Conflicting (default Off):** `Use Unlocked Subraces robotic Queen` (`UseUnlockedSubracesRoboticQueen`, `Compatibility — Unlocked Subraces`, restart required) defaults to Off (preserving Playable Hivers' organic birthing Queen); when opted On, applies `1535114-UnlockRaces.mod`'s robotic zero-hunger physiology (`is robot = true`, `hunger rate = 0`, speed `50–100`) to playable Queens (`33`, `37`, `41`).
  - **When absent:** `Compatibility — Unlocked Subraces` is hidden and both settings are clamped to safe defaults.

### `B-20` Optional `Hives Expanded` (`Hiver_Expansion.mod`) compatibility

- **Given** `Hives Expanded` (`Hiver_Expansion.mod`, Workshop `1688546539`) is loaded in either load order,
- **When** `HivesExpanded.EditData`, `HivesExpanded.RegisterDeadhivePraetorian`, `PlayableQueensRaceFilterPatch`, `QueenBirthUi`, and `BirthSystem` execute,
- **Then**
  - **Runtime-cloned giant Praetorians (`68`–`70`):** Clones `1535109` (`Hive Praetorian`), `1535117` (`Southern Hive Praetorian`), and `1535116` (`Deadhive Praetorian`) from the merged database onto `68`–`70-PlayableHivers.mod` (plus birth-spawn characters `71`–`73-PlayableHivers.mod`), preserving their 300–600 HP giant anatomy, `hunger rate = 3.0`, `no hats/shirts/shoes`, meshes, and `editor limits` (skipping & logging error if a source lacks valid mesh/limits), while respecting `Playable Hiver raw meat diet` and leaving NPC records untouched.
  - **Settings (`Compatibility — Hives Expanded`):**
    - `Playable Praetorians` (default On, live): controls visibility of `68`–`70` in character creation and Hive starts without affecting existing saves.
    - `Queen Praetorian births` (default On, live) & `Praetorian birth hunger cost` (`0`–`300`, default `230`, aligned with Queen/Prince, Deadhive-scaled): adds `Give birth: Praetorian (N)` to Queen birth menus and spawns `71`–`73`.
  - **Deadhive Praetorian integration:** Registers `1535116` → `70` with `FogmenRaces`, enabling Deadhive recognition, feeding, bloodspatter, live acid-immunity toggle, and recruitment race-swap onto `70`.
  - **When absent:** No `68`–`73` records are created, `Compatibility — Hives Expanded` is hidden, and Praetorian creation/birth toggles are clamped Off.

### `B-21` Optional `Hive Prosthetics` (`Hive Prosthetics.mod`) compatibility

- **Given** `Hive Prosthetics` / `Hive Robotics Expanded` (`Hive Prosthetics.mod`, Workshop `1820566492`) is loaded alongside `PlayableHivers.mod` (and optionally `Hives Expanded`),
- **When** characters equip prosthetics, undergo `HiverRaceSwap`, feed as Deadhive, or visit Western Hive robotics shops,
- **Then**
  - All 22 `LimbReplacement` records (zero race restrictions) are equipable across every Playable Hivers race, Queen, and cloned Praetorian.
  - Fitted prosthetics, limb states, quality, and injury damage are preserved intact across `HiverRaceSwap` (`IWorldReady` and recruitment) and persisted cleanly via `cold.LookEdited = true`.
  - Deadhive feeding (`B-13`) skips replaced robotic limbs without corrupting or detaching fitted prosthetics.
  - Western Hive robotics shops (`96265-__Southern hive.mod`) respect the live `Western Hivers trade with Southern Hivers & Deadhive` toggle (`B-10`).

### `B-22` Full mod & settings localization (gettext catalogs & `ShownText`)

- **Given** `PlayableHivers` ships UTF-8 gettext catalogs under `locale/<lang>/LC_MESSAGES/playable-hivers.po` for all 9 non-English Kenshi Steam languages (`de`, `es`, `fr`, `it`, `ja`, `ko`, `pt_BR`, `ru`, `zh_CN`) — never shipping `main.mo` or `<lang>.translation`,
- **When** `PlayableHiversMod.Initialize` calls `context.AddTranslations("playable-hivers")` before `AddSettings`, `AddJobType`, `AddSystem`, and `AddUi` (including `PlayableHiversTextUi` registering `ShownText` display overrides),
- **Then**
  - **Mods-page settings (`HiveSettings`):** All 9 SubGroups, 39 Labels, and 39 Hints localize automatically via `ModSettingsRows` for every supported Kenshi locale without altering saved setting keys or values.
  - **Dynamic & static UI surfaces:** `QueenBirthUi` localizes live-cost `Give birth: ... ({1})` captions, `FogmenFeedUi` localizes `Feed`, `FogmenFeedSystem` localizes the overhead `Feeding` `ModTaskBar` caption and registered job type, `BirthSystem` / `FogmenFeedSystem` localize all 11 player-facing notices, and `FogmenOfferScreamMirrorPatch` localizes the mirrored `{1} (recruit)` choice display (`Shown`) while preserving internal text.
  - **Display-only FCS records & vanilla passthrough (`PlayableHiversTextUi`):** `ShownTextKind.Record` translates mod-owned race group (`44`), races (`33`–`41`, `68`–`70`), character templates (`10`–`24`, `64`–`65`, `71`–`73`), starts (`15`, `49`, `67` names & descriptions), and `Hive Buildings` research (`47` name & description). Core/community translations from `context.Data` are reused directly for Western Hive shopkeeper rejection lines (`51`–`54` via `ShownTextKind.DialogueLine` from sibling lines on `43329`, `43349`/`43366`, `96223`, `96266`/`96271`), cloned source race descriptions (`33`–`41`), `Wanderer` start `difficulty`/`style` (falling back to `.po` if untranslated), and the `"Core"` research category (so Research tabs never split).
  - **Fallback & determinism:** `en_GB` and unsupported locales fall back cleanly to English; `GameLanguage.Detect` is never hijacked; `GameDatabase`, save payloads, and `IStateHashed` remain completely invariant across languages. *(Translating the `.mod` header description shown in Meitou's Mods detail pane is tracked upstream in `GardenGoblin-Kenshi-Mods/MeitouClient#7`.)*

---

## Settings & defaults

| SubGroup | Setting Label | Property | Type | Default | Visibility / Scope |
| --- | --- | --- | --- | --- | --- |
| `Races` | `Playable Queens` | `PlayableQueens` | `bool` | `true` | Always visible; live (`PlayableRaces.Of` + Queen starts) |
| `Races` | `Playable Hiver raw meat diet` | `PlayableHiversRawMeatDiet` | `bool` | `true` | Always visible; data phase across all PH races + Praetorians (requires restart) |
| `Starts` | `Enable custom Hive starts` | `EnableCustomStarts` | `bool` | `true` | Always visible; live (`NewGameStart.LoadAll` / `FrontendScreens`) |
| `Starts` | `Starter Hive Buildings research` | `StarterHiveBuildingsResearch` | `bool` | `true` | Always visible; live on New Game (`ResearchGate.StartResearch`) |
| `Blueprints` | `Sell Hive Buildings blueprint` | `SellHiveBuildingBlueprints` | `bool` | `false` | Always visible; live midgame (`VendorTables.Fetch`) |
| `Blueprints` | `Hive Buildings blueprint weight` | `HiveBlueprintWeightMultiplier` | `float` (`0.25`–`5.0`, step `0.25`) | `1.0` | Visible when `Sell Hive Buildings blueprint` is On; live (`VendorTables.Fetch`) |
| `Birth` | `Allow Queen births` | `AllowQueenBirths` | `bool` | `true` | Always visible; live midgame |
| `Birth` | `Allow Queen offspring` | `AllowQueenOffspring` | `bool` | `true` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Queen unconscious after birth` | `QueenUnconsciousAfterBirth` | `bool` | `true` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Queen recovery duration (s)` | `QueenKnockOutSeconds` | `int` (`1`–`300`, step `1`) | `10` | Visible when `Allow Queen births` & `Queen unconscious after birth` are On; live |
| `Birth` | `Newborn unconscious after birth` | `NewbornUnconsciousAfterBirth` | `bool` | `true` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Newborn recovery duration (s)` | `NewbornKnockOutSeconds` | `int` (`0`–`1800`, step `30`) | `600` | Visible when `Allow Queen births` & `Newborn unconscious after birth` are On; live |
| `Birth` | `Deadhive newborn recovery duration (s)` | `DeadhiveNewbornKnockOutSeconds` | `int` (`0`–`1800`, step `30`) | `300` | Visible when `Allow Queen births` & `Newborn unconscious after birth` are On; live |
| `Birth` | `Newborn starting hunger` | `NewbornStartingHunger` | `int` (`50`–`300`, step `5`) | `175` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Birth cooldown (hours)` | `BirthCooldownHours` | `int` (`0`–`72`, step `1`) | `0` | Visible when `Allow Queen births` is On; live & save-persisted (`'PHB1'`) |
| `Birth` | `Drone birth hunger cost` | `DroneBirthHungerCost` | `int` (`0`–`300`, step `5`) | `100` | Visible when `Allow Queen births` is On; live midgame (menu + next birth) |
| `Birth` | `Soldier Drone birth hunger cost` | `SoldierDroneBirthHungerCost` | `int` (`0`–`300`, step `5`) | `180` | Visible when `Allow Queen births` is On; live midgame (menu + next birth) |
| `Birth` | `Prince birth hunger cost` | `PrinceBirthHungerCost` | `int` (`0`–`300`, step `5`) | `230` | Visible when `Allow Queen births` is On; live midgame (menu + next birth) |
| `Birth` | `Queen birth hunger cost` | `QueenBirthHungerCost` | `int` (`0`–`300`, step `5`) | `230` | Visible when `Allow Queen births` & `Allow Queen offspring` are On; live |
| `Deadhive` | `Deadhive birth cost (%)` | `DeadhiveBirthCostPercent` | `int` (`10`–`100`, step `1`) | `33` | Always visible; live midgame (menu + next birth) |
| `Deadhive` | `Deadhive attacked on sight` | `DeadhiveAttackedOnSight` | `bool` | `false` | Always visible; live midgame (per-character `AggroSystem`) |
| `Deadhive` | `Consume corpses` | `DeadhiveConsumeCorpses` | `bool` | `true` | Always visible; live midgame (`FogmenFeedUi` / `FogmenFeedSystem`) |
| `Deadhive` | `Feed on incapacitated` | `DeadhiveFeedOnIncapacitated` | `bool` | `true` | Always visible; live midgame (`FogmenFeedUi` / `FogmenFeedSystem`) |
| `Deadhive` | `Feeding efficiency` | `DeadhiveFeedingEfficiency` | `float` (`0.25`–`3.0`, step `0.25`) | `1.0` | Always visible; live midgame (`FogmenFeedSystem`) |
| `Deadhive` | `Feeding speed` | `DeadhiveFeedingSpeed` | `float` (`0.05`–`3.0`, step `0.05`) | `1.0` | Always visible; live midgame (`FogmenFeedSystem`) |
| `Deadhive` | `Feeding bloodspatter` | `DeadhiveFeedingBloodspatter` | `bool` | `true` | Always visible; live midgame (`FogmenFeedBloodRuntime`) |
| `Deadhive` | `Feeding bloodspatter buildup` | `DeadhiveFeedingBloodspatterBuildupRate` | `float` (`0.25`–`5.0`, step `0.25`) | `1.0` | Visible when `Feeding bloodspatter` is On; live midgame (`FogmenFeedSystem`) |
| `Deadhive` | `Feeding bloodspatter decay` | `DeadhiveFeedingBloodspatterDecayRate` | `float` (`0.25`–`5.0`, step `0.25`) | `1.0` | Visible when `Feeding bloodspatter` is On; live midgame (`FogmenFeedSystem`) |
| `Deadhive` | `Deadhive acid immunity` | `DeadhiveAcidImmunity` | `bool` | `true` | Always visible; live midgame (`RaceData.ImmuneTo`) |
| `Deadhive` | `NPC Deadhive recognize player Deadhive` | `NpcDeadhiveRecognizePlayerDeadhive` | `bool` | `false` | Always visible; live midgame (`AggroSystem` / `ICombatEngageFilter` / `KidnapSystem` / `CaptiveSystem`) |
| `Deadhive` | `Allow Deadhive recruitment` | `AllowDeadhiveRecruitment` | `bool` | `false` | Always visible; live midgame (`DialogueCondition` `400001`) |
| `Deadhive` | `Any Deadhive caste can recruit` | `AnyDeadhiveCanRecruit` | `bool` | `false` | Visible when `Allow Deadhive recruitment` is On; live midgame |
| `Dialogue` | `Western Hivers trade with Southern Hivers & Deadhive` | `WesternHiversTradeWithOtherHives` | `bool` | `false` | Always visible; live midgame (`DialogueCondition` `400000`) |
| `Compatibility — Queen Retexture` | `Use alternate Queen meshes` | `UseAlternateQueenMeshes` | `bool` | `true` (`false` if absent) | Visible when `QueenRetexture.mod` loaded; requires restart |
| `Compatibility — Unlocked Subraces` | `Southern & Deadhive eat Human Teeth` | `UnlockedSubracesHumanTeethDiet` | `bool` | `true` | Visible when `UnlockedSubraces.mod` loaded; additive; requires restart |
| `Compatibility — Unlocked Subraces` | `Use Unlocked Subraces robotic Queen` | `UseUnlockedSubracesRoboticQueen` | `bool` | `false` | Visible when `UnlockedSubraces.mod` loaded; conflicting opt-in; requires restart |
| `Compatibility — Hives Expanded` | `Playable Praetorians` | `PlayableHivesExpandedPraetorians` | `bool` | `true` (`false` if absent) | Visible when `Hiver_Expansion.mod` loaded; live (`PlayableRaces.Of`) |
| `Compatibility — Hives Expanded` | `Queen Praetorian births` | `AllowHivesExpandedPraetorianBirths` | `bool` | `true` (`false` if absent) | Visible when `Hiver_Expansion.mod` loaded & `Allow Queen births` On; live |
| `Compatibility — Hives Expanded` | `Praetorian birth hunger cost` | `HivesExpandedPraetorianBirthHungerCost` | `int` (`0`–`300`, step `5`) | `230` | Visible when `Hiver_Expansion.mod` loaded, `Allow Queen births` & `Queen Praetorian births` On; live |

---

## Verification matrix

| Behavior ID | Data / Static Gate | Determinism Gate | Playtest / Save Gate |
| --- | --- | --- | --- |
| `B-01`–`B-03` | `--data-check`, `--list-starts`, `FogmenQueenStartTests` | `meitou-tools mod-check` | `Hive`/`Southern Hive`/`Deadhive` groups separate; `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen`, `The Hive Exile` start squads, locations & research |
| `B-04` | `--data-check` | `mod-check` | Building Material cost `16`; `Sell Hive Buildings blueprint` Off vs On vendor roll |
| `B-05`–`B-07` | `BirthCostSettingsTests`, `HiveSettingsAndCreationTests` | `mod-check` | Queen birth menu on selected PH Queen only; Drone/Soldier Drone/Prince/Queen (+ Praetorian) + Deadhive `1/3×` cost; failed hunger/squad safety; Queen `10s` KO toggle; `600s`/`300s` newborn KO + recruit editor open/close |
| `B-08` | `--data-check`, `--list-starts` | — | With `QueenRetexture.mod`: alternate meshes On vs Western fallback Off & hidden competing races; without `QueenRetexture.mod`: clean Western fallback |
| `B-09` | — | `mod-check` | `MEITOU_PLAYABLE_HIVERS_DEBUG=1` trace check; optional Patch integration via `OffspringHub` |
| `B-10` | `--data-check`, `HiveDialogueRecognitionTests` | `mod-check` | Southern/Deadhive Hivers (including Queens) addressed as `Hive` (never `Human`); Western Hive general & robotics shopkeepers reject when Off and trade live when On |
| `B-11` | `FogmenAcidImmunityTests` | `mod-check` | Acid rain/water/ground hurts playable Deadhive only when Off; Western/Southern Hivers unaffected; live toggle midgame |
| `B-12` | `FogmenHostilityAndRecognitionTests` | `mod-check` | NPCs attack individual Deadhive regardless of alliance (exempting NPC Deadhive/animals/contracts) without flipping relations or aggroing non-Deadhive squadmates; live toggle Off stops new hostility |
| `B-13` | `FogmenFeedingTests` | `mod-check` | Hold right-click `Feed` on corpses/incapacitated/caged; `eat` clip + `Feeding` overhead bar; incremental limb damage → hunger; save/load preserves depletion; interruption safety |
| `B-14`–`B-15` | `--data-check`, `FogmenHostilityAndRecognitionTests`, `FogmenRecruitmentDialogueTests` | `mod-check` | NPC Deadhive spare recognized player Deadhive (not Human squadmates) while staying `-100`; Deadhive Prince/Queen (or any Deadhive caste when enabled) gets mirrored `<scream> (recruit)` + recruit editor join; non-Deadhive speakers never qualify |
| `B-16` | `FogmenFeedBloodTests` | `mod-check` | Feeding on a bleeding victim applies victim-coloured `bloody.png` spatter to the feeder's head/chest/arms without altering real health; dries, fades, and washes off in rain/water; live toggle Off restores native blood colour; persists across save/load (`'PHF1'` v3) |
| `B-17`–`B-18` | `PlayableRacesUnlockedCompatTests`, `EquipmentDialogueStartCompatTests`, multi-mod `--data-check` (both load orders) | `mod-check` | Zero duplicate Hiver/Queen creation entries across both load orders; non-Hiver races intact; vanilla Hive shirts wearable by Southern Hivers; saved PRU/US player Hivers normalized without losing stats/gear; NPCs untouched |
| `B-19` | `UnlockedSubracesCompatTests`, multi-mod `--data-check` | `mod-check` | Duplicate unlocks/acid/diet/AI goals ignored; Human Teeth additive toggle On/Off; robotic Queen defaults Off and opt-in applies `1535114` physiology; hidden when absent |
| `B-20` | `HivesExpandedCompatTests`, multi-mod `--data-check` | `mod-check` | Cloned Western/Southern/Deadhive Praetorians (`68`–`70`) playable with giant stats, Soldier Plate armor, Queen Praetorian births (`230` cost), Deadhive Praetorian recognition/feeding/recruitment/acid-toggle; zero stubs when absent |
| `B-21` | `HiveProstheticsCompatTests`, multi-mod `--data-check` | `mod-check` | All 22 prosthetics equipable on playable Hivers/Queens/Praetorians; fitted prosthetics survive `HiverRaceSwap` & Deadhive feeding; Western Hive robotics shop honors trade toggle |
| `B-22` | `PlayableHiversLocalizationTests`, `release_artifact.py verify`, `audit-mods.sh` | `StateHasher` language invariance (`PlayableHiversLocalizationTests`) | All 9 non-English Kenshi locales translate Mods-page settings, dynamic birth verbs, `Feed`/`Feeding`, notices, recruit mirror, mod-owned FCS records, and vanilla shopkeeper/core passthroughs; `en_GB` & unsupported locales fall back cleanly to English |

---

## Mod-page feature derivation

| Behavior IDs | Distilled `README.md` Feature |
| --- | --- |
| `B-01`, `B-02` | Playable `Hive`, `Southern Hive`, and `Deadhive` across separate race groups with matching Worker, Soldier Drone, Prince, and organic Queen races. |
| `B-03`, `B-04` | `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen` (Fog Islands), and `The Hive Exile` starts plus `Hive Buildings` research (`16` Building Materials) and optional vendor blueprints. |
| `B-08`, `B-17`, `B-18`, `B-19`, `B-20`, `B-21` | Built-in, load-order-independent compatibility with `QueenRetexture.mod`, `Playable Races Unlocked`, `Unlocked Subraces`, `Hives Expanded` (playable & birthable giant Praetorians + armor rules), and `Hive Prosthetics`, with per-mod Compatibility settings that only appear when the paired mod is installed. |
| `B-05`, `B-06`, `B-07` | Hold right-click Queen births (Drone, Soldier Drone, Prince, Queen, plus giant Praetorian with `Hives Expanded`) with caste/Deadhive hunger scaling, recruit editor, and optional Queen KO. |
| `B-01`, `B-11` | Meat diets (`Raw Meat` / `Foul Raw Meat`) and Hive Worker weather/acid immunities across port-owned Hiver races, with a live Deadhive-only acid immunity toggle. |
| `B-09` | `OffspringHub` extension hook supporting optional [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch). |
| `B-10`, `B-18` | Fixes `/RACENAME/`, `/RACENAMEHIVE/`, and vanilla Deadhive dialogue recognition plus vanilla Hive shirt wearability for Southern Hivers, with a live Mods-page toggle controlling whether Western Hive shops trade with Southern Hivers & Deadhive. |
| `B-12`, `B-13`, `B-14`, `B-15`, `B-16` | Configurable live **Deadhive** gameplay options: predatory feeding on corpses and incapacitated/restrained victims (with native eating animation, overhead progress bar, victim-coloured feeding bloodspatter shader, real body degradation, and efficiency/speed scaling), optional race-specific Deadhive attack-on-sight, optional NPC Deadhive recognition, and Deadhive-speaker-only dialogue recruitment using vanilla Fogman screams. |
| `B-22` | Full localization across all 9 non-English Kenshi Steam languages (`## Languages`) covering Mods-page settings, menus, notices, races, starts, research, and vanilla shopkeeper dialogue passthrough. |
