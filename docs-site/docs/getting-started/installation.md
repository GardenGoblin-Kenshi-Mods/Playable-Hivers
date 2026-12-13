---
title: Installation & Requirements
description: Requirements, download instructions, release verification, and load order for Playable Hivers.
---

Playable Hivers is a native **Meitou Client** C# code + data mod (`PlayableHivers.mod` + `PlayableHivers.dll`). It does not require RE_Kenshi and does not work on original vanilla Kenshi without Meitou Client.

## Requirements

- **Kenshi:** A legal local installation of Kenshi.
- **[Meitou Client](https://github.com/VlcekM/MeitouClient):** Version `>=0.27.0` (API v4). For older versions of Meitou Client, download earlier compatible builds from **[GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases)** or **[Nexus Mods](https://www.nexusmods.com/kenshi/mods/2318)** (**Files** tab → **Old Files** / archive files). Steam Workshop only serves the latest published build (check its change notes for Meitou version compatibility).
- **Recommended visual mod (optional):** [Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536) (`QueenRetexture.mod`, Workshop `1737749536`) gives Southern Hive and Deadhive Queens distinct meshes and textures. Without it, all three native Queens cleanly use the Western Hive Queen appearance. See the [Queen Retexture compatibility guide](../compatibility/equipment-visuals/queen-retexture.md).

## Installation

### Steam Workshop

1. Click **Subscribe** on the [Playable Hivers Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3849826856) so Steam downloads the mod into `<Steam>/steamapps/workshop/content/233860/3849826856/` (containing `PlayableHivers.mod`, `meitou.json`, `PlayableHivers.dll`, `editor/`, and `locale/`).
2. Open **Meitou Launcher**, enable `PlayableHivers.mod` in your load order, and launch **Meitou Client**.

### Nexus Mods

1. On the [Playable Hivers Nexus Mods page](https://www.nexusmods.com/kenshi/mods/2318), click **Mod Manager Download** on the **Files** tab (Vortex / MO2 / Amethyst) or download `PlayableHivers-<version>.zip` manually.
2. Deploy or extract the archive into your Kenshi `mods/` directory so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod` (alongside `meitou.json`, `PlayableHivers.dll`, `editor/`, and `locale/`).
3. Open **Meitou Launcher**, enable `PlayableHivers.mod` in your load order, and launch **Meitou Client**.

### Manual installation (GitHub Releases)

1. Download the latest `PlayableHivers-<version>.zip` from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases/latest).
2. Extract the archive to obtain the `PlayableHivers/` folder containing `PlayableHivers.mod`, `PlayableHivers.dll`, `meitou.json`, `editor/`, and `locale/`.
3. *(Recommended)* Verify the downloaded archive and extracted files using the SHA-256 manifests or GitHub build provenance attestations — see [Build Transparency & Verification](/build-verification).
4. Place or symlink `PlayableHivers/` inside your Kenshi `mods/` directory so the final path is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod`:
   - **Linux / macOS symlink:**
     ```bash
     ln -s /path/to/PlayableHivers "<Kenshi>/mods/PlayableHivers"
     ```
   - **Windows symlink (PowerShell):**
     ```powershell
     New-Item -ItemType SymbolicLink -Path "<Kenshi>\mods\PlayableHivers" -Target "C:\path\to\PlayableHivers"
     ```
5. Enable `PlayableHivers.mod` in the **Meitou Launcher** (or add `PlayableHivers.mod` to your `mods.cfg`) and launch Meitou Client.

## Load order

Playable Hivers' compatibility layer runs in two passes (`EditData` and `EditLateData`) and is **load-order-independent** with all 27 supported Workshop mods. You can place `PlayableHivers.mod` above or below supported Hiver race, overhaul, equipment, visual, animation, unlocker, and building mods without needing manual compatibility patches.

:::tip Using `MEGA All-In-One Compatibility Pack` (`Animation - Collection Pack.mod`)
If you use [MEGA All-In-One Compatibility Pack](../compatibility/equipment-visuals/animation-collection-pack.md) (`3066628535`), keep `Animation - Collection Pack.mod` near the **top** of your load order (above external race, armor, and overhaul mods per Anrhaa's guide). Playable Hivers warns you automatically if it is misordered below a Hiver mod.
:::

:::warning Disable incompatible Queen birthing mods
Do **not** enable `QueenBirth.mod` (`3777203526`), `QueenBirthing.mod` (`3844431111`, `[Meitou Client] Queen Birthing Port`, id `dxseba.queenbirthing`), or `DarkHiveBirthing.mod` (`3786129514`) alongside Playable Hivers. Playable Hivers replaces all three natively, declares `dxseba.queenbirthing` in `meitou.json` `incompatible` (flagged in the Meitou Launcher and refused by the mod loader), and logs an explicit error + startup warning if any of them is active. See [Race Unlockers & Incompatible Mods](../compatibility/unlockers/race-unlockers.md#incompatible-re_kenshi-dll-mods).
:::

## Mid-campaign installation and removal

- **Adding Playable Hivers mid-campaign:** Safe. Existing saves load normally, and you can immediately recruit or configure Hivers.
- **Removing or disabling an optional compatible Hive mod mid-campaign:** Automatically recovered by Playable Hivers with stats, injuries, prosthetics, and inventory preserved. See [Save Safety & Mid-Campaign Mod Removal](../compatibility/save-safety.md).
- **Removing `PlayableHivers.mod` itself mid-campaign:** **Not supported** while Playable Hivers characters exist in the save. Start a new game or import without Playable Hivers characters before removing the mod.

## Verifying a release

Every official Playable Hivers release is built in an offline Nix sandbox via GitHub Actions with published SHA-256 checksums, MSBuild binary logs (`PlayableHivers.binlog`), embedded source symbols for ILSpy inspection, GitHub build-provenance attestations, and automated VirusTotal scanning (when configured).

See the dedicated **[Build Transparency & Verification](/build-verification)** guide for full `gh attestation verify`, `sha256sum`, PowerShell `Get-FileHash`, ILSpy inspection, and local build-reproducibility instructions.
