# Playable Hivers — implementation notes

## Design

Classification: Meitou C# code mod. The original plugin behavior needs UI actions, a deterministic simulation command, player-squad spawning and medical-state updates; FCS data and supported file rebinds cannot express those operations.

`PlayableHivers` does not load or call the original DLL or data file. It uses Meitou code-mod API 2 and emits its own clean-room FCS records for the Queen, offspring, squad and start.

## Mapping

| Original behavior | Meitou implementation |
| --- | --- |
| Native inventory-window button | Four rows in a player Queen's standard hold-right-click menu. |
| Native popup with disabled affordability buttons | The four rows always queue a command; simulation-time validation rejects insufficient hunger and shows a message. |
| Direct native factory spawn | `PopulationSystem.SpawnIntoPlayerSquad`, which keeps Meitou's player-squad, faction-size, walkability and unique-character invariants. |
| Native medical updates | `MedicalState.Hunger`, `MedicalState.KnockOut`, `TaskStart.Stand` and zero velocity in the command system's serial input phase. |
| Native one-frame editor opening | Harmony on `PlayerInterface.DrawGameUi` / `CharacterEditorPanel.CloseEditor` opens Meitou's in-play recruit editor once the newborn is in the published snapshot and queues the post-editor KO. |
| Native Options MODS checkbox and Windows settings file | Mods-page `Sell Hive Buildings blueprint` (Off by default) gates rare vendor rolls; Mods-page `Queen unconscious after birth` (On by default) gates the Queen's 10s KO; every successful birth still opens the recruit editor. |
| Southern / Fog Queen alternate looks | Packaged Queens are Western Hive Queen visual clones. Required Workshop `QueenRetexture.mod` loads first; data-phase rebind when Mods **Compatibility → Use alternate Queen meshes** is On (default; hidden if that mod is missing). Staging lists the Workshop mod by name — no softlink. |
| Source editor pre-open unpause and speed reset | Not implemented; the normal Meitou in-play editor controls pause state. |
| GameWorld hook | `BirthSystem`, registered after `PlayerSystem`, sees the same ordered command list and applies only `QueenBirthCommand` inputs. |

## Runtime contract

- **Implemented** — Optional `OffspringHub` / `IOffspringProvider`: after `Birth.Of` resolves hunger and KO from `QueenProfile`, a registered provider may replace the spawn CHARACTER id and set `SuppressTimedNewbornKnockOut` to skip PH spawn/post-editor timed KO (Playable Hivers × Kenshi Kids Patch: Infant stage owns unconsciousness). `INewbornBirthObserver` runs after a successful spawn (Patch `TryAttach`). Zero providers ⇒ adult offspring + timed KO as before.
- **Implemented** — The UI and simulation recognize only the three port-owned Queen races, then verify player ownership, living medical state and current squad before acting. Each Queen produces matching western, southern or fog Worker, Praetorian, Prince or Queen offspring.
- **Implemented** — Birth rows appear only in the context menu of a selected Queen. A right-click on an unselected Queen therefore retains the normal interaction rows for the selected character.
- **Implemented** — Hive and Southern Hive births cost Drone 1.00, Praetorian 1.80 and Prince or Queen 2.30 hunger. Fogmen births cost one third of those values (0.33, 0.60 and 0.77); each unprefixed menu row derives its value from that shared cost, so the Fog Queen option is shown as 77. Fog newborns stay unconscious for 300 seconds rather than 600. Praetorian uses the matching hive type's base Soldier Drone race.
- **Implemented** — Every generated Hiver RACE copies the base Hive Worker's weather-immunity fields and explicitly lists Raw Meat and Foul Raw Meat as special food. This keeps all new subraces and Queens protected from acid and able to eat both items.
- **Implemented** — Mods-page **Birth → Queen unconscious after birth** (On by default) gates the Queen's 10-second KO after a successful birth; Off leaves her conscious. Live midgame reads via `SettingsBridge`.
- **Implemented** — A successful birth knocks the newborn out immediately for the hive's configured duration (600s Western/Southern, 300s Fog), matching the original QueenBirth plugin, then queues the in-play recruit editor. The request remains pending until the host has published that character and no other character editor is open, then opens in recruit mode like a newly recruited ally.
- **Implemented** — When that editor closes, a Harmony prefix on `CloseEditor` queues a serial knockout that re-applies the same duration (so confirming the look does not leave the newborn standing).
- **Implemented** — One blueprint-only `Hive Buildings` research unlocks all six hive buildings. FCS adds it to construction goods, adventure shop (and low-food variant), rare blueprints, hive, and Hiver caravan survival/mats vendor lists at uncommon weights. `VendorTables.Fetch` is patched so the Mods-page toggle (default Off) strips or restores that entry on each fetch; already-rolled shop stock is untouched.
- **Verified** — Spawn failure leaves hunger and knockout state unchanged. This is a deliberate Meitou safety rule; the original calls its factory after charging the cost and does not check the game-side capacity constraints exposed by Meitou.
- **Verified** — The code uses no random values, does not keep mutable system state and applies entirely during serial inputs, so it is designed for repeatable state hashes.
- **Implemented** — With `MEITOU_PLAYABLE_HIVERS_DEBUG=1`, the mod writes its birth/editor/KO transition trace to Meitou's `log.txt`; this is off by default and never posts player-facing messages.
- **Implemented** — `IModDataPhase` QueenRetexture compatibility (required Workshop dependency): when `1535101-QueenRetexture.mod` / `1535099-QueenRetexture.mod` are in the merged load order, those races are set non-playable so they do not duplicate Southern Hive / Dead Hive editor entries without birth support. When Mods **Compatibility → Use alternate Queen meshes** is On (default), Southern (`37-PlayableHivers.mod`) and Fog (`41-PlayableHivers.mod`) Queen body mesh/skin paths and head lists are rebound from those races. Off leaves the packaged Western Queen appearance. The Compatibility row is hidden if QueenRetexture is not loaded. Restart required after changing the toggle. Staging lists `QueenRetexture.mod` by name and does not softlink its Workshop folder.

## Generated package

`tools/package.sh` creates an ignored package folder containing:

```text
PlayableHivers.mod
meitou.json
PlayableHivers.dll
```

The FCS file is generated from the source packager. It extends the existing Hive group with its organic Queen, adds southern and fog race groups with matching offspring and Queens, plus the squad-template and `Exiled Queen` / `Exiled Troupe` start records. It also emits one blueprint-only `Hive Buildings` research (all six hive buildings), sets those buildings' `build materials` to Storm House's 16, merges that research into the surveyed town/caravan vendor lists, and grants `_Default Start`, `Small House` (Storm House), and Hive Buildings to Exiled Queen, Exiled Troupe, and The Hive Exile. Exiled Queen starts with an attendant Worker Drone; Exiled Troupe starts with Worker + Praetorian + Prince; both whitelist every adult Hive, Southern Hive, and Fogmen form. The Hive Exile keeps vanilla western adults and gains Queen + Southern/Fog adults from this package (child forms are appended by Kenshi Kids / the Patch into Children groups only). `tools/stage.sh` stages that package only through a symlink beneath the local Kenshi `mods/` directory and emits a separate `mods.cfg`; it never edits the player's regular mod list.

The package generator keeps the existing playable `Hive` group western-only and adds its port-owned organic Hive Queen to it. It also strips Southern / Deadhive NPC races that Workshop mods such as Faces+ merge into western Hive, and removes Hiver Expansion's extra Hive member, so Hive stays Worker / Soldier / Prince + Queen. Southern Worker, Praetorian, Prince and Queen replace the vanilla NPC members of `Southern Hive` (`1533856-rebirth.mod`) — the base "Hive * South Hive" races are removed from that group so they are not duplicated beside the playable clones — and a new `Fogmen` group holds Fog forms. Each port Queen clones the base Western Hive Queen mesh and skins; Southern and Fog offspring use their distinct installed base race records. When Workshop `QueenRetexture.mod` is present, the data phase always hides that mod's own playable Queens and strips them from race groups (they are not birth-capable and would otherwise occupy a second Southern Hive / Dead Hive editor slot), then optionally rebinds hive-colored body textures and heads onto Playable Hivers' Queens. Queen speed is set to 60–90 from Athletics 0–100, slower than ordinary Hivers while faster than the original Queen's 20–30. Existing base-game races retain their original records and are untouched; they simply leave the Southern Hive editor group.

The base Hive Queen sets `is robot=true`; its player-start replacement is organic, so its Hunger row and ordinary medical behavior remain visible and the birth mechanic's hunger cost is player-readable.

## Validation plan

1. Build the package from source (no QueenRetexture packaging / softlink dependency — Workshop item must already be installed).
2. Stage the package and use the disposable configuration for `--data-check` (mods.cfg lists QueenRetexture.mod then PlayableHivers.mod).
2b. With required `QueenRetexture.mod` ahead of Playable Hivers, `--list-starts` logs Southern/Fog Queen rebinds when the Compatibility toggle is On; with the toggle Off it logs Western Hive Queen fallback.
3. Start the `Exiled Queen` scenario through the staged configuration and verify Meitou loads the code mod, `_Default Start`, Small House, and Hive Buildings are researched, and the starting squad has Queen plus Worker Drone.
4. Confirm Small Shack, Storm House, and hive buildings appear in the build menu; hive buildings cost 16 Building Materials.
5. With **Sell Hive Buildings blueprint** Off, confirm town/caravan shops do not offer it; turn On, refresh or visit new vendors, and confirm a rare Hive Buildings blueprint can appear. Toggle Off again and confirm later rolls stop offering it without clearing already-stocked shops.
6. In a fresh scenario, hold right-click on a player Queen, perform each birth and verify the subtype, menu cost, squad membership, spawn position, newborn hunger, both KO timers and the queued recruit editor.
7. Confirm insufficient hunger does not change the world and a full or invalid squad reports failure without charging the Queen.

No automated test was added because the factory rules require the user's explicit approval before adding test cases.
