# Playable Hivers — package, staging, and debug

## Acceptance brief

Authoritative player-visible behaviors, exact balance numbers, settings, and the verification matrix live in [`docs/behaviors.md`](behaviors.md). Port mapping and runtime contract details live in [`docs/implementation-notes.md`](implementation-notes.md).

## Package

- **Classification:** Meitou `apiVersion: 2` data + C# code mod (clean-room port of `Queen Start with Birthing`; does not load or require `QueenBirth.mod` or RE_Kenshi DLLs).
- **Compatible range:** `>=0.22.2 <0.23.0` (`meitou.json`).

### Requirements & dependencies

1. **[Meitou Client](https://github.com/VlcekM/MeitouClient)**: matching `gameVersion` `>=0.22.2 <0.23.0`.
2. Recommended: **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, Workshop item `1737749536`) ahead of `PlayableHivers.mod` for distinct Southern/Fog Queen visuals (gracefully falls back to Western Hive Queen visuals when absent).
3. Optional: **[Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)** when running alongside `Kenshi Kids`.

Staging load order (`tools/stage.sh` writes `out/staging/mods.cfg` and symlinks only `PlayableHivers`, never `QueenRetexture`):

```text
QueenRetexture.mod
PlayableHivers.mod
```

### Build and stage

Uses a disposable symlink and `out/staging/mods.cfg` only; never edits a player's live `data/mods.cfg` or Workshop folders:

```bash
export MEITOU_CLIENT_ROOT=/path/to/MeitouClient
export KENSHI_PATH=/path/to/Kenshi
./tools/package.sh
./tools/stage.sh
```

Package folder `out/PlayableHivers/` contains `PlayableHivers.mod`, `meitou.json`, and `PlayableHivers.dll`. Release zips and SHA-256 checksums are produced by `./tools/archive-package.sh` and `./tools/package-checksums.sh` against `.github/meitou-client.ref`.

Run a data load check:

```bash
dotnet run -c Release --project "$MEITOU_CLIENT_ROOT/src/Meitou.Game" -- \
  --mods-cfg "$(pwd)/out/staging/mods.cfg" --data-check
```

## Debug trace

Set `MEITOU_PLAYABLE_HIVERS_DEBUG=1` before launching Meitou to log birth requests, spawn IDs, editor queue/open/close, and post-editor KO commands as `mod       playable-hivers:` lines in Meitou's `log.txt`. Never posts player-facing diagnostic messages.
