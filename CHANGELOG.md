# Changelog

All notable changes to **Playable Hivers** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.2.2](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/compare/v0.2.1...v0.2.2) (2026-12-01)


### Features

* add birth cost settings and hiver racial dialogue recognition ([b242e48](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/b242e48a5393958d070d23b3aa134fe6564c21e0))
* add Fogmen feeding bloodspatter shader and expanded live settings ([95ebfd7](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/95ebfd7980f36831f0ca6f8d687e9b4c8253ff8c))
* add Fogmen gameplay behaviors, recruitment, and Fogmen Queen start ([2e74f48](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/2e74f48d5b5ae3a5d4fee3e5cbd8ad0773695ac7))
* add full localization for Playable Hivers and mod settings ([ae9a4e4](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/ae9a4e4d155d0f1a1655b79d24ebdcde27ac3b99))
* add Hiver mod compatibility suite, Deadhive fixes, and hardening ([06b4075](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/06b4075dff746289e1cf282b007871c811125688))
* add single-select Queen birth card modal and All Hivers starter research ([eaf8a94](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/eaf8a9464881015709bb62403ad63a9957a46cb1))
* migrate Playable Hivers sources and require QueenRetexture ([bb2849b](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/bb2849b1758394f0d5d51422e3d610c277579b3b))
* target Meitou v0.25 API v4, expand Hive mod compatibility, and fix birthed editor pose ([837fb5d](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/837fb5d54d5ba7d89413eac7253358e2abf9d6d0))
* update to mod-template v0.4.1 and target MeitouClient v0.24.0 (API v3) ([9363571](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/commit/9363571811fa997fc81b31d3c68267b9c51ca5c6))

## [Unreleased]

### Added

- Migrated Factory `mods/playable-hivers` sources into this independent repository.
- Playable Hive / Southern Hive / Fogmen races with Queen birthing (Meitou API 2).
- Copier provenance (`.copier-answers.yml`) against `gh:GardenGoblin-Kenshi-Mods/mod-template` for future template updates.
- release-please GitHub Action + `release-please-config.json` (propagated from template `v0.3.0`).

### Changed

- Workshop `QueenRetexture.mod` (`Southern Hive Queen and Fog Queen`, item `1737749536`) is a **required** load-order dependency. Staging lists it ahead of `PlayableHivers.mod` without softlinking that Workshop folder. Southern/Fog Queen looks still come from Mods **Compatibility → Use alternate Queen meshes** (data-phase rebind).
