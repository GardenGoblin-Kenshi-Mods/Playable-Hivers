![Playable Hivers](assets/Playable_Hivers_readme_banner.png)

# Playable Hivers - A Meitou Client mod for Kenshi

Play as Hive, Southern Hive, and Fogmen — including organic Queens who give birth directly into your squad. Hold right-click a selected Queen for Give birth actions; pair with Workshop Southern Hive Queen and Fog Queen for Southern/Fog Queen visuals.

## Features

- Makes `Hive`, `Southern Hive`, and `Fogmen` playable in separate race groups with matching Worker, Praetorian, Prince, and organic Queen races (with a live **Races → Playable Queens** toggle to exclude Queens and Queen starts from character creation without affecting existing saves).
- Adds `Exiled Queen`, `Exiled Troupe`, and `Fogmen Queen` (Fog Islands) starts alongside `The Hive Exile` (with live **Starts** toggles for custom start visibility and automatic `Hive Buildings` starter research, plus 16-material hive structures).
- Optionally sells the `Hive Buildings` blueprint across town and caravan vendors via a live Mods-page toggle (Off by default) with a configurable vendor roll weight multiplier (`0.25`–`5.0×`).
- Hold right-click a selected player Queen for `Give birth:` actions (`Drone`, `Praetorian`, `Prince`, `Queen`) into your current squad, with live Mods-page controls for enabling births/Queen offspring, caste & Fogmen hunger costs, per-Queen birth cooldown (`0`–`72` h, save-persisted), newborn starting hunger (`50`–`300`), and failed-spawn hunger protection.
- Opens the in-play recruit editor once newborns spawn, with configurable Queen recovery KO (`1`–`300 s`) and newborn recovery KO (`0`–`1800 s`, separate Western/Southern and Fogmen defaults `600 s` / `300 s`, plus on/off toggles).
- Recommends Workshop `QueenRetexture.mod` (Southern Hive Queen and Fog Queen, item `1737749536`) ahead in the load order for Southern/Fog Queen visuals via **Compatibility → Use alternate Queen meshes** (cleanly falls back to Western Queen visuals when absent).
- Grants all port-owned Hiver races Raw Meat / Foul Raw Meat diets (configurable via **Races → Playable Hiver raw meat diet**) and Hive Worker weather/acid immunities (with a live **Fogmen → Fogmen acid immunity** toggle), plus an `OffspringHub` hook for the optional **Playable Hivers × Kenshi Kids Patch**.
- Fixes racial dialogue recognition so Southern Hivers and Fogmen (including Queens) are addressed as `Hive` rather than `Human`, with a live Mods-page toggle (**Dialogue → Western Hivers trade with Southern Hivers & Fogmen**, Off by default) controlling whether Western Hive shops trade with them.
- Adds independent live-toggleable **Fogmen** gameplay options: predatory feeding on eligible corpses and incapacitated/restrained victims (with native eating animation, overhead progress bar, victim-coloured feeding bloodspatter shader with live buildup and decay rate sliders that dries and washes off in rain/water, real body-part degradation, independent feeding efficiency and feeding speed sliders, multi-Fogmen feeding, sneak break/resume, and civilian corpse crime rules), optional race-specific Fogmen attack-on-sight (per-individual in mixed squads without changing faction relations), optional NPC Deadhive recognition, and Fogman-speaker-only dialogue recruitment using vanilla Fogman screams.

## Screenshots

![Screenshot placeholder](assets/screenshots/placeholder_1080p.png)

## Installation

1. Download the latest `PlayableHivers-<version>.zip` archive from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases/latest).
2. Extract the archive to get the `PlayableHivers/` folder (containing `PlayableHivers.mod`, `meitou.json`, and `PlayableHivers.dll`).
3. Verify the SHA-256 checksums and provenance attestations of the downloaded `PlayableHivers-<version>.zip` and extracted `PlayableHivers/PlayableHivers.dll`, `PlayableHivers/PlayableHivers.mod`, and `PlayableHivers/meitou.json` against the **Build provenance & checksums** section in the release notes (see [Build Transparency & Verification](#build-transparency--verification) below).
4. Move or symlink the `PlayableHivers/` folder into your Kenshi `mods/` directory (used by Meitou Client) so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod`:
   - **Linux / macOS symlink:** `ln -s /path/to/PlayableHivers "<Kenshi>/mods/PlayableHivers"`
   - **Windows symlink (PowerShell):** `New-Item -ItemType SymbolicLink -Path "<Kenshi>\mods\PlayableHivers" -Target "C:\path\to\PlayableHivers"`
5. Enable `PlayableHivers.mod` in the Meitou Launcher (or add `PlayableHivers.mod` to `<Kenshi>/data/mods.cfg`) and launch Meitou Client.

## Requirements

- **[Meitou Client](https://github.com/VlcekM/MeitouClient)** (latest version; for older Meitou Client compatibility versions, see GitHub Releases)
- Recommended: **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, Workshop `1737749536`) — load ahead of `PlayableHivers.mod` for Southern/Fog Queen visuals (optional at runtime; falls back to Western Queen visuals if absent).

### Optional Compatibility Layers

- **[Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)** — optional compatibility patch; provides Southern/Fog/Queen child counterparts and child births when Kenshi Kids is also installed.

## Issues/Incompatibility

Please report bugs, incompatibilities, or other issues on the [GitHub Issues](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues) page. Issues posted on Nexus Mods or Steam Workshop may be overlooked.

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
