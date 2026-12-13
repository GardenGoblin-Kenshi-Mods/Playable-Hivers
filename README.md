![Playable Hivers](assets/Playable_Hivers_readme_banner.png)

<p align="center"><a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3849826856">Steam Workshop</a> · <a href="https://www.nexusmods.com/kenshi/mods/2318">Nexus Mods</a></p>

<p align="center"><a href="https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/">Mod Wiki</a></p>

# Playable Hivers - A Meitou Client mod for Kenshi

Playable Hivers makes all of Kenshi's Hiver races playable and expands what you can do with them, from founding your own Hive and breeding new Hivers to preying on the denizens of Kenshi as Fogmen.

Its built-in compatibility layer programmatically patches behaviors and items to extend supported Hiver mods across vanilla and supported community Hiver races, without needing a pile of separate compatibility patches.

With extensive options to customize each Hive's abilities and behavior, Playable Hivers gives you the freedom to build your own kind of Hive and play your way.

## Features

- **Playable Hivers and Queens:** Play as Western Hive, Southern Hive, and Deadhive Hivers, including their Queens, with support for additional Hiver races and castes from supported community mods (including giant Praetorians when a Praetorian mod is loaded).
- **Queen Births:** Your Hive Queen can give birth directly into your squad, and you can choose which caste to produce, with configurable hunger costs, cooldowns, and recovery times.
- **Custom Starts:** Begin as an Exiled Queen, Exiled Troupe, Deadhive Queen, Fog Prince, or an expanded Hive Exile start.
- **Predatory Feeding:** Deadhive Hivers (Fogmen) can feed on fallen or incapacitated victims by default, and predatory feeding can be enabled or disabled for any supported Hiver race.
- **Customization:** Tune feeding, hunger, acid immunity, hostility, Western Hive trading, and faction recognition to shape how your Hivers behave. Native Queens use Kenshi's robotic physiology with active hunger by default, with an optional **Organic Queens** setting if you prefer fully organic Queens.
- **Hive Buildings and Research:** Unlock Hive-specific construction (`Hive Commune Hut` and `Hive Queen Throne`) and integrate buildings from supported community mods. When the starter research option is enabled (On by default), any new game whose starting party includes at least one Hiver (including standard starts like Wanderer or Nobodies) starts with **Hive Buildings** research unlocked, or you can earn it from vendor blueprints.
- **Hive Recognition and Recruitment:** Wild NPC Hives recognize player Hivers of the same Hive lineage and support guarded same-Hive recruitment into your squad — you found and grow your own player Hive rather than taking control of existing NPC Hive factions.
- **Community Mod Compatibility:** Built-in, load-order-independent compatibility for **27 supported Hiver Workshop mods & companion patches** programmatically extends equipment (armor, headgear, shirts, and footwear) and gameplay features across supported Hivers without needing separate compatibility patches, with automatic mid-campaign mod-removal recovery ([Compatibility Matrix](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/compatibility/overview)).

## Requirements

- **[Meitou Client](https://github.com/VlcekM/MeitouClient)** (`>=0.27.0`, API v4) — **required**. Playable Hivers uses the Meitou Client C# modding API and will not load in vanilla Kenshi or via RE_Kenshi.
- **Older Meitou Client versions / versioned downloads:** Download earlier compatible releases from **[GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases)** or **[Nexus Mods](https://www.nexusmods.com/kenshi/mods/2318)** (**Files** tab → **Old Files** / archive files). Steam Workshop only serves the latest published build (check its change notes for version compatibility).
- Recommended: **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, Workshop `1737749536`) — optional at runtime for Southern/Deadhive Queen visuals (load-order-independent; falls back to Western Queen visuals if absent).

## Installation

### Steam Workshop

1. Click **Subscribe** on the [Playable Hivers Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3849826856) so Steam downloads the mod into `<Steam>/steamapps/workshop/content/233860/3849826856/` (containing `PlayableHivers.mod`, `meitou.json`, `PlayableHivers.dll`, `editor/`, and `locale/`).
2. Open **Meitou Launcher**, enable `PlayableHivers.mod` in your load order, and launch **Meitou Client**.

### Nexus Mods

1. On the [Playable Hivers Nexus Mods page](https://www.nexusmods.com/kenshi/mods/2318), click **Mod Manager Download** on the **Files** tab (Vortex / MO2 / Amethyst) or download `PlayableHivers-<version>.zip` manually.
2. Deploy or extract the archive into your Kenshi `mods/` directory so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod` (alongside `meitou.json`, `PlayableHivers.dll`, `editor/`, and `locale/`).
3. Open **Meitou Launcher**, enable `PlayableHivers.mod` in your load order, and launch **Meitou Client**.

### Manual installation (GitHub Releases)

1. Download the latest `PlayableHivers-<version>.zip` archive from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases/latest).
2. Extract the archive to get the `PlayableHivers/` folder (containing `PlayableHivers.mod`, `meitou.json`, `PlayableHivers.dll`, `editor/`, and `locale/`).
3. *(Recommended)* Verify the SHA-256 checksums and GitHub build-provenance attestations of the downloaded archive and extracted files — see [Build Transparency & Verification](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/build-verification).
4. Move or symlink the `PlayableHivers/` folder into your Kenshi `mods/` directory so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod`:
   - **Linux / macOS symlink:** `ln -s /path/to/PlayableHivers "<Kenshi>/mods/PlayableHivers"`
   - **Windows symlink (PowerShell):** `New-Item -ItemType SymbolicLink -Path "<Kenshi>\mods\PlayableHivers" -Target "C:\path\to\PlayableHivers"`
5. Enable `PlayableHivers.mod` in the **Meitou Launcher** (or add `PlayableHivers.mod` to `<Kenshi>/data/mods.cfg`) and launch **Meitou Client**.

## Issues/Incompatibility

- **Incompatible Queen birthing mods:** Disable `QueenBirth.mod` (`3777203526`), `QueenBirthing.mod` (`3844431111`, `[Meitou Client] Queen Birthing Port`, manifest id `dxseba.queenbirthing`), and `DarkHiveBirthing.mod` (`3786129514`) — Playable Hivers replaces all three natively on Meitou Client, declares `dxseba.queenbirthing` in `meitou.json` `incompatible` (flagged in the Meitou Launcher and refused by Meitou's mod loader so both DLLs never run together), and logs an explicit error + startup warning if any of them is active. See the [Wiki Compatibility Matrix](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/compatibility/overview) (or [`docs/wiki/mod-compatibility.md`](docs/wiki/mod-compatibility.md)) for full supported & incompatible mod details.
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

> **Note:** Meitou code mods run compiled C# code within the game process with your user account's permissions. As with any third-party executable, only install mods from sources you trust. Checksums, attestations, and antivirus scans verify artifact integrity and build provenance but do not guarantee that code is free of bugs or security issues.

Official **Playable Hivers** releases are built in an offline Nix sandbox via GitHub Actions with published SHA-256 manifests, MSBuild binary logs (`PlayableHivers.binlog`), embedded portable PDBs/sources for ILSpy inspection, GitHub build-provenance attestations for both the ZIP and compiled DLL, and automated VirusTotal DLL verification (when configured). Nexus Mods and Steam Workshop uploads deploy the exact verified GitHub Release artifacts without rebuilding.

See the **[Build Transparency & Verification guide](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/build-verification)** for `gh attestation verify`, `sha256sum`, PowerShell `Get-FileHash`, ILSpy inspection, and local build-reproducibility instructions.

## AI disclosure

This mod is designed, architected, and reviewed by me, but much of the code is AI-generated. Documentation, supporting development tools, and initial language translations (provided to prioritize accessibility while welcoming community translations) also contain AI-generated content. <u>**This mod does not contain any AI-generated artwork, 3D models, in-game creative writing, or audio.**</u>

I respect the strong feelings surrounding AI and deeply share the concerns about its impact on artists, workers, communities, and the environment. These are important issues that require meaningful action; I encourage those who feel strongly about these issues to push for protections and accountability through their communities, local, and national governments.

For me AI is a tool that makes creative projects like this more accessible. I work a demanding job, and AI allows me to put my 14 years of software development experience and love for these games toward bringing ideas I'd like to see in the game to life. Without it, many of these ideas would likely remain just that. I'm glad to be able to share them, and I hope you enjoy them too.

## Documentation

### Player Guides & Support

- **[Playable Hivers Wiki](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/)**: Player guide, mechanics reference, settings reference, and troubleshooting.
- **[Mod Compatibility Matrix](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/compatibility/overview)**: Supported mods, per-Hive defaults, and save-safety rules.
- **[Build Transparency & Verification](https://gardengoblin-kenshi-mods.github.io/Playable-Hivers/build-verification)**: Checksums, GitHub attestations, ILSpy inspection, and reproducible local builds.
- **[GitHub Issues](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues)**: Bug reports, compatibility requests, and translation contributions.

### Developer & Technical References

- [`docs/behaviors.md`](docs/behaviors.md): Authoritative behavior & feature specification.
- [`docs/package.md`](docs/package.md): Packaging, staging, publishing workflows, and debug trace.
- [`docs/implementation-notes.md`](docs/implementation-notes.md): Architecture, design decisions, and runtime invariants.
- [`docs/wiki/mod-compatibility.md`](docs/wiki/mod-compatibility.md): Technical compatibility reference & settings map.

## License

This mod is licensed under the GNU General Public License v3.0 (GPLv3). See [`LICENSE`](LICENSE) for the full text.
