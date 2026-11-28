# Playable Hivers — implementation notes

Mod-specific architectural decisions, clean-room port mapping, and internal invariants for `Playable Hivers`. Authoritative behavioral scenarios live in [`docs/behaviors.md`](behaviors.md); shared `IModDataPhase` cloning and code-mod conventions live in Factory `docs/data-phase-stub-pattern.md` and `docs/code-mod-patterns.md`.

## Classification & clean-room design

- **Classification:** Meitou `apiVersion: 3` data + C# code mod (`PlayableHivers.mod` + `PlayableHivers.dll`). Does not load or call the original RE_Kenshi `QueenBirth.dll` or `QueenBirth.mod` (`docs/source-behavior.md`).
- **CI-safe two-stage `.mod` + `IModDataPhase` cloning:** `tools/Program.cs` emits 9 `playable = true` stub `RACE` records (`33`–`41-PlayableHivers.mod`), pure `Flags = 1` merges (`Hive`, `Southern Hive`, `The Hive Exile`, 6 building cost overrides, 7 vendor blueprint lists), and wholly mod-owned characters/squads/starts/research (`10`–`49-PlayableHivers.mod`) with **zero `KENSHI_PATH` dependency**. At runtime, `HiverRaceData.Populate` clones full fields from clean `LoadOrder.BaseGame(install)` in `StringComparer.Ordinal` order, applies Hive weather immunities + Raw/Foul Raw Meat diets, and marks all three Queens organic (`is robot = false`, speed `60–90`).
- **Debug env:** `MEITOU_PLAYABLE_HIVERS_DEBUG=1`.

## Original → Meitou mapping

| Original behavior | Meitou implementation |
| --- | --- |
| Native inventory-window button | Four rows in a player Queen's hold-right-click menu (`QueenBirthUi`). |
| Popup with disabled affordability buttons | Menu rows always queue `QueenBirthCommand`; serial `BirthSystem.Inputs` checks hunger/squad and posts an explanatory message on failure without charging hunger or knocking out the Queen. |
| Direct native factory spawn | `PopulationSystem.SpawnIntoPlayerSquad`, preserving player-squad, faction-size, walkability, and unique-character invariants. |
| Native medical updates | `MedicalState.Hunger`, `MedicalState.KnockOut`, `TaskStart.Stand`, and zero velocity inside serial `Inputs`. |
| Native one-frame editor opening | `BirthEditorGate` (`ConcurrentQueue` + `PlayerInterface.DrawGameUi` postfix + `CharacterEditorPanel.CloseEditor` prefix queueing `NewbornKnockOutCommand`). |
| Native checkbox / Windows config | Mods-page `SellHiveBuildingBlueprints` (Harmony postfix on `VendorTables.Fetch`), `QueenUnconsciousAfterBirth` (live via `SettingsBridge`), and `UseAlternateQueenMeshes` (read from `meitou.user.json` during `IModDataPhase`, restart required). |
| Source editor pre-open unpause / speed reset | Intentionally omitted; Meitou's in-play recruit editor owns pause state. |

## Internal invariants

1. **Extension contract (`OffspringHub` + `IModDependents`):** `PlayableHiversMod.Offspring` allows downstream mods (`Playable-Hivers-Kenshi-Kids-Patch`) to override spawned `CHARACTER` IDs (`IOffspringProvider`), suppress PH's timed newborn KO (`SuppressTimedNewbornKnockOut`), and observe spawns (`INewbornBirthObserver`), while `DependentFailed(string modId)` unregisters failing dependents automatically.
2. **Optional `QueenRetexture.mod` compatibility:** When `1535101` / `1535099-QueenRetexture.mod` are present, `QueenRetextureAssets.HideCompetingQueens` always sets them non-playable and strips them from all `RACE_GROUP`s so unbirthable workshop Queens do not duplicate Southern/Fog entries; when `UseAlternateQueenMeshes` is On, Southern (`37`) and Fog (`41`) reuse `HiverRaceData`'s pending `FcsRecord` edits to copy meshes, skins, and head pools. When `QueenRetexture.mod` is absent, `HiveSettings.QueenRetextureAvailable = false` hides the Compatibility toggle and clamps `UseAlternateQueenMeshes = false` before and after `context.AddSettings`.
3. **Organic Queens (`is robot = false`):** Base `57335-Newwworld.mod` sets `is robot = true`; Playable Hivers overrides all three Queens to organic so Hunger and medical rows remain player-visible for birth costs.
4. **Starts & building costs:** `Exiled Queen` (`15`), `Exiled Troupe` (`49`), and `The Hive Exile` (`1533657-rebirth.mod`) all receive `_Default Start`, `Small House`, and `Hive Buildings` (`47`), while `Faces+` / `Hiver Expansion` NPC leakage is stripped from western `Hive` (`42901-rebirth.mod`).
5. **Racial word swaps & live Western Hive trade toggle:** Pure `Flags = 1` merges append `34-PlayableHivers.mod` (`Southern Hive`) and `38-PlayableHivers.mod` (`Fogmen`) to `target race` on `43342-rebirth.mod` (`/RACENAME/` → `Hive`) and `47135-Dialogue.mod` (`/RACENAMEHIVE/` → `Hiveless` / `no-hive`); `DialogueDatabase.RaceMatches` expands by `RACE_GROUP` to cover all Southern/Fog castes including Queens. Shopkeeper rejection lines `51`–`54-PlayableHivers.mod` attach to `43329`/`43349-rebirth.mod` and `96223`/`96266-__Southern hive.mod`, gated on custom `DialogueCondition` `400000` (`50-PlayableHivers.mod`, `HiveDialogueConditions.WesternHiveRejectsOtherHivesCode`), which reads `SettingsBridge.LiveWesternHiversTradeWithOtherHives()` live midgame (default `false` → reject).

## Validation

See [`docs/behaviors.md`](behaviors.md#verification-matrix) and Factory `docs/testing.md` (`--data-check`, `--list-starts`, `meitou-tools mod-check`, and scripted playtests under `MEITOU_PLAYABLE_HIVERS_DEBUG=1`).

## Build provenance & reproducibility

- **Deterministic Release + embedded PDB:** `src/PlayableHivers.csproj` builds `Release` (`Optimize=true`) with `Deterministic=true`, `ContinuousIntegrationBuild=true`, `DebugType=embedded`, `EmbedAllSources=true`, and .NET 11 SDK Source Link (`PublishRepositoryUrl=true`, `RepositoryUrl=https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers`, plus offline `SourceRoot` fallback when `EnableSourceControlManagerQueries=false`).
- **Offline Nix build:** `flake.nix` + `flake.lock` + `nix/deps.json` pin `nixpkgs`, `dotnetCorePackages.sdk_11_0`, `MeitouClient` (`>=0.24.0`), and every NuGet package so CI and local Linux/WSL2 builds run offline inside Nix's sandbox (`sandbox = true`). Keep packaging free of `KENSHI_PATH` dependencies so CI succeeds on Linux runners.
- **Non-circular manifests & attestations:** `tools/archive-package.sh` builds a deterministic ZIP (fixed `1980-01-01` timestamps, sorted POSIX paths, normalized permissions) and emits `.contents.sha256` and `.zip.sha256`. Release CI scans `PlayableHivers.binlog` via `tools/check-binlog-secrets.sh` and attests both `PlayableHivers.dll` and `PlayableHivers-<version>.zip` with `actions/attest-build-provenance@v2` without modifying either file afterward.
