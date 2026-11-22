# Changelog

All notable changes to **Playable Hivers** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Migrated Factory `mods/playable-hivers` sources into this independent repository.
- Playable Hive / Southern Hive / Fogmen races with Queen birthing (Meitou API 2).
- Copier provenance (`.copier-answers.yml`) against `gh:GardenGoblin-Kenshi-Mods/mod-template` for future template updates.
- release-please GitHub Action + `release-please-config.json` (propagated from template `v0.3.0`).

### Changed

- Workshop `QueenRetexture.mod` (`Southern Hive Queen and Fog Queen`, item `1737749536`) is a **required** load-order dependency. Staging lists it ahead of `PlayableHivers.mod` without softlinking that Workshop folder. Southern/Fog Queen looks still come from Mods **Compatibility → Use alternate Queen meshes** (data-phase rebind).
