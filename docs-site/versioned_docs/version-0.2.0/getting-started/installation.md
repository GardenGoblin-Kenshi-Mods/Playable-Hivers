---
title: Installation & Requirements
description: Requirements, download instructions, release verification, and load order for Playable Hivers.
---

Playable Hivers is a native **Meitou Client** C# code + data mod (`PlayableHivers.mod` + `PlayableHivers.dll`). It does not require RE_Kenshi and does not work on original vanilla Kenshi without Meitou Client.

## Requirements

- **Kenshi:** A legal local installation of Kenshi.
- **[Meitou Client](https://github.com/VlcekM/MeitouClient):** Version `>=0.27.0` (API v4). Check [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases) if you need a release targeting an older Meitou Client version.
- **Recommended visual mod (optional):** [Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536) (`QueenRetexture.mod`, Workshop `1737749536`) gives Southern Hive and Deadhive Queens distinct meshes and textures. Without it, all three native Queens cleanly use the Western Hive Queen appearance. See the [Queen Retexture compatibility guide](../compatibility/equipment-visuals/queen-retexture.md).

## Installing from GitHub Releases

1. Download the latest `PlayableHivers-<version>.zip` from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases/latest).
2. Extract the archive to obtain the `PlayableHivers/` folder containing:
   - `PlayableHivers.mod`
   - `PlayableHivers.dll`
   - `meitou.json`
   - `editor/`
   - `locale/`
3. *(Recommended)* Verify the downloaded archive and extracted files using the SHA-256 manifests or GitHub build provenance attestations attached to the release (see [Verifying a release](#verifying-a-release) below).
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

Playable Hivers' compatibility layer runs in two passes (`EditData` and `EditLateData`) and is **load-order-independent** with all 26 supported Workshop mods. You can place `PlayableHivers.mod` above or below supported Hiver race, overhaul, equipment, visual, animation, unlocker, and building mods without needing manual compatibility patches.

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

Every official Playable Hivers release is built in an offline Nix sandbox via GitHub Actions with published SHA-256 checksums, MSBuild binary logs (`PlayableHivers.binlog`), embedded source symbols for ILSpy inspection, and GitHub build provenance attestations.

**Verify GitHub attestations** (requires [GitHub CLI](https://cli.github.com/)):

```bash
gh attestation verify PlayableHivers-<version>.zip --repo GardenGoblin-Kenshi-Mods/Playable-Hivers
gh attestation verify PlayableHivers/PlayableHivers.dll --repo GardenGoblin-Kenshi-Mods/Playable-Hivers
```

**Verify SHA-256 checksums (Linux / macOS):**

```bash
sha256sum -c PlayableHivers-<version>.zip.sha256
sha256sum -c PlayableHivers-<version>.contents.sha256
```

**Verify SHA-256 checksums (Windows PowerShell):**

```powershell
Get-FileHash PlayableHivers-<version>.zip -Algorithm SHA256
Get-FileHash PlayableHivers\PlayableHivers.dll -Algorithm SHA256
```
