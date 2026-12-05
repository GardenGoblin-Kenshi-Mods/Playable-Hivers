![Playable Hivers](assets/Playable_Hivers_readme_banner.png)

<p align="center"><a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3849826856">Steam Workshop</a> · <a href="https://www.nexusmods.com/kenshi/mods/2318">Nexus Mods</a></p>

<p align="center"><a href="https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/">Mod Wiki</a></p>

# Playable Hivers - A Meitou Client mod for Kenshi

Play as Western Hive, Southern Hive, and Deadhive — including organic Queens who give birth directly into your squad, with built-in compatibility for major Hiver Workshop mods.

## Features

- Makes `Western Hive`, `Southern Hive`, and `Deadhive` playable in separate race groups with Worker, Soldier Drone, Prince, and Queen castes (live **Races → Playable Queens**, **Playable Praetorians**, and creation-screen-only **Standardize Hiver race names in character creation** toggles).
- Converts playable Queens to organic (`is robot = false`, hunger bar, `60–90` speed range) so they match other Hivers and have a proper hunger mechanic to fuel birthing.
- Hold right-click a selected Queen for `Give birth` to open a single-select birth picker with 3D caste portraits, live per-Hive hunger costs (`Drone`, `Soldier Drone`, `Prince`, `Queen`, plus giant `Praetorian` when loaded; Deadhive defaults to 50% costs and `300 s` KO), save-persisted cooldown (`0`–`72` h), newborn hunger (`50`–`300`), recruit editor handoff, and recovery KO timers.
- Adds `Exiled Queen`, `Exiled Troupe`, `Deadhive Queen` (Fog Islands), and `Fog Prince` (Fog Islands) starts alongside `The Hive Exile` (live **Starts** toggles, `Hive Buildings` starter research with `Hive Commune Hut` & `Hive Queen Throne` plus default-On Hive building mod integration, and an optional vendor blueprint roll).
- Built-in, load-order-independent compatibility for **26 Hiver Workshop mods & companion patches** (external Hive lineages, `Hives Expanded`, `UWE`, `Ultimate Hive Mod`, `QueenRetexture.mod`, equipment, animation/compatibility packs, race unlockers, and Hive building mods) with collapsible per-Hive toggles and automatic mid-save recovery ([Wiki Compatibility Matrix](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/compatibility/overview)).
- Grants per-Hive raw foods diets (`Raw Meat`, `Foul Raw Meat`, `Human Teeth`, modded fish/raw foods) and live bidirectional acid immunity, with racial dialogue recognition, automatic non-Queen Hiver shirt & `Hiver Shell` headgear support (preserving vanilla/mod-author exclusions), and live per-Hive **Western Hivers trade with this Hive** toggles (including Western robotics shopkeepers).
- Standardized live per-Hive gameplay toggles (**Deadhive** defaults to **Attacked on sight = On** and **Feeding = On**; others **Off**) and **Hive Factions** toggles (**NPC Hive recognition** and **guarded same-Hive NPC recruitment** default to **On**): predatory feeding on corpses and incapacitated/restrained victims (eating animation, overhead bar, victim-coloured bloodspatter shader with buildup/decay sliders and rain/water wash-off, efficiency/speed sliders, stealth/crime rules), and per-character attack-on-sight.
- Full localization across all 9 non-English Kenshi languages (settings, menus, notices, races, starts, and research).

## Requirements

- **[Meitou Client](https://github.com/VlcekM/MeitouClient)** (`>=0.25.0`, API v4; for older Meitou Client compatibility versions, see GitHub Releases)
- Recommended: **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, Workshop `1737749536`) — optional at runtime for Southern/Deadhive Queen visuals (load-order-independent; falls back to Western Queen visuals if absent).

### Optional Compatibility Layers

- Built-in, load-order-independent compatibility for **26 Hiver Workshop mods & companion patches** (external Hiver races, Praetorian/Queen patches, UWE, equipment, animation/compatibility packs, race unlockers, and Hive building mods) — see the full [Mod Compatibility Guide](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/blob/main/docs/wiki/mod-compatibility.md).

## Installation

1. Download the latest `PlayableHivers-<version>.zip` archive from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases/latest).
2. Extract the archive to get the `PlayableHivers/` folder (containing `PlayableHivers.mod`, `meitou.json`, `PlayableHivers.dll`, and `locale/`).
3. Verify the SHA-256 checksums and provenance attestations of the downloaded `PlayableHivers-<version>.zip` and extracted `PlayableHivers/PlayableHivers.dll`, `PlayableHivers/PlayableHivers.mod`, and `PlayableHivers/meitou.json` against the **Build provenance & checksums** section in the release notes (see [Build Transparency & Verification](#build-transparency--verification) below).
4. Move or symlink the `PlayableHivers/` folder into your Kenshi `mods/` directory (used by Meitou Client) so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod`:
   - **Linux / macOS symlink:** `ln -s /path/to/PlayableHivers "<Kenshi>/mods/PlayableHivers"`
   - **Windows symlink (PowerShell):** `New-Item -ItemType SymbolicLink -Path "<Kenshi>\mods\PlayableHivers" -Target "C:\path\to\PlayableHivers"`
5. Enable `PlayableHivers.mod` in the Meitou Launcher (or add `PlayableHivers.mod` to `<Kenshi>/data/mods.cfg`) and launch Meitou Client.

## Issues/Incompatibility

- **Incompatible Queen birthing mods:** Disable `QueenBirth.mod` (`3777203526`), `QueenBirthing.mod` (`3844431111`, `[Meitou Client] Queen Birthing Port`, manifest id `dxseba.queenbirthing`), and `DarkHiveBirthing.mod` (`3786129514`) — Playable Hivers replaces all three natively on Meitou Client, declares `dxseba.queenbirthing` in `meitou.json` `incompatible` (flagged in the Meitou Launcher and refused by Meitou's mod loader so both DLLs never run together), and logs an explicit error + startup warning if any of them is active. See the [Mod Compatibility Guide](docs/wiki/mod-compatibility.md) for the full supported & incompatible mod tables.
- **Mid-campaign removal:** Removing an external Hive mod or toggling its compatibility Off mid-campaign is automatically recovered by Playable Hivers with stats, limbs, and gear intact, but **removing `PlayableHivers.mod` itself mid-campaign is not supported** while Playable Hivers characters exist in the save.
- Please report bugs, incompatibilities, or other issues on the [GitHub Issues](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues) page. Issues posted on Nexus Mods or Steam Workshop may be overlooked.

## Languages

Initial non-English language support is AI-generated to prioritize accessibility. If you spot a mistranslation or want to improve a locale, please open a [GitHub Issue](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues) or [Pull Request](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/pulls) so we can replace machine translations with community translations (contributors are credited with their GitHub `@handle` below):

- Chinese (Simplified)/简体中文 (AI)
- French/Français (AI)
- German/Deutsch (AI)
- Italian/Italiano (AI)
- Japanese/日本語 (AI)
- Korean/한국어 (AI)
- Portuguese (Brazil)/Português (Brasil) (AI)
- Russian/Русский (AI)
- Spanish/Español (AI)

## Build Transparency & Verification

> **Note:** Meitou code mods run compiled C# code within the game process with your user account's permissions. As with any third-party executable, only install mods from sources you trust. Checksums and attestations verify artifact integrity and build provenance but do not guarantee that code is free of bugs or security issues.

**Playable Hivers** releases are built through GitHub Actions with reproducible builds, published checksums, and build provenance attestations. Anyone can inspect the source, trace a release to its originating commit, or independently verify its contents.

### Release Transparency

Every release includes:

- **Traceable source:** Links to the exact source commit, release tag, and GitHub Actions build. These are also included in Nexus Mods and Steam Workshop changelogs, which deploy the exact verified GitHub Release artifacts without rebuilding.
- **Reproducible builds:** A locked Nix environment pins the .NET 11 SDK, MeitouClient revision, and NuGet dependencies. Builds run offline in a sandbox.
- **Inspectable DLL:** Deterministic Release compilation with embedded debugging symbols, source files, and Source Link metadata for inspection with [ILSpy](https://github.com/icsharpcode/ILSpy).
- **Checksums & build logs:** SHA-256 manifests for the release archive and its contents, plus an MSBuild binary log (`PlayableHivers.binlog`).
- **GitHub attestations:** Build provenance attestations for both the release ZIP and compiled DLL, linking the published binaries to their originating workflow.

### Verify a Release

Download the release archive and accompanying checksum files from GitHub.

**GitHub attestations** (requires [GitHub CLI](https://cli.github.com/)):

```bash
gh attestation verify PlayableHivers-<version>.zip --repo GardenGoblin-Kenshi-Mods/Playable-Hivers
gh attestation verify PlayableHivers/PlayableHivers.dll --repo GardenGoblin-Kenshi-Mods/Playable-Hivers
```

**SHA-256 checksums (Linux):**

```bash
sha256sum -c PlayableHivers-<version>.zip.sha256
sha256sum -c PlayableHivers-<version>.contents.sha256
```

**SHA-256 checksums (Windows PowerShell):**

```powershell
Get-FileHash PlayableHivers-<version>.zip -Algorithm SHA256
Get-FileHash PlayableHivers\PlayableHivers.dll -Algorithm SHA256
```

### Inspect or Reproduce the Build

- **Source & CI:** Follow the commit and workflow links in the GitHub Release or Nexus Mods changelog.
- **DLL inspection:** Open `PlayableHivers.dll` in [ILSpy](https://github.com/icsharpcode/ILSpy) to inspect the compiled code and embedded sources.
- **Local builds:** Check out the release tag in a Nix-enabled Linux environment (or WSL2) and run:

```bash
./tools/package.sh
./tools/verify-reproducibility.sh
```

The verification script compares locally built artifacts against the published release.

## AI disclosure

This mod is designed, architected, and reviewed by me, but much of the code is AI-generated. Documentation, supporting development tools, and initial language translations (provided to prioritize accessibility while welcoming community translations) also contain AI-generated content. <u>**This mod does not contain any AI generated art, models, prose, or audio.**</u>

I respect the strong feelings surrounding AI and deeply share the concerns about its impact on artists, workers, communities, and the environment. These are important issues that require meaningful action; I encourage those who feel strongly about these issues to push for protections and accountability through their communities, local, and national governments.

For me AI is a tool that makes creative projects like this more accessible. I work a demanding job, and AI allows me to put my 14 years of software development experience and love for these games toward bringing ideas I'd like to see in the game to life. Without it, many of these ideas would likely remain just that. I'm glad to be able to share them, and I hope you enjoy them too.

## Documentation

- **[Playable Hivers Wiki (GitHub Pages)](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/)**: full player guide, mechanics reference, settings reference, and compatibility guides (`docs-site/`).
- `docs/wiki/mod-compatibility.md`: technical Mod Compatibility Guide (supported mods, incompatible/redundant mods, per-Hive defaults, save-safety).
- `docs/behaviors.md`: authoritative behavior & feature specification (testing North Star).
- `docs/package.md`: packaging, staging, load order, and debug trace.
- `docs/source-behavior.md`: inspected source behavior.
- `docs/implementation-notes.md`: port mapping, design decisions, and runtime invariants.
- `docs-site/README.md`: local Docusaurus development (solo Nix flake or plain Node/npm) and release versioning workflow.
- `AGENTS.md`: mod-local agent guidance for AI coding assistants.

## License

This mod is licensed under the GNU General Public License v3.0 (GPLv3). See [`LICENSE`](LICENSE) for the full text.
