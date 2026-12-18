---
title: Build Transparency & Verification
description: How Playable Hivers releases are built reproducibly, attested via GitHub Actions, verified with SHA-256 checksums, inspected with ILSpy, and scanned with VirusTotal.
---

# Build Transparency & Verification

[← Playable Hivers Wiki](/) · [Installation & Requirements](/getting-started/installation)

:::note Security note
Meitou code mods run compiled C# code within the game process with your user account's permissions. As with any third-party executable, only install mods from sources you trust. Checksums, attestations, and antivirus scans verify artifact integrity and build provenance but do not guarantee that code is free of bugs or security issues.
:::

**Playable Hivers** releases are built through GitHub Actions with reproducible builds, published checksums, and build provenance attestations. Anyone can inspect the source, trace a release to its originating commit, or independently verify its contents.

## Release transparency

Every release includes:

- **Traceable source:** Links to the exact source commit, release tag, and GitHub Actions build. These are also included in Nexus Mods and Steam Workshop changelogs, which deploy the exact verified GitHub Release artifacts without rebuilding.
- **Reproducible builds:** A locked Nix environment pins the .NET 11 SDK, MeitouClient revision, and NuGet dependencies. Builds run offline in a sandbox.
- **Inspectable DLL:** Deterministic Release compilation with embedded debugging symbols, source files, and Source Link metadata for inspection with [ILSpy](https://github.com/icsharpcode/ILSpy).
- **Checksums & build logs:** SHA-256 manifests for the release archive (`PlayableHivers-<version>.zip.sha256`) and its contents (`PlayableHivers-<version>.contents.sha256`), plus an MSBuild binary log (`PlayableHivers.binlog`).
- **GitHub attestations:** Build provenance attestations for both the release ZIP and compiled DLL, linking the published binaries to their originating workflow.
- **VirusTotal verification:** Automated post-release scanning of the exact published `PlayableHivers.dll` from the release ZIP, gating automatic Nexus Mods and Steam Workshop publishing and linking the VirusTotal report and DLL SHA-256 in the GitHub Release notes on clean scans.

## Verify a release

Download the release archive and accompanying checksum files from [GitHub Releases](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases).

### GitHub attestations

Requires [GitHub CLI](https://cli.github.com/):

```bash
gh attestation verify PlayableHivers-<version>.zip --repo GardenGoblin-Kenshi-Mods/Playable-Hivers
gh attestation verify PlayableHivers/PlayableHivers.dll --repo GardenGoblin-Kenshi-Mods/Playable-Hivers
```

### SHA-256 checksums (Linux / macOS)

```bash
sha256sum -c PlayableHivers-<version>.zip.sha256
sha256sum -c PlayableHivers-<version>.contents.sha256
```

### SHA-256 checksums (Windows PowerShell)

```powershell
Get-FileHash PlayableHivers-<version>.zip -Algorithm SHA256
Get-FileHash PlayableHivers\PlayableHivers.dll -Algorithm SHA256
```

Compare the output hashes against `PlayableHivers-<version>.zip.sha256`, `PlayableHivers-<version>.contents.sha256`, or the **Build provenance & checksums** section of the release notes.

## Inspect or reproduce the build

- **Source & CI:** Follow the commit and workflow links in the [GitHub Release](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/releases), Nexus Mods changelog, or Steam Workshop change notes.
- **DLL inspection:** Open `PlayableHivers.dll` in [ILSpy](https://github.com/icsharpcode/ILSpy) to inspect the compiled code and embedded sources.
- **Local builds:** Check out the release tag in a Nix-enabled Linux environment (or WSL2) and run:

```bash
./tools/package.sh
./tools/verify-reproducibility.sh
```

The verification script rebuilds the Nix derivation (`--rebuild`), compares locally built artifacts against the published release, and verifies the embedded Portable PDB, deterministic path mapping, and Source Link metadata.
