# Playable Hivers — behavioral specification

This document is the authoritative **BDD North Star** for `Playable Hivers`: observable behaviors drive implementation, verification gates, and higher-level `README.md` features.

## Overview & scope

`Playable Hivers` is a clean-room Meitou `apiVersion: 4` (`gameVersion: ">=0.25.0"`) data + C# code mod (`PlayableHivers.mod` + `PlayableHivers.dll`) making Western Hive, Southern Hive, and Deadhive playable across separate race groups with organic Queens capable of giving birth into the player squad, Hive Buildings research, optional vendor blueprint rolls, standardized per-Hive gameplay settings, load-order-independent two-pass (`EditData` + `EditLateData`) compatibility with 26 Hiver Workshop mods & patches (including 13 external Hive lineages / 16 total Hives, `Universal Wasteland Expansion`, `Ultimate Hive Mod`, `Just a Hiver Mod`, `Praetorian fix`, `Hive Buildings`, `Hoser's Hive Buildings`, `QueenRetexture.mod`, `Playable Races Unlocked`, `Unlocked Subraces`, `Hives Expanded`, `Hive Prosthetics`, `MEGA All-In-One Compatibility Pack`, and `Juryrigged - All Races Playable`), mid-campaign mod-removal save recovery, incompatible RE_Kenshi DLL detection, and the `OffspringHub` extension contract.

- **Explicit non-goals:** No bundling or loading of RE_Kenshi native DLLs (`QueenBirth.dll`, `DarkHiveBirthing.dll`) or third-party Workshop mod files; no softlinking Workshop directories into `$KENSHI_PATH/mods`; removing `PlayableHivers.mod` itself mid-campaign is unsupported (though removing or disabling compatible third-party Hive mods recovers safely).

---

## Behavioral specification

### `B-01` Direct vanilla Hiver unlocks & three complete explicit Queen races

- **Given** `PlayableHivers.mod` is loaded,
- **When** `IModDataPhase.EditData` (`HiverRaceData.Populate`, `CompatRaceMechanics.ReconcileHiverEquipmentSlots`, `CompatRaceMechanics.ApplyRawFoodsDiet`) runs before world boot,
- **Then**
  - **Direct vanilla base-race edits (zero Southern/Deadhive clones):** The 6 vanilla Southern Hive (`57770`–`57772-Newwworld.mod`) and Deadhive (`42027-rebirth.mod`, `42031-rebirth.mod`, `18915-small_changes_otto.mod`) non-Queen races are edited directly in-place (`playable = true`, preserving vanilla/mod-authored stats, bleed, anatomy, meshes, and names).
  - **Three complete explicit Queen `RACE` records (`33`, `37`, `41-PlayableHivers.mod`):** Shipped complete in `PlayableHivers.mod` (full vanilla `57335-Newwworld.mod` fields baked offline in `tools/Program.cs`, with synthetic-test backfill from clean `BaseGameData`), setting `playable = true`, `is robot = false`, `hunger rate = 3.0f` when `<= 0f`, `speed min skill = 60`, `speed max skill = 90`, and automatically mirroring `no shirts = false` whenever any loaded mod unlocks shirts on vanilla `57335-Newwworld.mod`.
- **Shared Hiver traits (`HiverRaceData`, `ReconcileHiverEquipmentSlots`, `ApplyRawFoodsDiet`):** All 9 built-in playable Hivers append `weather immunity*` ints from `18960-gamedata.base` (acid/weather protection) non-destructively. Per-Hive `<Hive> → Consume raw foods (meat, teeth, fish)` (default On; restart required) governs `special food` expansively across vanilla `Raw Meat` (`42243-rebirth.mod`), `Foul Raw Meat` (`50567-rebirth.mod`), `Human Teeth` (`51372-rebirth.mod`), UWE `Grand Fish`/`Thinfish` (`50514`/`50517-Newwworld.mod`), and every loaded `item function = 15` raw food; turning a Hive Off strips all raw foods from that Hive's playable castes. All active playable non-Queen Hivers set `no shirts = false` (enabling Hiver shirts/Hives Expanded shirts/`Hiver Exoskeleton` while `B-18` preserves vanilla/mod-author exclusions on non-Hiver shirts); Soldiers & Praetorians enforce `no hats = true` wholesale unless a loaded mod provides `Hiver Shell` (`1532526-Hiver Shell Experiment.mod`, see `B-18`/`B-28`).
- **Guards:** Throws `InvalidOperationException` if base Hive Worker (`18960-gamedata.base`) or any base race record is missing.

### `B-02` Separate Western Hive, Southern Hive & Deadhive race groups

- **Given** `PlayableHivers.mod` merges race groups during data load,
- **When** character creation or race groups resolve,
- **Then**
  - `42901-rebirth.mod` (`Hive`, `Flags = 1` merge) appends `33-PlayableHivers.mod` (`Hive Queen`) alongside vanilla Western Hivers (`18960`/`18961`/`5346`, plus `1535109` when `Hives Expanded` or `UWE` is loaded) while preserving `57335-Newwworld.mod` for NPC `DC_IS_SAME_RACE_AS_ME` checks; competing Queen IDs (`57335`, `1535114`) are hidden exclusively from character creation (`B-17`).
  - `1533856-rebirth.mod` (`Southern Hive`, `Flags = 1` merge) holds direct vanilla Southern Hivers (`57770`–`57772-Newwworld.mod`) plus `37-PlayableHivers.mod` (`Southern Hive Queen`, and `1535117` when `Hives Expanded` or `UWE` is loaded).
  - `44-PlayableHivers.mod` (`Deadhive`) holds direct vanilla Deadhive races (`42027-rebirth.mod`, `42031-rebirth.mod`, `18915-small_changes_otto.mod`), `41-PlayableHivers.mod` (`Deadhive Queen`), and `1535116-Hiver_Expansion.mod` when loaded. `DialogueCompat` mirrors all active Deadhive races (including `41-PlayableHivers.mod` and `1535116`) into any loaded competing Deadhive group (`11-pru.mod`, `1535111-UnlockRaces.mod`, `333-Ultimate Hive Mod.mod`, `5022194-Universal Wasteland Expansion.mod`, `1535100-Playable Hive Praetorian...`) so `DC_IS_SAME_RACE_AS_ME` stays consistent regardless of load order.

### `B-03` Playable starts, unlocked research & creation-screen name standardization

- **Given** the player opens New Game starts and enters New Game character creation,
- **When** choosing `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen`, or vanilla `The Hive Exile`,
- **Then**
  - **`Exiled Queen`** (`15`, `money = 0`, Hub): starts with `Hive Queen` (`13`) + `Worker Drone` (`12`); `force race` lists all 12 adult Hiver forms (direct vanilla + `33`/`37`/`41`, plus `1535109`/`1535117`/`1535116` Praetorians when present).
  - **`Exiled Troupe`** (`49`, `money = 0`, Hub): starts with `Worker Drone` (`12`) + `Soldier Drone` (`10`) + `Prince` (`11`); `force race` lists all 12 adult Hiver forms (plus Praetorians when present).
  - **`Deadhive Queen`** (`67`, `money = 0`, `force start pos = true` at `(-71560, -40153)` in the Fog Islands): starts with 1 `Deadhive Queen` (`64`, stats/attributes in the 10's via `62`), 1 `Deadhive Soldier` (`65`, stats/attributes in the 30's via `63`), and 3 `Deadhive Workers` (`22`, untouched base stats); `force race` lists the 4 playable Deadhive forms (`42027`, `42031`, `18915`, `41`, plus `1535116` when `Hives Expanded` or `UWE` is present).
  - **`The Hive Exile`** (`1533657-rebirth.mod`, `Flags = 1` merge): appends the 6 direct Southern/Deadhive races + 3 explicit Queens (plus Praetorians when present) alongside vanilla Western Hivers.
  - **Shared starter research (`HiveStartResearch`):** All Hive starts (`Exiled Queen`, `Exiled Troupe`, `Deadhive Queen`, `The Hive Exile`, and `All Hivers (Test)` `240-PlayableHivers.mod`) receive `_Default Start`, `Small House` (Storm House), and — when `Starter Hive Buildings research` is On (default, live on New Game via `StarterHiveResearchPatch` postfix on `ResearchGate.StartResearch`) — `Hive Buildings` (`47-PlayableHivers.mod`). On `All Hivers (Test)` specifically, `StarterHiveResearchPatch` also unlocks all loaded `Hoser_Hive_Buildings.mod` building research (when `Starter Hive Buildings research` is On) and all loaded `HiveBuildings.mod` research (when `Starter Hive Technology research` is On).
  - **Live creation & start visibility (`HiveCreationAndStartsPatch`):**
    - **`Playable Queens` (default On, live):** When Off, `PlayableQueensRaceFilterPatch` removes all playable Queens (`QueenProfile.IsQueen` — explicit `33`/`37`/`41` and external Queens) from `PlayableRaces.Of` (all race groups and `force race` lists) and `HiveStartsFilterPatch` + `FrontendScreensRefreshStartsPatch` hide `Exiled Queen` (`15`) and `Deadhive Queen` (`67`) from New Game starts without affecting existing Queens or birth actions in saves, and without leaking any competing Workshop Queen IDs (`57335`, `1535114`, `1535101`, `1535099`).
    - **`Standardize Hiver race names in character creation` (`StandardizeHiverRaceNames`, default On, live):** `CharacterEditorCreationNamePatch` (`CharacterEditorPanel.BindEditor` postfix, gated strictly on `Editor.Kind == EditKind.Creation`) displays consistent Hiver race and race-group labels on the New Game character creation screen only — keeping Western Hive as `Hive` (`Hive Worker Drone`, `Hive Soldier Drone`, `Hive Prince`, `Hive Queen`, `Hive Praetorian`) and standardizing Southern (`Southern Hive ...`), Deadhive (`Deadhive ...`), Praetorians (`... Praetorian`), and external Hives (`Ashen Hive`, `Dark Hive`, `Pearl Hive`, etc.) while preserving Kenshi's native core translations in non-English locales. Never alters plastic surgeon screens (`EditKind.Surgery`), in-game HUD names, dialogue, FCS records, or saves.
    - **`Enable custom Hive starts` (default On, live):** When Off, hides `Exiled Queen` (`15`), `Exiled Troupe` (`49`), and `Deadhive Queen` (`67`) from New Game starts while preserving vanilla `The Hive Exile`.

### `B-04` Hive Buildings research, costs & live vendor blueprints

- **Given** `Hive Buildings` (`47-PlayableHivers.mod`, `blueprint only = true`, `money = 1200`, `time = 6`, cost `2` Books) unlocks 6 hive structures (`40599-Newwworld.mod`, `96344-Dialogue.mod`, `40615`/`40618`/`40619-Newwworld.mod`, `62859-Newwworld.mod`),
- **When** constructing buildings or rolling vendor blueprint lists (`VendorBlueprintPatch` postfix on `VendorTables.Fetch`),
- **Then**
  - All 6 hive buildings cost `16` Building Materials (`StormHouseBuildMaterials`).
  - Static `Flags = 1` appends `47-PlayableHivers.mod` to 7 town/caravan vendor lists; when `Sell Hive Buildings blueprint` is **Off** (default), `VendorBlueprintPatch` strips `47-PlayableHivers.mod` on fetch; when **On**, it writes the entry scaled by `Hive Buildings blueprint weight` (`0.25`–`5.0×`, default `1.0×`, floor `1`) for new or refreshed vendor rolls (existing inventories untouched).

### `B-05` Queen birth context menu & single-select card-list modal

- **Given** a player holds right-click on a character,
- **When** `QueenBirthUi.Verbs` evaluates `ContextTarget` and `Selected`,
- **Then** a single **`Give birth`** verb appears **only** if `Allow Queen births` is On (default), `Target.IsPlayer`, `Target.Body?.Dead != true`, `Target.Body?.Unconscious != true`, `Selected.Contains(Target.Id)`, and `Target.Appearance?.Race?.StringId` is a registered playable Queen (`33`, `37`, `41-PlayableHivers.mod`, or any active external Hive Queen race ID).
- **When** the player chooses `Give birth`,
- **Then** a centered, Kenshi-styled **single-select card-list modal** opens on `UiSlots.Overlay` (`UiOverlayLayer.Popup`), holding pause via `ModInterface.HoldPause()` while open, dismissing cleanly on `Cancel`, `X`, `Escape`, Queen loss/death, or world reload (`IWorldReady.Ready`):
  - **Header:** displays the Queen's live portrait (`PortraitOf`), name, live **Queen hunger** (`current / 300`) with progress bar, and remaining birth cooldown when active (`BirthCooldownTracker`).
  - **Single-select caste cards:** lists each enabled caste with its live 3D `CHARACTER` preview portrait (`Portrait`, honoring `OffspringHub` overrides such as `Kenshi Kids`), live per-Hive hunger cost from `HiveSettings` (clamped `0`–`300`, step `5`), and resulting hunger after birth (or hunger deficit in red):
    - `Drone` — default Western/Southern/External `100` (`1.00` hunger); default Deadhive `50` (`0.50` hunger)
    - `Soldier Drone` — default Western/Southern/External `180` (`1.80` hunger); default Deadhive `90` (`0.90` hunger)
    - `Prince` — default Western/Southern/External `230` (`2.30` hunger); default Deadhive `115` (`1.15` hunger)
    - `Praetorian` — shown only when `Queen Praetorian births` is On (default) **and that specific Queen's Hive lineage has a loaded Praetorian spawn character** (`QueenProfile.GiantPraetorian is not null`); default Western/Southern/External `230` (`2.30` hunger); default Deadhive `115` (`1.15` hunger)
    - `Queen` — shown only when `Allow Queen offspring` is On (default); default Western/Southern/External `230` (`2.30` hunger); default Deadhive `115` (`1.15` hunger)
  - **Selection & confirm rules:** Clicking any card selects **only that one caste** (replacing any prior selection). The `Give birth` confirm button stays disabled until one affordable caste is selected, the Queen is conscious (`Body?.Unconscious != true`), and the Queen is off cooldown; if the Queen becomes unconscious while the modal is open, Confirm disables (`Confirm()` returns `false`) and the header/footer report `"The Queen cannot give birth while unconscious."`. Confirming closes the modal, releases pause, and queues `QueenBirthCommand(queenId, selectedKind)` for authoritative validation in `BirthSystem` (`B-06`).

### `B-06` Birth execution, hunger/squad/cooldown guards & knockout timers

- **Given** `QueenBirthCommand` executes in serial `BirthSystem.Inputs`,
- **When** validating `Allow Queen births`, `Allow Queen offspring` (for `BirthKind.Queen`), `Queen Praetorian births` + per-Queen `GiantPraetorian` presence (for `BirthKind.GiantPraetorian`), the Queen (`IsPlayer`, `!Dead`, `!Unconscious`, `QueenProfile.IsQueen`), squad (`SquadId >= 0`), `Birth.Of`, per-Queen `Birth cooldown (hours)` (`world.GameHours`, persisted via `IStateHashed` + `IModSaveData` `'PHB1'`, pruned & capped at 512 entries), and `medical.Hunger >= birth.HungerCost`,
- **Then**
  - Any failed guard or failed `PopulationSystem.SpawnIntoPlayerSquad` (`newborn.IsNone`) posts an explanatory message and **never deducts hunger, updates cooldown, or knocks out the Queen**.
  - On spawn at `(queenPos.X + 2, queenPos.Z)`:
    - Deducts `birth.HungerCost` from the Queen's `Medical.Hunger` and records `world.GameHours` for cooldown tracking.
    - If `Queen unconscious after birth` (default Off) is On, knocks the Queen out for `Queen recovery duration (s)` (`1`–`300 s`, default `10 s`, `TaskStart.Stand`, zero velocity).
    - Sets `newbornMedical.Hunger = NewbornStartingHunger / 100f` (`50`–`300`, default `175` = `1.75f`).
    - Unless `Newborn unconscious after birth` is Off, per-Hive duration is `0`, or a registered `IOffspringProvider` sets `SuppressTimedNewbornKnockOut = true`, knocks the newborn out for that Hive's `Newborn recovery duration (s)` (default `600 s` for Western/Southern/External Hives, `300 s` for Deadhive) and preserves that timer for editor close.
    - Notifies all registered `INewbornBirthObserver`s (`NotifySpawned`) and queues the recruit editor.

### `B-07` Birth recruit editor handoff, standing editor pose & post-close KO (API v4 `ModInterface`)

- **Given** a birth succeeded and queued `(newborn, editorKo)` into `BirthEditorGate`,
- **When** the `context.AddFrame(...)` callback sees `!context.Interface.IsOpen(ModScreen.CharacterEditor)` and `newborn` present in `frame.Characters` with a non-null `Appearance`,
- **Then** it opens `context.Interface.OpenScreen(ModScreen.CharacterEditor, ScreenTarget.Of(newborn))` via API v4 `ModInterface`. While the Character Editor is open on a knocked-out newborn (including `Kenshi Kids` infants), `BirthEditorDrawnPatch` (`GameHost.Drawn` postfix) clears world ragdoll `Bones` and `Rotation` on edited characters so Meitou renders the standing `EditorStances` pose with feet cleanly on top of the editor platform (or bar floor) instead of pelvis-rooted ragdoll bones sinking the waist through the floor. When `context.Interface.IsOpen(ModScreen.CharacterEditor)` transitions from open to closed, world ragdoll rendering resumes and the callback submits `NewbornKnockOutCommand(character, seconds)` if `seconds > 0` so confirming the look re-applies timed newborn unconsciousness. `BirthEditorGate.Reset()` runs on `IWorldReady.Ready` so Quick-Load or New Game transitions never leak pending commands across worlds.

### `B-08` Optional `QueenRetexture.mod` visual borrow & cleanup

- **Given** Workshop `Southern Hive Queen and Fog Queen` (`QueenRetexture.mod`, Workshop `1737749536`) is checked at `IModDataPhase.EditData` (`1535101-QueenRetexture.mod` / `1535099-QueenRetexture.mod`),
- **When** `QueenRetexture.EditData` runs,
- **Then**
  - **When present:** Suppresses competing Queen races (`1535101`, `1535099`) from character creation via `HiverRaceRegistry` + `PlayableQueensRaceFilterPatch` without mutating external records (`B-17`). When `Use alternate Queen meshes` is On (default; read from `meitou.user.json` at data phase, restart required), copies meshes/textures/heads onto Southern (`37`) and Deadhive (`41`) Queens; when Off, both keep Western Queen visuals.
  - **When absent:** Gracefully falls back to Western Hive Queen visuals for all three Queens and hides `Compatibility — Queen Retexture` (`QueenRetextureAvailable = false`) without clamping persisted user settings.

### `B-09` Public `OffspringHub` & `IModDependents` cleanup

- **Given** a downstream mod (such as [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)) registers with `PlayableHiversMod.Offspring`,
- **When** resolving birth spawns or handling `IModDependents.DependentFailed(modId)`,
- **Then** the first non-null `IOffspringProvider.TryOverrideCharacterId` overrides the spawned `CHARACTER` record and optionally suppresses timed KO (`SuppressTimedNewbornKnockOut`), all registered `INewbornBirthObserver.OnNewbornSpawned` listeners fire before editor queueing, and `DependentFailed` cleanly unregisters that `ownerModId` so PH reverts to adult births.

### `B-10` Hiver racial dialogue recognition & per-Hive Western Hive trade toggle

- **Given** a player character belongs to any mapped Hive lineage (`Western`, `Southern`, `Deadhive`, or an enabled external Hive), including their Queens and Praetorians,
- **When** NPC dialogues expand `/RACENAME/` (`43338-rebirth.mod`) or `/RACENAMEHIVE/` (`47132-Dialogue.mod`), or when talking to Western Hive shopkeepers (`43329`/`43349-rebirth.mod`) and Western Hive robotics shopkeepers (`96223`/`96266`/`96267-__Southern hive.mod`),
- **Then**
  - `/RACENAME/` (`43342-rebirth.mod`) resolves to `Hive` (never falling through to `63151-rebirth.mod` `Human`), and `/RACENAMEHIVE/` (`47135-Dialogue.mod`) resolves to `Hiveless` / `no-hive`.
  - In `EditLateData`, `DialogueCompat` strips the vanilla `96282-__Southern hive.mod` (`DC 65 == 0`) gate from Western Hive robotics shopkeeper trade line `96267-__Southern hive.mod` so `Western Hivers trade with this Hive = On` actually opens robotics trade.
  - Custom `DialogueCondition` `400000` (`HiveDialogueConditions.WesternHiveRejectsOtherHivesCode`) checks the speaking Hive (and if `check.Subject` is non-Hive due to `RaceFound` squad retargeting, evaluates perceived Hive squadmates): returns `true` (reject as Hiveless) when that Hive's `Western Hivers trade with this Hive` is **Off** (default) and `false` (open trade) when **On** (live midgame).
  - **Western Hive:** Western Hive characters (`18960`/`18961`/`5346`/`33`/`1535109`) follow their own `Western Hivers trade with this Hive` setting (default **Off**, preserving vanilla rejection until the player opts On).

### `B-11` Per-Hive bidirectional live acid immunity toggle

- **Given** `HiverRaceData.ApplyHiverTraits` appends `weather immunity = 2` (`WeatherAffecting.Acid`) at the first free contiguous index without overwriting non-acid immunities across all port-owned Hiver races,
- **When** `WeatherSystem.SlowWorld` checks `RaceData.ImmuneTo(WeatherAffecting.Acid)` for acid rain, acid water, or acid ground,
- **Then**
  - `FogmenAcidImmunityPatch` evaluates `SettingsBridge.LiveAcidImmunity(hiveId)` bidirectionally (both granting immunity when On and stripping it when Off) for every mapped playable Hive (`Western`, `Southern`, `Deadhive`, and enabled external Hives; default **On** for all Hives, live midgame without restart).
  - Non-acid weather immunities (`DustStorm`, `Burning`, `Gas`, `Rain`) and unmapped non-Hiver races are never altered.

### `B-12` Per-Hive race-specific attack-on-sight hostility

- **Given** each Hive's `Attacked on sight` toggle (default **On** for `Deadhive`, default **Off** for `Western`, `Southern`, and all external Hives) is evaluated live per character in `AggroSystem` (`RegardsEnemy`, `TakenAsEnemy`, and bitmask `LookCensus.PresentPlayerHiveMask`) and `CharacterFacts.RegardsEnemy`,
- **When** an NPC looker spots a player-faction character belonging to a Hive with `Attacked on sight` enabled,
- **Then**
  - Eligible NPC factions attack that player Hiver on sight **regardless of faction alliance** — exempting same-Hive NPCs (`lookerHive == targetHive`), animals, hired player contracts (`AggroSystem.EmployerOf` resolved via `out bool` `MakeByRefType()`), and non-combatant slaves/imprisoned/diplomats — without mutating `FactionRelations` or marking squadmates from other races/Hives hostile.
  - Neutral-faction `LookCensus` wakes only when `(PresentPlayerHiveMask & LiveAttackedOnSightHiveMask()) != 0`.
  - Turning a Hive's `Attacked on sight` Off mid-campaign stops new race-triggered aggression immediately without aborting active combat or undoing crimes/reputation damage already incurred.

### `B-13` Per-Hive predatory feeding (corpses, incapacitated & restrained)

- **Given** selected living, conscious, free player Hiver characters whose individual `HiveId` has `Consume corpses` (default **On** for `Deadhive`, **Off** for all other Hives) or `Feed on incapacitated` (default **On** for `Deadhive`, **Off** for all other Hives) enabled hold right-click on an eligible non-robot target,
- **When** `FogmenFeedUi` queues `FogmenFeedCommand` and `FogmenFeedSystem` runs (`TaskType` `400002`, registered with raw English `TaskBarCaption` localized natively by Meitou `v0.24.4+`),
- **Then**
  - Mixed-Hive squads filter per character and per target kind (`Corpse` vs `Incapacitated`), dispatching only eligible feeders whose Hive has the matching toggle On (excluding characters already full at `>= 298/300` or digesting stomach food to full, carrying a body, or in combat).
  - **Crime & stealth:** Feeding breaks sneaking (`CharacterOrders.Sneak`) while actively eating so the `"eat"` animation plays visibly in plain sight, and automatically re-enables stealth once feeding ends provided the feeder is neither exposed to an awake non-allied observer nor engaged in combat. Eating any non-criminal, non-bandit body continuously flags pending `CrimeCode.Assault`.
  - **Execution (API v4):** Approaches target (or cage floor marker), sheathes weapon, sets auto-expiring `cold.ModClip = new ModClip(FogmenFeedTypes.FeedClip, world.Tick)` (cleared on stop), shows the overhead `Feeding` `ModTaskBar`, fires deterministically randomized vanilla Fogman eating-sound emotes (`42044-rebirth.mod` → `42045-rebirth.mod`, staggered initial delay `0.25–3.0 s` and `6.0–14.0 s` intervals) via `DialogueEvent` (plus victim torture screams and `PartSevered` lost-limb cries strictly when the victim is conscious — dead and unconscious victims stay completely silent), and degrades real biological body parts incrementally via `MedicalState.BeingEaten` while preserving `KoTimer` and `PlayingDead`.
  - **Nutrition, speed & anti-exploit:** Applies live `Feeding speed` (`0.05`–`3.0×`, default `1.0×`) and `Feeding efficiency` (`0.25`–`3.0×`, default `1.0×`) globally across all feeding Hives. Removes exhausted corpses on depletion.
  - **Interruption safety & save bounds:** Stops cleanly if the feeder is full, interrupted, incapacitated, target recovers, or the feeder's Hive toggle turns Off. Persists active sessions deterministically via `IStateHashed` and versioned `IModSaveData` (`'PHF1'`), pruning gone targets and capping serialized entries at `512`.

### `B-14` Generalized NPC Hive recognition

- **Given** `NPC Hives recognize matching player Hivers` (`Hive Factions`, default On) is evaluated live per character,
- **When** any mapped NPC Hive (`Western`, `Southern`, `Deadhive`, `Pearl`, `Primordial`, `Northern`, `Dark`, `Veil`, `Eastern`, `Ashland`, `Feral`, `Sandstorm`, `Swampland`, `Ashen`, `Visceral`, `Midland`) senses, targets, kidnaps, or scavenges near a player squad containing matching-`HiveId` player Hivers,
- **Then**
  - **When On:** NPCs of that Hive spare unprovoked player-faction Hivers of the **same `HiveId`** in `AggroSystem` (`Enemies` & `EnemiesAndNeutrals`), `CharacterFacts.RegardsEnemy`, `ICombatEngageFilter`, `KidnapSystem.IsVictim`, and `CaptiveSystem.BodyToEat` unless provoked (`MemoryTag.TempEnemy` / active fight). For hostile-faction same-Hive NPCs, `SightSystem.SeeOther` is also suppressed on unprovoked same-Hive player Hivers (preventing hostile `EV_I_SEE_ENEMY_PLAYER` barks such as UWE's `5054693` `DA6` `AttackChaseForever` and combat-time `TagBandit` from silently poisoning squad memory with `MemoryTag.TempEnemy`, while leaving non-hostile Hive greetings untouched). `PointerView.Hostile` / `PointerView.StandingHostile` suppress hostile cursors/outlines on unprovoked wild same-Hive NPCs while respecting `MemoryTag.TempEnemy` so provoked squads truthfully display the attack cursor.
  - **API v4 `HiveTalkOrderTaker` (`IOrderTaker`):** Intercepts `TalkOrder` (live and paused) for any unprovoked recognized same-Hive player Hiver targeting a hostile-faction same-Hive NPC (even when recruitment is Off or the speaker is not a recruiting caste), issuing `world.GiveOrder(order.Talker, TaskType.PlayerTalkTo, target: order.Target, queued: order.Queued)` when dialogue is available and consuming `TalkOrder` peacefully otherwise so `DialogueSystem.GiveTalk` never redirects it into an `AttackOrder`.
  - **Hostile-faction same-Hive traders & service NPCs (`FogmenTradePatch`):** `TradeSystem.Parties`, `TradeSystem.GiveTrade`, and `DialogueSystem.Condition` (`DC 24` `IS_ALLY` / `DC 25` `IS_HOSTILE`, strictly scoped to hostile-faction same-Hive traders/service NPCs) allow unprovoked recognized same-Hive player Hivers to open trade and ally-gated merchant/surgeon dialogues (for example UWE's `Fog Bone Merchant` shop & bone-shaving editor, `Fog Shaman`, and `Southern Hive` armor shopkeepers) without needing `+50` faction alliance or redirecting `OpenTrade` into a hostile-trader `AttackOrder`, even if the merchant is sleeping or unstocked; non-matching squadmates, provoked (`MemoryTag.TempEnemy`) characters, non-merchant wild NPCs, neutral Western Hive shops, or recognition Off retain vanilla evaluation.
  - **Mixed-squad & faction invariance:** Faction relations remain untouched, and non-matching squadmates (including Hivers of a *different* Hive) remain normal faction targets.

### `B-15` Generalized same-Hive NPC dialogue recruitment

- **Given** `61-PlayableHivers.mod` (`Fogman recruit talk`) attaches to `42043-rebirth.mod` (Deadhive `/WREE/!` mirror) and `79-PlayableHivers.mod` (`Hive recruit talk`, `score bonus = 0`, reply `"Join the Hive (recruit)"`) is attached by `DialogueCompat` in `EditLateData` using a two-tier pass — pure Hive `DialoguePackage`s first, plus a per-character `"dialogue"` fallback for individually eligible generic Hive NPCs whose shared package is co-used by unique/named/diplomat/non-Hive characters (e.g. `56050-Dialogue.mod`, `18104-Dialogue.mod`, `17908-Dialogue.mod`) or that have no `DialoguePackage` at all (while keeping shop squads using `"vendors"`, explicit/squad non-Hive factions, multi-race templates, and dedicated direct-hire recruits untouched),
- **When** a player character talks to an eligible NPC Hiver of the same `HiveId`,
- **Then**
  - Custom `DialogueCondition` `400001` (`HiveDialogueConditions.FogmanSpeakerRecruitmentCode`) checks **`check.Subject` alone** and verifies: `Allow NPC Hive recruitment` is On, `speakerHive == npcHive`, speaker is Prince/Queen (or any caste of that Hive when `Any Hive caste can recruit` is On), and runtime safety guards pass (`!dialogue.Trades(world, npcSlot)`, `squad?.Shop is null`, `NpcClass` not `Trader`/`Diplomat`, `!unique`, `!named`, no dedicated direct `"dialogue"` or non-exempt package join dialogue — exempting shared-package conditional rescue/leader joins such as UWE's `5030388-Universal Wasteland Expansion.mod` on `42043-rebirth.mod` and vanilla `48846-Dialogue.mod` on `17908-Dialogue.mod` so generic NPCs across all 16 Hives remain recruitable while unique bosses and dedicated bar recruits stay blocked).
  - Choosing `<scream> (recruit)` (Deadhive) or `Join the Hive (recruit)` (other Hives) fires `DA_JOIN_SQUAD_WITH_EDIT`, transfers the NPC into the player's squad, race-swaps them via `HiverRaceSwap` onto the matching playable race for that `HiveId` (preserving stats, health, fitted prosthetics, and gear), invalidates stale `SenseEntry` relation tags, and opens the recruit editor.

### `B-16` Predatory feeding bloodspatter shader

- **Given** any feeding player Hiver consumes organic flesh from a bleeding victim (`targetRace.BleedRate > 0`) during `B-13`,
- **When** `Feeding bloodspatter` (`DeadhiveFeedingBloodspatter`, default On, live midgame) is evaluated by `FogmenFeedBloodRuntime` (attached in `IWorldReady.Ready`; `GameHost.Drawn` postfix + `CharacterRenderer.WriteMaterials` prefix),
- **Then**
  - Accumulates display-only victim-coloured bloodspatter intensity across Head/Arms/Chest/Stomach scaled by `Feeding bloodspatter buildup` and fades/washes off in rain/acid-rain/water scaled by `Feeding bloodspatter decay` without altering real health or `IStateHashed`.
  - Toggling Off restores native blood colour immediately; persists display-only spatter state in `'PHF1'` save format v3 (pruned and capped at `512` entries).

### `B-17` Load-order-independent race mapping, visibility filter & player-only normalization (`Playable Races Unlocked` & general)

- **Given** `Playable Races Unlocked` (`pru.mod`, Workshop `1701635693`) or any other mod unlocking competing Queen/Deadhive/Northern races is loaded in **either** load order (before or after `PlayableHivers.mod`),
- **When** `IModDataPhase.EditData`, `PlayableRaces.Of`, and `HiverCompatNormalizationSystem.Ready` (`IWorldReady`) execute,
- **Then**
  - **Zero duplicate Hiver entries:** Direct vanilla Southern/Deadhive races (`57770`–`57772`, `42027`, `42031`, `18915`) and Hives Expanded Praetorians (`1535109`, `1535117`, `1535116`) are the canonical playable records themselves, while `PlayableQueensRaceFilterPatch` suppresses competing Queen IDs (`57335`, `1535114`, `1535101`, `1535099`), losing alternate provider races (e.g. UWE/UHM Northern when standalone Northern is loaded, `Pearl Hive Executor` when `Pearl Hive Praetorian.mod` is loaded), and duplicate Deadhive groups (`11-pru.mod`, `1535111-UnlockRaces.mod`, `333-Ultimate Hive Mod.mod`, `5022194-Universal Wasteland Expansion.mod`, `1535100-Playable Hive Praetorian...`) from `PlayableRaces.Of` while preserving non-Hiver groups (`Cannibal`, `Fishman`, `Skeleton`, `Skeleton MkII`).
  - **Safe player-only normalization:** On `IWorldReady.Ready` (new game pre-creation and save/import load) and on recruitment via API v4 `HiverCompatNormalizationSystem` (`IPausedCommandHandler` + `IRecruitObserver` + `ICharacterRemovedObserver`, anchored after `StandardParts.Dialogue`), `HiverRaceSwap.TrySwapPlayerCharacter` converts any player-faction Hiver carrying a competing source race ID onto its mapped canonical race (`HiverRaceRegistry.TryMapToPlayable`) while preserving `CharacterStats`, `MedicalState` injuries, fitted prosthetics, inventory, and appearance sliders, initializing a safe hunger (`2.5f`) when converting a starved robot Queen (`IsRobot && Hunger <= 0`) to organic, and setting `cold.LookEdited = true` so the normalized race persists on the next save. Non-player NPCs are never mutated.

### `B-18` Cross-mod dialogue, equipment (`Hiver Shell` & non-Queen shirts) & start reconciliation

- **Given** vanilla Kenshi and any loaded mods reference vanilla/external Hiver race IDs in `DialogueLine`, `Armour`/`Item`/`LimbReplacement`, or `NewGameStartoff` records,
- **When** `EquipmentCompat.EditLateData`, `CompatRaceMechanics.ReconcileHiverHeadAndShirtRules`, `DialogueCompat.EditLateData`, and `StartCompat.EditLateData` run in `IModDataPhase.EditLateData`,
- **Then**
  - **Equipment (`EquipmentCompat`):** Propagates `races` whitelists and `races exclude` blacklists from mapped source races and scoped caste templates (`LoadOrder.BaseFiles`, `Hiver_Expansion.mod`, `Just a Hiver Mod.mod`, `Universal Wasteland Expansion.mod`) onto explicit Queens (`33`/`37`/`41`) and active external Hiver races without misapplying Worker restrictions to Praetorians or overriding explicit external-mod opt-outs.
  - **Automatic `Hiver Shell` head helmet rules (`ReconcileHiverEquipmentSlots` + `ReconcileHiverHeadAndShirtRules`):**
    - When **any** loaded mod provides `Hiver Shell` (`1532526-Hiver Shell Experiment.mod`, `slot = 3` — from `Ultimate Hive Mod`, `Just a Hiver Mod`, standalone `Hiver Shell Experiment.mod`, etc.): unlocks `no hats = false` on all active playable Soldiers and Praetorians, extends `Hiver Shell`'s `races` allowlist to **all active playable Hivers** (Workers, Soldiers, Princes, Praetorians, Queens), and excludes Soldiers & Praetorians from all other non-Soldier-only `slot = 3` helmets (preserving custom Soldier/Praetorian-only helmets and keeping Workers/Princes/Queens free to wear normal & Hive helmets).
    - When `Hiver Shell` is **absent**: enforces vanilla `no hats = true` wholesale across all active playable Soldiers and Praetorians.
  - **Automatic non-Queen Hiver shirt rules (`slot = 8`):** Sets `no shirts = false` on all active playable **non-Queen** Hivers (Workers, Soldiers, Princes, Praetorians), extends Hiver-whitelisted shirts (vanilla Hiver shirts `1534053`/`1534061`/`1534062`, modded/Hives Expanded Hiver shirts allowing all 3 Western castes, and `Hiver Exoskeleton` `1532525`) to all active playable non-Queen Hivers, and propagates vanilla Human shirt `races exclude` blacklists (where all 3 Western Hiver castes are excluded, e.g. `Dark Leather Shirt`) onto Deadhive, Praetorians, and external Hives — preserving vanilla/mod-author exclusions on Human shirts, Soldier-excluded shirts, and caste-specific shirts, while leaving Queens excluded unless `57335` was whitelisted.
  - **Dialogue (`DialogueCompat`):** Appends active Playable Hivers equivalents to `my race`, `my subrace`, and `target race` references on `DialogueLine` records referencing mapped source races, extends `/RACENAME/` and `/RACENAMEHIVE/` to external Hivers, mirrors Deadhive races across any loaded competing Deadhive groups for `DC_IS_SAME_RACE_AS_ME` parity, and gates Western shopkeeper rejections with `DC 400000`.
  - **Starts (`StartCompat`):** Extends third-party `NewGameStartoff` `force race` lists referencing mapped source races with active canonical Playable Hivers race IDs.

### `B-19` Optional `Unlocked Subraces` (`UnlockedSubraces.mod`) compatibility

- **Given** `Unlocked Subraces` (`UnlockedSubraces.mod`, Workshop `1704271042`, StringId suffix `-UnlockRaces.mod`) is loaded in either load order,
- **When** `UnlockedSubraces.EditData` and `PlayableQueensRaceFilterPatch` execute,
- **Then**
  - **Duplicates auto-ignored (no setting):** Deadhive acid immunity, Raw/Foul Raw Meat, Human Teeth (handled natively per Hive via `<Hive> → Consume raw foods (meat, teeth, fish)`), and `1535111-UnlockRaces.mod` (`Dead Hive` group) are ignored without duplicate UI clutter.
  - **Conflicting (default Off):** `Use Unlocked Subraces robotic Queen` (`UseUnlockedSubracesRoboticQueen`, `Compatibility — Unlocked Subraces`, restart required) defaults to Off (preserving Playable Hivers' organic birthing Queen); when opted On, applies `1535114-UnlockRaces.mod`'s robotic zero-hunger physiology (`is robot = true`, `hunger rate = 0`, speed `50–100`) to playable Queens (`33`, `37`, `41`).
  - **When absent:** `Compatibility — Unlocked Subraces` is hidden without clamping persisted user settings.

### `B-20` Optional `Hives Expanded` (`Hiver_Expansion.mod`) compatibility

- **Given** `Hives Expanded` (`Hiver_Expansion.mod`, Workshop `1688546539`) or `Universal Wasteland Expansion` (`Universal Wasteland Expansion.mod`, which bundles HE Praetorians) is loaded in either load order,
- **When** `HivesExpanded.EditData`, `HivesExpanded.RegisterDeadhivePraetorian`, `PlayableQueensRaceFilterPatch`, `QueenBirthUi`, and `BirthSystem` execute,
- **Then**
  - **Direct in-place giant Praetorians (`1535109`, `1535117`, `1535116`):** Unlocks `1535109-Hiver_Expansion.mod` (`Hive Praetorian`), `1535117-Hiver_Expansion.mod` (`Hive Praetorian South`), and `1535116-Hiver_Expansion.mod` (`Fog Praetorian` / `Deadhive Praetorian`) directly in-place (`playable = true`, preserving their 300–600 HP giant anatomy, `hunger rate = 3.0`, meshes, and `editor limits`, skipping & logging error if a source lacks valid mesh/limits) and generates Queen birth-spawn characters `71`–`73-PlayableHivers.mod`. Respects per-Hive `<Hive> → Consume raw foods (meat, teeth, fish)` and `B-18` Hiver Shell / non-Queen shirt rules.
  - **Settings (`Races`, `Birth`, and per-Hive SubGroups):**
    - `Races → Playable Praetorians` (default On, live): controls visibility of `1535109`/`1535117`/`1535116` (and external Praetorians) in character creation and Hive starts without affecting existing saves.
    - `Birth → Queen Praetorian births` (default On, live) & `<Hive> → Praetorian birth hunger cost` (`0`–`300`, default `230` Western/Southern/External, `115` Deadhive): adds the `Praetorian` card to the Queen birth modal and spawns `71`–`73` (or the Hive's Praetorian birth character).
  - **Deadhive Praetorian integration:** Registers `1535116-Hiver_Expansion.mod` with `FogmenRaces`, enabling Deadhive recognition, feeding, bloodspatter, live acid-immunity toggle, and recruitment.
  - **When absent:** No `71`–`73` records are created, and Praetorian toggles stay hidden when no other Praetorian mod is loaded (without clamping persisted user settings).

### `B-21` Optional `Hive Prosthetics` (`Hive Prosthetics.mod`) compatibility

- **Given** `Hive Prosthetics` / `Hive Robotics Expanded` (`Hive Prosthetics.mod`, Workshop `1820566492`) is loaded alongside `PlayableHivers.mod` (and optionally `Hives Expanded`),
- **When** characters equip prosthetics, undergo `HiverRaceSwap`, feed as Deadhive, or visit Western Hive robotics shops,
- **Then**
  - All 22 `LimbReplacement` records (zero race restrictions) are equipable across every Playable Hivers race, Queen, and Praetorian.
  - Fitted prosthetics, limb states, quality, and injury damage are preserved intact across `HiverRaceSwap` (`IWorldReady` and recruitment) and persisted cleanly via `cold.LookEdited = true`.
  - Deadhive feeding (`B-13`) skips replaced robotic limbs without corrupting or detaching fitted prosthetics.
  - Western Hive robotics shops (`96265-__Southern hive.mod`) respect each Hive's live `<Hive> → Western Hivers trade with this Hive` toggle (`B-10`).

### `B-22` Full mod & settings localization (gettext catalogs & `ShownText`)

- **Given** `PlayableHivers` ships UTF-8 gettext catalogs under `locale/<lang>/LC_MESSAGES/playable-hivers.po` for all 9 non-English Kenshi Steam languages (`de`, `es`, `fr`, `it`, `ja`, `ko`, `pt_BR`, `ru`, `zh_CN`) — never shipping `main.mo` or `<lang>.translation`,
- **When** `PlayableHiversMod.Initialize` calls `context.AddTranslations("playable-hivers")` before `AddSettings`, `AddJobType`, `AddSystem`, and `AddUi` (including `PlayableHiversTextUi` registering `ShownText` display overrides),
- **Then**
  - **Mods-page settings (`HiveSettings`):** All SubGroups, reusable Hive-agnostic Labels and Hints, and per-Hive master toggles localize automatically via `ModSettingsRows` for every supported Kenshi locale without altering saved setting keys or values.
  - **Dynamic & static UI surfaces:** `QueenBirthUi` localizes the `Give birth` verb and birth modal labels/cards, `FogmenFeedUi` localizes `Feed`, `FogmenFeedSystem` localizes the overhead `Feeding` `ModTaskBar` caption (while `context.AddJobType` passes raw English `Feeding` localized natively by Meitou `v0.24.4+`), `BirthSystem` / `FogmenFeedSystem` / `IncompatibleModDetector` / `SavedHiverRecoveryPatch` localize all player-facing notices, `FogmenOfferScreamMirrorPatch` localizes `{1} (recruit)`, generic Hive recruitment localizes `Join the Hive (recruit)`, and `HiveCreationNameStandardizer` translates standardized creation-screen labels while preserving Kenshi's native core translations for vanilla Western Hive names.
  - **Display-only FCS records & vanilla passthrough (`PlayableHiversTextUi`):** `ShownTextKind.Record` translates mod-owned race group (`44`), explicit Queens (`33`, `37`, `41`), character templates (`10`–`24`, `64`–`65`, `71`–`73`), starts (`15`, `49`, `67`), and `Hive Buildings` research (`47`), while direct vanilla Southern/Deadhive races retain native core translations and external races preserve their source mod's authored names. Core/community translations from `context.Data` are reused directly for Western Hive shopkeeper rejection lines (`51`–`54`), Queen descriptions (`33`/`37`/`41`), `Wanderer` start metadata, and the `"Core"` research category.
  - **Fallback & determinism:** `en_GB` and unsupported locales fall back cleanly to English; `GameLanguage.Detect` is never hijacked; `GameDatabase`, save payloads, and `IStateHashed` remain completely invariant across languages.

### `B-23` External Hiver race mods, companion Queen/Praetorian patches, `Ultimate Hive Mod` & `Universal Wasteland Expansion`

- **Given** any combination of external Hiver race mods (`Pearl Hive.mod`, `Pearl queen patch.mod`, `Pearl Hive Praetorian.mod`, `Radiant Ancient Hive.mod`, `Radiant Primordial Hive - Praetorian Patch.mod`, `Northern Hive Race.mod`, `Northern Hive Race Praetorian.mod`, `Dark Hive.mod`, `Veil_Hive.mod`, `Veil_Hive_Praetorian.mod`, `hivelife.mod` [Ashland, Feral, Sandstorm, Swampland], `Ultimate Hive Mod.mod` [Eastern, UHM Northern + Northern Hive Titan], `Ashen_HIve.mod` [Ashen], `Visceral_hive.mod` / `Ashen_Hive.mod` [Visceral, with giant Apex Soldier Drone as birthable Praetorian caste], and `Universal Wasteland Expansion.mod` [Midland, UWE Northern, bundled Western/Southern/Deadhive Praetorians]) is loaded in any load order,
- **When** `IModDataPhase.EditData` (`ExternalHiveCompat`) and `IModDataPhase.EditLateData` (`EquipmentCompat`, `CompatRaceMechanics.ReconcileHiverHeadAndShirtRules`, `DialogueCompat`, `StartCompat`, `DuplicateRaceChecker`) run,
- **Then**
  - Each loaded & enabled external Hive is integrated **directly in-place** on its source race records (zero race clones) and generates deterministic Queen birth-spawn character templates (`105`–`229-PlayableHivers.mod`) only for castes actually provided by that mod or its companion Queen/Praetorian patch (e.g. Pearl gains Queen birthing only when `Pearl queen patch.mod` is loaded; Eastern receives no Queen/Praetorian; Visceral registers `13-Ashen_Hive.mod` Apex Soldier Drone as its Praetorian caste). UWE's robotic `Mechanical Hive` (`5007297-Mechanical_Hive.mod`) is intentionally preserved untouched as Skeletons.
  - External Queens normalize to organic birthing (`is robot = false`, `hunger rate = 3.0f` when source `<= 0f`, `speed min/max = Math.Max(source, 60/90)`); `Queen's Puppy` (`5131069-Dark Hive.mod`) is excluded; `hivelife.mod` trailing spaces and `"Sabdstorm Hive Queen "` typo and `DarkHiveBirthing.mod`'s `"Dark Hive DQuen"` typo are cleaned in-place; empty `editor limits` fall back to vanilla Hiver limits; Acid immunity appends non-destructively (including `Ashen Hive Prince` `10-Ashen_HIve.mod`).
  - **Scoped equipment & dialogue propagation:** Global exact source-to-derived propagation runs across all loaded items; caste-template propagation is scoped strictly to `LoadOrder.BaseFiles`, `Hiver_Expansion.mod`, `Just a Hiver Mod.mod`, and `Universal Wasteland Expansion.mod` (`item.DefinedBy`), skipping `races exclude` on items already referencing a race from that external mod.
  - **Header-gated detection, UWE bundled Praetorians & Northern correlation:** `HivesExpanded.IsPresent` gates on `data.Headers` containing `Hiver_Expansion.mod` or `Universal Wasteland Expansion.mod` (prevents false positives from `Pearl Hive.mod`'s embedded records). Northern Hive correlates cleanly across standalone `Northern Hive Race.mod` > `Universal Wasteland Expansion.mod` (`5007825`, full 5 castes) > `Ultimate Hive Mod.mod` (`23`), using UWE `5032401` or UHM `22` as Praetorian fallback when standalone Praetorian patch is absent. Duplicate Deadhive groups (`333-Ultimate Hive Mod.mod`, `5022194-Universal Wasteland Expansion.mod`, `1535100-Playable Hive Praetorian Race for Hives Expanded.mod`) and `5007342-Pearl Hive.mod` (`Pearl Hive Executor`, when `Pearl Hive Praetorian.mod` is loaded) are suppressed from character creation.
  - **Per-Hive master toggle:** Each loaded external Hive gets a collapsible SubGroup with `Header = true` (`Enable <Hive> compatibility`, default `On`, restart required) and standardized per-Hive sliders/toggles matching Western/Southern defaults. When Off, that external mod's race records are left completely untouched.

### `B-24` Optional `Just a Hiver Mod` (`1394434292`) & `Praetorian fix` (`3645062602`) compatibility

- **Given** `Just a Hiver Mod.mod` (also required by `Ultimate Hive Mod`) or `Praetorian fix.mod` (`3645062602`) is loaded in either load order,
- **When** `JustAHiverModCompat` / `PraetorianFixCompat` / `CompatRaceMechanics.ReconcileHiverEquipmentSlots` run in `EditData` and `EquipmentCompat` / `ReconcileHiverHeadAndShirtRules` run in `EditLateData`,
- **Then**
  - **`Just a Hiver Mod`:** `ApplyHiverQueenNaturalArmour` (`Compatibility — Just a Hiver Mod`, default **On**, restart required) propagates `Hiver Exoskeleton` (`1532525`) & `Hiver Shell` (`1532526`) natural armour onto explicit Queens (`33`, `37`, `41`). Explicit Queens mirror `57335-Newwworld.mod`'s `no shirts = false` automatically; non-Queen shirt rules and `Hiver Shell` (`1532526`) helmet rules apply automatically (`B-18`). All 57 race-restricted Hiver armors propagate across built-in and external Hivers via `EquipmentCompat`.
  - **`Praetorian fix`:** Preserves its direct `no shirts = false` edits and 5 NPC Praetorian edits naturally, and `ApplyPraetorianFixBodyMorph` (`Compatibility — Praetorian Fix`, default **On**, restart required) applies `./data/character/bodies/fixed_prae.bod2` onto Queen-born Praetorian spawn characters (`71`–`73-PlayableHivers.mod`).

### `B-25` Hive building mods (`HiveBuildings.mod` & `Hoser_Hive_Buildings.mod`)

- **Given** `HiveBuildings.mod` (`1828950009`) or `Hoser_Hive_Buildings.mod` (`2390756295`) is loaded,
- **When** `BuildingModsCompat` checks `data.Headers.ContainsKey("HiveBuildings.mod")` in `EditLateData` and `StarterHiveResearchPatch` postfix runs on New Game,
- **Then**
  - `Hoser_Hive_Buildings.mod` works out of the box (vanilla `_Default Start` research); on `All Hivers (Test)`, all research unlocking loaded `Hoser_Hive_Buildings.mod` buildings is also granted when `Starter Hive Buildings research` is On.
  - `HiveBuildings.mod` custom research (`4999122-HiveBuildings.mod` `Hive Technology` and `4999301-HiveBuildings.mod` `Campfire Cooking`, plus any additional `HiveBuildings.mod` research on `All Hivers (Test)`) defaults **Off** on Hive starts (`Starts → Starter Hive Technology research`, visible only when `HiveBuildings.mod` is actually loaded) and is granted to Hive starts via `StarterHiveResearchPatch` postfix (never mutating empty `research` lists in FCS) when opted **On**.

### `B-26` Incompatible birthing mods (RE_Kenshi DLLs & conflicting Meitou ports) & redundant collection patch detection

- **Given** `QueenBirth.mod` (`3777203526`), `QueenBirthing.mod` (`3844431111`, `[Meitou Client] Queen Birthing Port`), `DarkHiveBirthing.mod` (`3786129514`), or `Dark Hive_Hiver Expansion compatibility patch.mod` (`1910886039`) is enabled in `mods.cfg`,
- **When** `IncompatibleModDetector` runs in `EditData` and `IWorldReady.Ready` fires,
- **Then**
  - Hard-incompatible Queen birthing mods (`QueenBirth.mod`, `QueenBirthing.mod`, `DarkHiveBirthing.mod`) log an actionable `context.LogError(...)` at data phase and post a localized one-time player warning on world load; `PlayableHivers` also declares `"incompatible": ["dxseba.queenbirthing"]` in `meitou.json` so the Meitou Launcher flags `QueenBirthing.mod` (`3844431111`) and `ModHost` refuses whichever code mod loads second so both DLLs never run together; `DarkHiveBirthing.mod`'s conflicting `"Dark Hive DQuen"` edit is repaired to `"Dark Hive Queen"` while Playable Hivers owns Dark Hive Queen birthing.
  - Benign/redundant collection patches and overlapping unlockers (`Dark Hive_Hiver Expansion compatibility patch.mod`, `pru.mod`, `Playable Hive Praetorian Race for Hives Expanded.mod`) are logged at debug level and cleanly deduplicated while preserving their NPC armor loadouts.

### `B-27` Legacy clone migration, mid-campaign mod-removal save recovery & serialization hardening

- **Given** a save contains player characters carrying retired legacy Playable Hivers clone `RACE` IDs (`34`–`40`, `68`–`70`, `100`–`224-PlayableHivers.mod`), direct external/Praetorian `RACE` IDs (`1535109`–`1535117`, `5007342-Pearl Hive.mod`, etc.), or missing birth/external `CHARACTER` `RecordId`s (`71`–`73`, `105`–`229`, removed NPC/test-start templates),
- **When** `SavedHiverRecoveryPatch` (`SavedCharacters.Read` Harmony prefix) loads the save,
- **Then**
  - **Seamless legacy clone migration:** Retired `-PlayableHivers.mod` clone IDs (`34`–`40`, `68`–`70`, `100`–`224`) whose preferred base/external source race is legitimately loaded (valid `male mesh`, and `HivesExpanded.IsPresent` for HE Praetorians — guarding against broken embedded stubs like `Pearl Hive.mod`'s meshless `1535109`) and enabled migrate silently in-place onto their canonical direct race ID at info log level without triggering a false "removed or disabled mod" warning banner.
  - **Mid-campaign mod removal or toggle-off recovery:** When an external mod is uninstalled or toggled Off, missing race IDs (including `PearlExecutorRaceId` `5007342-Pearl Hive.mod`) fall back cleanly to the matching surviving built-in Hiver caste (`18960`/`18961`/`5346`/`33`/`57771`/`42031`) and missing `RecordId`s fall back to built-in PH caste templates (`12`/`10`/`11`/`13-PlayableHivers.mod`) so **100% of `CharacterStats`, `MedicalState` injuries, fitted prosthetics, and `Inventory` remain intact** (preventing `SavedPopulation`'s empty Greenlander ghost fallback), logging an error via `LogError` and posting a localized one-time recovery warning in `IWorldReady.Ready`.
  - `UserSettingsFile` reads `[Directory.GetCurrentDirectory(), AppContext.BaseDirectory]` stopping at the first existing file, validates `JsonValueKind.Object`, catches malformed JSON/IO errors safely, and `EditData`/`EditLateData` isolate per-mod faults so one broken mod never aborts loading.

### `B-28` Wholesale post-merge overhaul toggles (`UWE`, `UHM`), companion lineage parity & dev inspector (`ph-fcs`)

- **Given** any supported overhaul, patch, or external Hive mod (`Universal Wasteland Expansion`, `Ultimate Hive Mod`, `Just a Hiver Mod`, `QueenRetexture.mod`, `Praetorian fix.mod`, `Pearl Hive` + Queen/Praetorian, `Radiant Primordial Hive` + Praetorian, `Dark Hive`) is loaded alongside `PlayableHivers.mod` in either load order,
- **When** `EditData` (`QueenRetexture`, `JustAHiverModCompat`, `PraetorianFixCompat`, `ExternalHiveCompat`, `UniversalWastelandExpansionCompat`, `UltimateHiveModCompat`, `UhmPraetorianHealthCompat`) and `EditLateData` (`DialogueCompat`, `StartCompat`) execute,
- **Then**
  - **Wholesale post-FCS-merge overhaul toggles (default `true`, hidden when absent, restart required, never clamping persisted user values):**
    - **`Universal Wasteland Expansion` (`Compatibility — Universal Wasteland Expansion`):** `UseUweHiverFists` (`FISTS- hiver` `5037670`), `UseUweGasImmunity` (`Gas` on Southern Soldier & Deadhive, reverting from `BaseGameData` when Off), `UseUweHiveRebalance` (blood `35/65–90`, vision, anatomy HP/hit%, Deadhive hunger/skills across all 9 vanilla Hivers + 3 explicit Queens, reverting from clean `BaseGameData` when Off unless sibling `UseUhmHiveRebalance` is On), `UseUwePraetorianAttackSlots` (`extra attack slots = 2`), `UseUweHiverCosmeticsAndAi` (extra heads, body mask, `Leisure Objects` animations `14`, `get out of bed` AI goal `12607`), `UseUweTradeAndFactionHooks` (`DC 400000` on UWE Hive traders/bars/caravans, `The Southern Hive Exile` `5037173` starter research, and load-order-independent `Wrath of the Fog` `DC 65 == 1` Deadhive `RACE_GROUP` parity), plus opt-in `ExtendUweMechanicsToExternalHives` (**default `false`**) extending enabled universal combat/animation/AI mechanics (`FISTS- hiver`, `Leisure Objects`, `get out of bed`, Praetorian `extra attack slots = 2`) to other external playable Hive mods without altering their lineage stats. Raw foods (`Raw Meat`, `Foul Raw Meat`, `Human Teeth`, UWE `Grand Fish`/`Thinfish`, and any `item function = 15` mod raw food) are handled natively per Hive via `<Hive> → Consume raw foods (meat, teeth, fish)` (default `true`).
    - **`Ultimate Hive Mod` (`Compatibility — Ultimate Hive Mod`):** `UseUhmWeatherImmunities` (Western/Praetorian `Gas`, Southern/Praetorian `Burning`, Queens `Gas+Burning+DustStorm`, Dark `DustStorm`, Primordial `Gas+Burning` across all matching Hivers, restoring clean `BaseGameData`/source immunities when Off), `UseUhmHiveRebalance` (Queen self-healing/100 blood/100 HP/vision + wholesale Western/Southern/Deadhive/Praetorian/external stat rebalance, restoring clean `BaseGameData`, Hives Expanded Praetorian `1.0/1.1/3.0` floats, Dark Praetorian `self healing = true`, Pearl `4.0–5.0` heal/`0.15` bleed, and Primordial baselines when Off unless sibling `UseUweHiveRebalance` is On), `UseUhmPraetorianHealth` (half-HP balance), and shared `ApplyHiverQueenNaturalArmour`.
    - **`QueenRetexture.mod` (`Compatibility — Queen Retexture`):** `UseQueenRetextureStatsAndTraits` propagates organic Queen stats (`hunger 1.5`, `speed 70/140`, `bleed 0.1`, `max blood 75`), lineage blood colours, and Southern/Deadhive `severed limbs` onto `37`/`41`; `"QUEENIE!"` (`4999116`) propagates to `37`/`41`.
    - **`Praetorian fix.mod` (`Compatibility — Praetorian Fix`):** `ApplyPraetorianFixBodyMorph` propagates `./data/character/bodies/fixed_prae.bod2` onto birth-spawn Praetorian characters (`71`–`73-PlayableHivers.mod`).
    - **Companion lineage parity & hooks:** `PropagatePearlTraitsToCompanions` (`Pearl Hive`) propagates `DustStorm` immunity, `heal rate = 4.0`, and `bleed = 0.15` onto Pearl Queen & Praetorian; `PropagatePrimordialSwimToPraetorian` (`Primordial Hive`) propagates `swim speed mult = 3.0` onto Primordial Praetorian; `Radiant Primordial Hive` / `UHM` Western shopkeeper rejection lines (`5011818`, `5011824`, `5011835`) are gated with `DC 400000`; and hostile rogue Hive bandit factions (`Savage Hive` `2759716`, `Dark Reavers` `5131014`, `Steel Raiders` `5131935`, `Traitors` `5132544`) are excluded before the race fallback in `HiveLineageRegistry.TryGetNpcHive`.
  - **Dev console FCS inspector (`ph-fcs`):** `HiverFcsInspectorCommand` inspects live Hiver `RACE` records (summary, detailed fields/refs, JSON export, and `--diff` comparing unified direct-base-race records against clean `BaseGameData` and explicit Queens `33`/`37`/`41` against `57335-Newwworld.mod` / `QueenRetexture` donors).

### `B-29` Optional `MEGA All-In-One Compatibility Pack` (`3066628535`) & `Juryrigged - All Races Playable` (`3544471746`) compatibility

- **Given** `MEGA All-In-One Compatibility Pack` (`Animation - Collection Pack.mod`, Workshop `3066628535`) and/or `Juryrigged - All Races Playable` (`Juryrigged - All Races Playable.mod`, Workshop `3544471746`) are loaded alongside `PlayableHivers.mod` (alone or combined with any subset of supported Hiver mods),
- **When** `EditData` (`AnimationCollectionPackCompat`, `JuryriggedAllRacesPlayableCompat`, `ExternalHiveCompat`, `QueenRetexture`, `HivesExpanded`, `CompatRaceMechanics`) and `EditLateData` (`AnimationCollectionPackCompat.EditLateData`, `EquipmentCompat`, `CompatRaceMechanics.ReconcileHiverHeadAndShirtRules`, `DuplicateRaceChecker`) run,
- **Then**
  - **Phantom-stub isolation:** Records defined or touched solely by `Animation - Collection Pack.mod` (`Flags = 0xC040` / `0xBD00`) and/or `Juryrigged - All Races Playable.mod` (`Flags = 0xE1`) without any real owning mod present are ignored (`CompatEditSession.IsPhantomStub`), preventing false-positive detection of uninstalled external Hive lineages, companion Queen/Praetorian patches, sibling lineages (`Ashen_HIve.mod` vs `Ashen_Hive.mod`, UHM vs standalone Northern), `QueenRetexture.mod`, `UnlockedSubraces.mod`, `pru.mod`, `Hives Expanded`, and `Hiver Head Shell` (`1532526-Hiver Shell Experiment.mod`), and skipping pointless edits on phantom uninstalled armours.
  - **ACP-first real mod provenance:** When `Animation - Collection Pack.mod` loads near the top (above race, armor, and overhaul mods per Anrhaa's official load-order instructions), `EquipmentCompat` still recognizes `Hives Expanded` / `UWE` / `Just a Hiver Mod` armours overwritten onto ACP stubs for caste-template propagation, `ExternalHiveCompat` resolves each external lineage's true owning mod filename (never `"Animation - Collection Pack.mod"`), and real `Hiver Shell` providers unlock Soldier headgear cleanly.
  - **Explicit Queen animation inheritance:** `AnimationCollectionPackCompat.EditLateData` propagates `animation files` references from vanilla `57335-Newwworld.mod` (and real `QueenRetexture` donors) onto Playable Hivers' three explicit Queens (`33`, `37`, `41-PlayableHivers.mod`) deterministically and idempotently in any load order (benefiting both `Animation - Collection Pack.mod` and standalone animation mods). Deadhive `Gas` immunity added by ACP is preserved alongside live-toggled `Acid` immunity.
  - **Misordered ACP detection:** If `Animation - Collection Pack.mod` is loaded **after** any supported Hiver race, visual, equipment, or overhaul mod (causing its `Flags = 0xC040`/`0xBD00` stubs to clobber meshes/textures/stats), `AnimationCollectionPackCompat.EditData` logs an actionable error naming the clobbered mod(s) and queues a localized one-time startup warning.
  - **`Juryrigged - All Races Playable` deduplication & non-Hiver preservation:** All non-Hiver race unlocks (Cannibals, Fishmen, Skeleton variants, modded non-Hivers) remain untouched; competing Hive Queens (`57335`, `QueenRetexture`) and duplicate Hiver variants stay suppressed in character creation (`DuplicateRaceChecker == 0`), live `Playable Queens` and `Playable Praetorians` filters remain authoritative, and empty `Flags = 0xE1` stubs when loaded without ACP cause zero false positives.

---

## Settings & defaults

### Global shared settings

| SubGroup | Setting Label | Property | Type | Default | Visibility / Scope |
| --- | --- | --- | --- | --- | --- |
| `Races` | `Playable Queens` | `PlayableQueens` | `bool` | `true` | Always visible; live (`PlayableRaces.Of` + Queen starts) |
| `Races` | `Playable Praetorians` | `PlayableHivesExpandedPraetorians` | `bool` | `true` | Visible when any Hive has a Praetorian loaded; live (`PlayableRaces.Of`) |
| `Races` | `Standardize Hiver race names in character creation` | `StandardizeHiverRaceNames` | `bool` | `true` | Always visible; live (`CharacterEditorPanel.BindEditor`, `EditKind.Creation` only) |
| `Starts` | `Enable custom Hive starts` | `EnableCustomStarts` | `bool` | `true` | Always visible; live (`NewGameStart.LoadAll` / `FrontendScreens`) |
| `Starts` | `Starter Hive Buildings research` | `StarterHiveBuildingsResearch` | `bool` | `true` | Always visible; live on New Game (`StarterHiveResearchPatch`) |
| `Starts` | `Starter Hive Technology research` | `StarterHiveTechnologyResearch` | `bool` | `false` | Visible when `HiveBuildings.mod` loaded; live on New Game (`StarterHiveResearchPatch`) |
| `Starts` | `All-Hivers test start` | `EnableAllHiversTestStart` | `bool` | `false` | Always visible; live (`NewGameStart.LoadAll` / `FrontendScreens`) |
| `Blueprints` | `Sell Hive Buildings blueprint` | `SellHiveBuildingBlueprints` | `bool` | `false` | Always visible; live midgame (`VendorTables.Fetch`) |
| `Blueprints` | `Hive Buildings blueprint weight` | `HiveBlueprintWeightMultiplier` | `float` (`0.25`–`5.0`, step `0.25`) | `1.0` | Visible when `Sell Hive Buildings blueprint` is On; live |
| `Birth` | `Allow Queen births` | `AllowQueenBirths` | `bool` | `true` | Always visible; live midgame |
| `Birth` | `Allow Queen offspring` | `AllowQueenOffspring` | `bool` | `true` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Queen Praetorian births` | `AllowHivesExpandedPraetorianBirths` | `bool` | `true` | Visible when `Allow Queen births` is On & any Hive has Queen + Praetorian; live |
| `Birth` | `Queen unconscious after birth` | `QueenUnconsciousAfterBirth` | `bool` | `false` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Queen recovery duration (s)` | `QueenKnockOutSeconds` | `int` (`1`–`300`, step `1`) | `10` | Visible when `Allow Queen births` & `Queen unconscious after birth` are On; live |
| `Birth` | `Newborn unconscious after birth` | `NewbornUnconsciousAfterBirth` | `bool` | `true` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Newborn starting hunger` | `NewbornStartingHunger` | `int` (`50`–`300`, step `5`) | `175` | Visible when `Allow Queen births` is On; live midgame |
| `Birth` | `Birth cooldown (hours)` | `BirthCooldownHours` | `int` (`0`–`72`, step `1`) | `0` | Visible when `Allow Queen births` is On; live & save-persisted (`'PHB1'`) |
| `Feeding` | `Feeding efficiency` | `DeadhiveFeedingEfficiency` | `float` (`0.25`–`3.0`, step `0.25`) | `1.0` | Always visible; live midgame (`FogmenFeedSystem`) |
| `Feeding` | `Feeding speed` | `DeadhiveFeedingSpeed` | `float` (`0.05`–`3.0`, step `0.05`) | `1.0` | Always visible; live midgame (`FogmenFeedSystem`) |
| `Feeding` | `Feeding bloodspatter` | `DeadhiveFeedingBloodspatter` | `bool` | `true` | Always visible; live midgame (`FogmenFeedBloodRuntime`) |
| `Feeding` | `Feeding bloodspatter buildup` | `DeadhiveFeedingBloodspatterBuildupRate` | `float` (`0.25`–`5.0`, step `0.25`) | `1.0` | Visible when `Feeding bloodspatter` is On; live |
| `Feeding` | `Feeding bloodspatter decay` | `DeadhiveFeedingBloodspatterDecayRate` | `float` (`0.25`–`5.0`, step `0.25`) | `1.0` | Visible when `Feeding bloodspatter` is On; live |
| `Hive Factions` | `NPC Hives recognize matching player Hivers` | `NpcDeadhiveRecognizePlayerDeadhive` | `bool` | `true` | Always visible; live midgame across all mapped Hives |
| `Hive Factions` | `Allow NPC Hive recruitment` | `AllowDeadhiveRecruitment` | `bool` | `true` | Always visible; live midgame (`DialogueCondition` `400001`) |
| `Hive Factions` | `Any Hive caste can recruit` | `AnyDeadhiveCanRecruit` | `bool` | `false` | Visible when `Allow NPC Hive recruitment` is On; live midgame |
| `Compatibility — Queen Retexture` | `Use alternate Queen meshes` | `UseAlternateQueenMeshes` | `bool` | `true` | Visible when `QueenRetexture.mod` loaded; requires restart |
| `Compatibility — Queen Retexture` | `Use Queen Retexture stats & traits` | `UseQueenRetextureStatsAndTraits` | `bool` | `true` | Visible when `QueenRetexture.mod` loaded; requires restart |
| `Compatibility — Unlocked Subraces` | `Use Unlocked Subraces robotic Queen` | `UseUnlockedSubracesRoboticQueen` | `bool` | `false` | Visible when `UnlockedSubraces.mod` loaded; requires restart |
| `Compatibility — Just a Hiver Mod` | `Apply Hive Queen natural armour` | `ApplyHiverQueenNaturalArmour` | `bool` | `true` | Visible when `Just a Hiver Mod.mod` or `Ultimate Hive Mod.mod` loaded; requires restart |
| `Compatibility — Praetorian Fix` | `Apply Praetorian fix body morph` | `ApplyPraetorianFixBodyMorph` | `bool` | `true` | Visible when `Praetorian fix.mod` loaded; requires restart |
| `Compatibility — Ultimate Hive Mod` | `Apply UHM per-Hive weather immunities` | `UseUhmWeatherImmunities` | `bool` | `true` | Visible when `Ultimate Hive Mod.mod` loaded; requires restart |
| `Compatibility — Ultimate Hive Mod` | `Apply UHM Hive & Queen stat rebalance` | `UseUhmHiveRebalance` | `bool` | `true` | Visible when `Ultimate Hive Mod.mod` loaded; requires restart |
| `Compatibility — Ultimate Hive Mod` | `Normalize Praetorian HP (UHM half-HP balance)` | `UseUhmPraetorianHealth` | `bool` | `true` | Visible when `Ultimate Hive Mod.mod` & any Praetorian loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Apply UWE Hiver unarmed weapon (FISTS- hiver)` | `UseUweHiverFists` | `bool` | `true` | Visible when `Universal Wasteland Expansion.mod` loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Apply UWE Soldier & Deadhive gas immunity` | `UseUweGasImmunity` | `bool` | `true` | Visible when `Universal Wasteland Expansion.mod` loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Apply UWE Hiver stat & anatomy overhaul` | `UseUweHiveRebalance` | `bool` | `true` | Visible when `Universal Wasteland Expansion.mod` loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Apply UWE Praetorian extra attack slots` | `UseUwePraetorianAttackSlots` | `bool` | `true` | Visible when `Universal Wasteland Expansion.mod` & any Praetorian loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Apply UWE Hiver heads, Leisure anims & bed AI` | `UseUweHiverCosmeticsAndAi` | `bool` | `true` | Visible when `Universal Wasteland Expansion.mod` loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Apply UWE Hive trader & Wrath of the Fog hooks` | `UseUweTradeAndFactionHooks` | `bool` | `true` | Visible when `Universal Wasteland Expansion.mod` loaded; requires restart |
| `Compatibility — Universal Wasteland Expansion` | `Extend UWE universal mechanics to external Hive mods` | `ExtendUweMechanicsToExternalHives` | `bool` | `false` | Visible when `Universal Wasteland Expansion.mod` loaded; requires restart |
| `Pearl Hive` | `Propagate Pearl traits to Queen & Praetorian` | `PropagatePearlTraitsToCompanions` | `bool` | `true` | Visible when Pearl compat On & Queen or Praetorian loaded; requires restart |
| `Primordial Hive` | `Propagate Primordial swim speed to Praetorian` | `PropagatePrimordialSwimToPraetorian` | `bool` | `true` | Visible when Primordial compat On & Praetorian loaded; requires restart |

### Standardized per-Hive settings (`Western Hive`, `Southern Hive`, `Deadhive`, and each loaded external Hive)

External mod Hives (`Pearl Hive`, `Primordial Hive`, `Northern Hive`, `Dark Hive`, `Veil Hive`, `Eastern Hive`, `Ashland Hive`, `Feral Hive`, `Sandstorm Hive`, `Swampland Hive`, `Ashen Hive`, `Visceral Hive`, `Midland Hive`) are hidden when their source mod is absent and display an `Enable <Hive> compatibility` (`Header = true`, default `true`, restart required) master switch on their SubGroup header that hides child rows when Off.

| Setting Label (shared across all Hive SubGroups) | Western Hive | Southern Hive | Deadhive | External Mod Hives | Scope / Visibility |
| --- | --- | --- | --- | --- | --- |
| `Drone birth hunger cost` (`0`–`300`, step `5`) | `100` | `100` | **`50`** | `100` | Live; visible when `Allow Queen births` On & Hive has Queen |
| `Soldier Drone birth hunger cost` (`0`–`300`, step `5`) | `180` | `180` | **`90`** | `180` | Live; visible when `Allow Queen births` On & Hive has Queen |
| `Prince birth hunger cost` (`0`–`300`, step `5`) | `230` | `230` | **`115`** | `230` | Live; visible when `Allow Queen births` On & Hive has Queen |
| `Queen birth hunger cost` (`0`–`300`, step `5`) | `230` | `230` | **`115`** | `230` | Live; visible when `Allow Queen births` & `Allow Queen offspring` On & Hive has Queen |
| `Praetorian birth hunger cost` (`0`–`300`, step `5`) | `230` | `230` | **`115`** | `230` | Live; visible when `Allow Queen births` & `Queen Praetorian births` On & Hive has Queen + Praetorian |
| `Newborn recovery duration (s)` (`0`–`1800`, step `30`) | `600` | `600` | `300` | `600` | Live; visible when `Allow Queen births` & `Newborn unconscious after birth` On & Hive has Queen |
| `Western Hivers trade with this Hive` | `false` | `false` | `false` | `false` | Live (`DialogueCondition` `400000`) |
| `Attacked on sight` | `false` | `false` | **`true`** | `false` | Live (`AggroSystem` / `LookCensus`) |
| `Consume corpses` | `false` | `false` | **`true`** | `false` | Live (`FogmenFeedUi` / `FogmenFeedSystem`) |
| `Feed on incapacitated` | `false` | `false` | **`true`** | `false` | Live (`FogmenFeedUi` / `FogmenFeedSystem`) |
| `Acid immunity` | `true` | `true` | **`true`** | `true` | Live (`RaceData.ImmuneTo`) |
| `Consume raw foods (meat, teeth, fish)` | `true` | `true` | `true` | `true` | Restart (`Raw Meat`, `Foul Raw Meat`, `Human Teeth`, UWE `Grand Fish`/`Thinfish`, & all `item function = 15` raw foods) |

---

## Verification matrix

| Behavior ID | Data / Static Gate | Determinism Gate | Playtest / Save Gate |
| --- | --- | --- | --- |
| `B-01`–`B-03` | `--data-check`, `--list-starts`, `DirectBaseRacesTests`, `FogmenQueenStartTests`, `CreationScreenRaceNameStandardizationTests` | `meitou-tools mod-check` | Western Hive (`Hive` group)/`Southern Hive`/`Deadhive` groups separate; direct vanilla unlocks + 3 complete explicit Queens; creation-screen-only standardized names; `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen`, `The Hive Exile` start squads, locations & research |
| `B-04` | `--data-check` | `mod-check` | Building Material cost `16`; `Sell Hive Buildings blueprint` Off vs On vendor roll |
| `B-05`–`B-07` | `BirthCostSettingsTests`, `HiveSettingsAndCreationTests`, `QueenBirthModalTests` | `mod-check` | Single `Give birth` verb on living selected PH Queen opening birth modal; Drone/Soldier Drone/Prince/Queen (+ Praetorian) + Deadhive `50%` cost; failed hunger/squad safety; Queen `10s` KO toggle; `600s`/`300s` newborn KO + recruit editor open/close |
| `B-08` | `--data-check`, `--list-starts` | — | With `QueenRetexture.mod`: alternate meshes On vs Western fallback Off & hidden competing races; without `QueenRetexture.mod`: clean Western fallback |
| `B-09` | — | `mod-check` | `MEITOU_PLAYABLE_HIVERS_DEBUG=1` trace check; optional Patch integration via `OffspringHub` |
| `B-10` | `--data-check`, `HiveDialogueRecognitionTests` | `mod-check` | Southern/Deadhive Hivers (including Queens) addressed as `Hive` (never `Human`); Western Hive general & robotics shopkeepers reject when Off and trade live when On |
| `B-11` | `FogmenAcidImmunityTests` | `mod-check` | Acid rain/water/ground hurts playable Deadhive only when Off; Western/Southern Hivers unaffected; live toggle midgame |
| `B-12` | `FogmenHostilityAndRecognitionTests` | `mod-check` | NPCs attack individual Deadhive regardless of alliance (exempting NPC Deadhive/animals/contracts) without flipping relations or aggroing non-Deadhive squadmates; live toggle Off stops new hostility |
| `B-13` | `FogmenFeedingTests` | `mod-check` | Hold right-click `Feed` on corpses/incapacitated/caged; `eat` clip + `Feeding` overhead bar; incremental limb damage → hunger; save/load preserves depletion; interruption safety |
| `B-14`–`B-15` | `--data-check`, `FogmenHostilityAndRecognitionTests`, `FogmenRecruitmentDialogueTests`, `FogmenTradeRecognitionTests` | `mod-check` | NPC Deadhive spare recognized player Deadhive (not Human squadmates) while staying `-100`; recognized same-Hive Hivers trade and talk peacefully with hostile-faction same-Hive merchants/NPCs without `AttackOrder` redirects; Deadhive Prince/Queen (or any Deadhive caste when enabled) gets mirrored `<scream> (recruit)` + recruit editor join; non-Deadhive speakers never qualify |
| `B-16` | `FogmenFeedBloodTests` | `mod-check` | Feeding on a bleeding victim applies victim-coloured `bloody.png` spatter to the feeder's head/chest/arms without altering real health; dries, fades, and washes off in rain/water; live toggle Off restores native blood colour; persists across save/load (`'PHF1'` v3) |
| `B-17`–`B-18` | `PlayableRacesUnlockedCompatTests`, `EquipmentDialogueStartCompatTests`, multi-mod `--data-check` (both load orders) | `mod-check` | Zero duplicate Hiver/Queen creation entries across both load orders; non-Hiver races intact; vanilla Hive shirts wearable by Southern Hivers; saved PRU/US player Hivers normalized without losing stats/gear; NPCs untouched |
| `B-19` | `UnlockedSubracesCompatTests`, multi-mod `--data-check` | `mod-check` | Duplicate unlocks/acid/diet/AI goals ignored; robotic Queen defaults Off and opt-in applies `1535114` physiology; hidden when absent |
| `B-20` | `HivesExpandedCompatTests`, multi-mod `--data-check` | `mod-check` | Direct Western/Southern/Deadhive Praetorians (`1535109`/`1535117`/`1535116`) playable with giant stats, Soldier Plate armor, Queen Praetorian births (`71`–`73`, `230` cost), Deadhive Praetorian recognition/feeding/recruitment/acid-toggle; zero birth stubs when absent |
| `B-21` | `HiveProstheticsCompatTests`, multi-mod `--data-check` | `mod-check` | All 22 prosthetics equipable on playable Hivers/Queens/Praetorians; fitted prosthetics survive `HiverRaceSwap` & Deadhive feeding; Western Hive robotics shop honors trade toggle |
| `B-22` | `PlayableHiversLocalizationTests`, `CreationScreenRaceNameStandardizationTests`, `release_artifact.py verify`, `audit-mods.sh` | `StateHasher` language invariance (`PlayableHiversLocalizationTests`) | All 9 non-English Kenshi locales translate Mods-page settings, dynamic birth verbs, `Feed`/`Feeding`, notices, recruit mirror, mod-owned FCS records, creation-screen labels, and vanilla shopkeeper/core passthroughs; `en_GB` & unsupported locales fall back cleanly to English |
| `B-23`–`B-24` | `ExternalHivesCompatTests`, `PreReleaseAuditRegressionTests`, `HiverShellHelmetCompatTests`, `SystemAuditRegressionTests`, multi-mod `--data-check`, `--list-starts` | `mod-check` | All 13 external Hives integrated directly in-place, companion Queen/Praetorian patches, UWE/UHM Northern correlation/Titan fallback, automatic `Hiver Shell` helmet & non-Queen shirt rules, Queen natural armour, and `Praetorian fix` body morph work cleanly in both load orders with zero duplicate creation races |
| `B-25` | `BuildingModsCompatTests`, multi-mod `--data-check` | `mod-check` | `Hoser_Hive_Buildings.mod` works out of the box; `HiveBuildings.mod` (`4999122`/`4999301`) defaults Off and grants starter research via `StarterHiveResearchPatch` postfix when opted On |
| `B-26` | `DuplicateAndIncompatibleModTests` | `mod-check` | `meitou.json` declares `"incompatible": ["dxseba.queenbirthing"]` (refused by `CodeModChecks` & `ModHost` in both load orders); `QueenBirth.mod` (`3777203526`), `QueenBirthing.mod` (`3844431111`), & `DarkHiveBirthing.mod` (`3786129514`) log actionable errors + localized one-time warnings and repair `"Dark Hive DQuen"` to `"Dark Hive Queen"`; `1910886039` deduplicates cleanly while keeping NPC armor loadouts |
| `B-27` | `SavedHiverRecoveryAndSerializationTests`, `SystemAuditRegressionTests`, `PerHiveBehaviorAndGeneralRecruitmentTests`, `PreReleaseAuditRegressionTests` | `mod-check` | Seamless legacy clone migration (`34`–`40`/`68`–`70`/`100`–`224` without false warnings), mid-campaign mod-removal recovery (including `PearlExecutorRaceId`, broken embedded-stub guard, and missing `RecordId` fallback) with 100% stats/injuries/prosthetics/inventory intact; `UserSettingsSnapshot` & `EditData`/`EditLateData` fault isolation; `PHB1`/`PHF1` 512 caps; API v4 `ModInterface.OpenScreen`/`IOrderTaker`/`ModClip` |
| `B-28` | `UniversalWastelandExpansionCompatTests`, `UltimateHiveModCompatTests`, `CompanionAndOverhaulUpliftTests`, `DuplicateAndFallbackProviderTests`, `HiverShellHelmetCompatTests`, `RawFoodsDietTests`, `HiverFcsInspectorCommandTests`, `SystemAuditRegressionTests`, `PreReleaseAuditRegressionTests`, multi-mod `--data-check` | `mod-check` | Wholesale post-merge UWE/UHM/JHM/QueenRetexture/PraetorianFix/Pearl/Primordial toggles (all default `true`, `ExtendUweMechanicsToExternalHives` default `false`), automatic `Hiver Shell` helmet & non-Queen shirt rules, per-Hive `Consume raw foods (meat, teeth, fish)`, `BaseGameData` opt-out reversal with sibling-overhaul isolation & HE Praetorian float restore, duplicate/fallback provider chains, UWE & Primordial Western trade `DC 400000` gating, Deadhive `DC 65` group parity across all unlockers, `ph-fcs` dev console inspector, rogue/non-Hive faction exclusions, and NPC Queen campaign invariance |
| `B-29` | `AnimationCollectionPackAndJuryriggedCompatTests`, `PlayableHiversLocalizationTests`, real-Workshop `--data-check` | `mod-check` | ACP & Juryrigged phantom-stub isolation (zero false-positive external Hives, companion patches, `QueenRetexture`, or `Hiver Shell`), ACP-first equipment/provenance preservation, explicit Queen `animation files` inheritance, Deadhive `Gas`+`Acid` immunity, misordered ACP load-order `LogError` + localized startup notice, and Juryrigged non-Hiver preservation + Hiver deduplication in both load orders |

---

## Mod-page feature derivation

| Behavior IDs | Distilled `README.md` Feature |
| --- | --- |
| `B-01`, `B-02` | Playable `Western Hive`, `Southern Hive`, and `Deadhive` across separate race groups with Worker, Soldier Drone, Prince, and Queen castes; playable Queens are organic (`is robot = false`, hunger bar, `60–90` speed range) so they match other Hivers and have a proper hunger mechanic for birthing. |
| `B-03`, `B-04`, `B-25` | `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen` (Fog Islands), and `The Hive Exile` starts plus `Hive Buildings` research (`16` Building Materials), optional vendor blueprints, and built-in compatibility with `Hive Buildings` (`HiveBuildings.mod`) and `Hoser's Hive Buildings`. |
| `B-08`, `B-17`–`B-21`, `B-23`, `B-24`, `B-26`, `B-27`, `B-28`, `B-29` | Built-in, load-order-independent compatibility with 26 Hiver Workshop mods & patches (including `Pearl Hive`, `Radiant Primordial Hive`, `Northern Hive Race`, `Dark Hive`, `Veil Hive`, `Hive Life`, `Ashen Hive`, `Visceral Hive`, `Universal Wasteland Expansion`, `Ultimate Hive Mod`, `Just a Hiver Mod`, `Praetorian fix`, `Hives Expanded`, `Hive Prosthetics`, `QueenRetexture.mod`, `Playable Races Unlocked`, `Unlocked Subraces`, `MEGA All-In-One Compatibility Pack`, and `Juryrigged - All Races Playable`), with per-Hive settings, mid-campaign mod-removal save recovery, and incompatible RE_Kenshi DLL detection. |
| `B-05`, `B-06`, `B-07` | Hold right-click Queen births (Drone, Soldier Drone, Prince, Queen, plus giant Praetorian wherever that Hive has one) with per-Hive per-caste hunger costs (Deadhive defaults to 50%), native recruit editor handoff, and optional Queen KO. |
| `B-01`, `B-11`, `B-28` | Expansive per-Hive raw foods diets (`Raw Meat`, `Foul Raw Meat`, `Human Teeth`, UWE/modded raw fish, and `item function = 15` raw foods) and non-destructive Hive weather/acid immunities across all port-owned Hiver races, with per-Hive live bidirectional acid immunity toggles. |
| `B-09` | `OffspringHub` extension hook for downstream offspring mods. |
| `B-10`, `B-18` | Fixes `/RACENAME/`, `/RACENAMEHIVE/`, and vanilla Deadhive dialogue recognition plus vanilla/mod Hive equipment compatibility, with per-Hive live toggles controlling whether Western Hive general & robotics shops trade with each Hive. |
| `B-12`, `B-13`, `B-14`, `B-15`, `B-16` | Standardized live per-Hive gameplay options (lore-accurate Deadhive defaults): predatory feeding on corpses and incapacitated/restrained victims (with `ModClip` eating animation, overhead progress bar, victim-coloured feeding bloodspatter shader, real body degradation, and efficiency/speed scaling), per-Hive attack-on-sight, generalized same-Hive NPC recognition, and guarded same-Hive NPC recruitment. |
| `B-22` | Full localization across all 9 non-English Kenshi Steam languages (`## Languages`) covering Mods-page settings, menus, notices, races, starts, research, and vanilla shopkeeper dialogue passthrough. |
