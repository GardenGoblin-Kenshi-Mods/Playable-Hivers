# Playable Hivers — package, debug, acceptance

## Acceptance brief

- The base `Hive` group is western-only (Worker / Soldier / Prince) plus its organic Hive Queen. Southern Hive and Fogmen are separate selectable groups with their matching Worker Drone, Praetorian, Prince and organic Queen — no Southern/Fog duplicates inside Hive.
- `Exiled Troupe` starts with a Worker, Praetorian and Prince; character creation may use any adult Hive, Southern Hive, or Fogmen form. **The Hive Exile** gets the same adult Queen + Southern/Fog palette (vanilla already lists western Worker/Soldier/Prince). With Kenshi Kids + the Patch, child forms are selectable too — under **Hive Children** / **Southern Hive Children** / **Fogmen Children**, not mixed into the adult groups.
- `Hive Buildings` is one research that unlocks the commune hut, queen hut, doors, and throne. Exiled Queen and The Hive Exile start with `_Default Start`, `Small House` (Storm House), and Hive Buildings — normal starter buildings, Storm House, and hive options. Hive buildings cost 16 Building Materials each, matching Storm House.
- Mods page option **Sell Hive Buildings blueprint** (Off by default): when On, a rare purchasable Hive Buildings blueprint can appear in town construction / adventure / rare-blueprint shops and on some Hiver caravans. Toggle midgame; only new or refreshed vendor rolls change.
- Mods page option **Birth → Queen unconscious after birth** (On by default): when On, a successful birth knocks the Queen out for 10 seconds; when Off, she stays conscious. Toggle midgame; applies to the next birth.
- Required Workshop dependency `Southern Hive Queen and Fog Queen` (`QueenRetexture.mod`, item `1737749536`) must load ahead of Playable Hivers. Mods page **Compatibility → Use alternate Queen meshes** defaults On and copies that mod's Southern/Fog body textures and heads onto Playable Hivers' matching Queens; Off keeps every Queen on the Western look. Restart after changing the toggle. QueenRetexture's own playable Queens are hidden so character creation uses only Playable Hivers' Southern Hive / Fogmen Queens (which have birth actions).
- The Exiled Queen start begins with the Queen plus an attendant Worker Drone; character creation may use any adult Hive, Southern Hive, or Fogmen race (Worker, Praetorian/Soldier, Prince, and Queen). With Kenshi Kids + the Patch, child forms are selectable on Exiled Queen, Exiled Troupe, and The Hive Exile.
- A player-controlled port Queen creates Worker, Praetorian, Prince or Queen offspring matching her own hive type in her current player squad.
- Hive and Southern Hive births cost 1.00 hunger for a Drone, 1.80 for a Praetorian and 2.30 for a Prince or Queen. Fogmen births cost one third: 0.33, 0.60 and 0.77 hunger; their unprefixed Queen menu row correctly shows 77.
- Every port-owned Hiver race and Queen can eat Raw Meat and Foul Raw Meat, and inherits the base Hive Worker's weather-immunity fields, including acid protection.
- A successful birth knocks out the Queen for 10 seconds when **Queen unconscious after birth** is On. The newborn starts at 1.75 hunger and is knocked out immediately for 600 seconds (300 seconds for Fogmen); closing the recruit editor re-applies that knockout. A registered `IOffspringProvider` may suppress that timed newborn KO (used by the Playable Hivers × Kenshi Kids Patch so the Infant childhood stage owns unconsciousness).
- Once the newborn reaches the game snapshot, its in-play recruit editor opens so its player can set its name and appearance.
- The generated package contains clean-room character, squad and start records, so it does not require `QueenBirth.mod`.

## Package

Classification: Meitou-native RE_Kenshi code port.

### Requirements & dependencies

1. **[Meitou Client](https://github.com/VlcekM/MeitouClient)**: Meitou code-mod API 2, compatible Meitou range `>=0.22.2 <0.23.0` (see `meitou.json`).
2. **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, item `1737749536`) ([Nexus Mods placeholder](https://www.nexusmods.com/kenshi/mods/placeholder)) — **required**; listed first in the disposable load order.
3. Optional: [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch) when running alongside Kenshi Kids.

Load order:

```text
QueenRetexture.mod
PlayableHivers.mod
```

Build and stage on Linux:

```text
export MEITOU_CLIENT_ROOT=/path/to/MeitouClient
./tools/package.sh
export KENSHI_PATH=/path/to/Kenshi
./tools/stage.sh
```

`stage.sh` creates only `Kenshi/mods/PlayableHivers` as a symlink to ignored factory output and writes an ignored disposable `out/staging/mods.cfg` that names `QueenRetexture.mod` then `PlayableHivers.mod`. It never softlinks QueenRetexture, and never changes `data/mods.cfg`, Workshop downloads, or saves.

## Debug

Set `MEITOU_PLAYABLE_HIVERS_DEBUG=1` before launching Meitou to log the birth request, spawned record, editor queue/open/close and post-editor KO command as `mod       playable-hivers:` lines in the game executable's `log.txt`. It is off by default and does not show in-game messages.

Run a data load check:

```text
dotnet run -c Release --project "$MEITOU_CLIENT_ROOT/src/Meitou.Game" -- \
  --mods-cfg "$(pwd)/out/staging/mods.cfg" --data-check
```
