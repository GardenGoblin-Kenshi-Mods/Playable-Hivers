![Playable Hivers](assets/Playable_Hivers_readme_banner.png)

# Playable Hivers - A Meitou Client mod for Kenshi

Play as Hive, Southern Hive, and Fogmen — including organic Queens who give birth directly into your squad. Hold right-click a selected Queen for Give birth actions; pair with Workshop Southern Hive Queen and Fog Queen for Southern/Fog Queen visuals.

## Features

- Makes `Hive`, `Southern Hive`, and `Fogmen` playable in separate race groups with matching Worker, Praetorian, Prince, and organic Queen races.
- Adds `Exiled Queen` and `Exiled Troupe` starts alongside `The Hive Exile` (all starting with Hive Buildings research, Storm House, and 16-material hive structures).
- Optionally sells the `Hive Buildings` blueprint across town and caravan vendors via a live Mods-page toggle (Off by default).
- Hold right-click a selected player Queen for four `Give birth:` actions (`Drone`, `Praetorian`, `Prince`, `Queen`) into your current squad, with caste/Fog hunger scaling (`1/3×` for Fogmen) and failed-spawn hunger protection.
- Opens the in-play recruit editor once newborns spawn, with timed newborn unconsciousness (`600s` / `300s` Fog) and a live toggle for the Queen's `10s` post-birth KO.
- Recommends Workshop `QueenRetexture.mod` (Southern Hive Queen and Fog Queen, item `1737749536`) ahead in the load order for Southern/Fog Queen visuals via **Compatibility → Use alternate Queen meshes** (cleanly falls back to Western Queen visuals when absent).
- Grants all port-owned Hiver races Raw Meat / Foul Raw Meat diets and Hive Worker weather/acid immunities, plus an `OffspringHub` hook for the optional **Playable Hivers × Kenshi Kids Patch**.

## Screenshots

Screenshots live under `assets/screenshots/`.

![Screenshot placeholder](assets/screenshots/placeholder_1080p.png)

## Installation

1. Download the latest `PlayableHivers-<version>.zip` archive from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases/latest).
2. Extract the archive to get the `PlayableHivers/` folder (containing `PlayableHivers.mod`, `meitou.json`, and `PlayableHivers.dll`).
3. Verify the SHA-256 checksums of `PlayableHivers.dll` and `PlayableHivers.mod` against the **Package checksums (SHA-256)** table in the release notes:
   - **Linux:** `sha256sum PlayableHivers/PlayableHivers.dll PlayableHivers/PlayableHivers.mod`
   - **macOS:** `shasum -a 256 PlayableHivers/PlayableHivers.dll PlayableHivers/PlayableHivers.mod`
   - **Windows (PowerShell):** `Get-FileHash PlayableHivers\PlayableHivers.dll, PlayableHivers\PlayableHivers.mod -Algorithm SHA256`
4. Move or symlink the `PlayableHivers/` folder into your Kenshi `mods/` directory (used by Meitou Client) so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod`:
   - **Linux / macOS symlink:** `ln -s /path/to/PlayableHivers "<Kenshi>/mods/PlayableHivers"`
   - **Windows symlink (PowerShell):** `New-Item -ItemType SymbolicLink -Path "<Kenshi>\mods\PlayableHivers" -Target "C:\path\to\PlayableHivers"`
5. Enable `PlayableHivers.mod` in the Meitou Launcher (or add `PlayableHivers.mod` to `<Kenshi>/data/mods.cfg`) and launch Meitou Client.

## Requirements

- **[Meitou Client](https://github.com/VlcekM/MeitouClient)** (latest compatible build for `>=0.22.2 <0.23.0`)
- Recommended: **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, Workshop `1737749536`) — load ahead of `PlayableHivers.mod` for Southern/Fog Queen visuals (optional at runtime; falls back to Western Queen visuals if absent).

### Optional Compatibility Layers

- **[Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)** — optional compatibility patch; provides Southern/Fog/Queen child counterparts and child births when Kenshi Kids is also installed.

## AI disclosure

This mod is designed, architected, and reviewed by me, but much of the code is AI-generated. Documentation and supporting development tools also contain AI-generated content. <u>**This mod does not contain any AI generated art, models, prose, or audio.**</u>

I respect the strong feelings surrounding AI and deeply share the concerns about its impact on artists, workers, communities, and the environment. These are important issues that require meaningful action; I encourage those who feel strongly about these issues to push for protections and accountability through their communities, local, and national governments.

For me AI is a tool that makes creative projects like this more accessible. I work a demanding job, and AI allows me to put my 14 years of software development experience and love for these games toward bringing ideas I'd like to see in the game to life. Without it, many of these ideas would likely remain just that. I'm glad to be able to share them, and I hope you enjoy them too.

## Documentation

- `docs/behaviors.md`: authoritative behavior & feature specification (testing North Star).
- `docs/package.md`: packaging, staging, load order, and debug trace.
- `docs/source-behavior.md`: inspected source behavior.
- `docs/implementation-notes.md`: port mapping, design decisions, and runtime invariants.
- [Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch) ([ownership contract](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch/blob/main/docs/ownership.md)): optional Kenshi Kids integration.
- `AGENTS.md`: mod-local agent guidance for AI coding assistants.

## License

This mod is licensed under the GNU General Public License v3.0 (GPLv3). See [`LICENSE`](LICENSE) for the full text.
