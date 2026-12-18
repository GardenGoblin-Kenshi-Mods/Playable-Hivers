---
title: Troubleshooting
description: General troubleshooting hub for installation, debug logging, birth/feeding issues, and compatibility diagnostics in Playable Hivers.
---

This page is the central troubleshooting guide for Playable Hivers. Before troubleshooting or reporting a bug, check [Known Issues & Limitations](./known-limitations.md#known-issues) for tracked issues (including current upstream Meitou Client issues). For mod-specific compatibility edge cases or mid-campaign mod removal recovery, see [Save Safety & Mid-Campaign Mod Removal](../compatibility/save-safety.md) and the relevant integration page under [Compatibility](../compatibility/overview.md).

## Enabling debug logging

When diagnosing unexpected behavior, launch Meitou Client with **`MEITOU_PLAYABLE_HIVERS_DEBUG=1`** set in your environment:

- **Linux / macOS:**
  ```bash
  MEITOU_PLAYABLE_HIVERS_DEBUG=1 /path/to/MeitouClient
  ```
- **Windows (PowerShell):**
  ```powershell
  $env:MEITOU_PLAYABLE_HIVERS_DEBUG="1"
  .\MeitouClient.exe
  ```

Inspect Meitou's `log.txt` for lines prefixed with `playable-hivers:` (Meitou emits `mod       playable-hivers:`):

- Startup language detection (`language=<code>; translationsLoaded=<bool>`)
- Detected external Workshop mods, companion patches, and direct base/external race activations (`EditData` / `EditLateData` log via `context.Log` unconditionally; `ph-fcs` inspects merged records on demand)
- Queen birth requests, spawn IDs, editor handoffs, and post-editor KO commands
- Predatory feeding starts, stops, and target validations
- **`INCOMPATIBLE MOD DETECTED`** and missing-mod save-recovery warnings (logged **unconditionally**, even without `MEITOU_PLAYABLE_HIVERS_DEBUG=1`); legacy save migration writes **unconditionally** to Meitou's `LoadedSave.Notes` and emits `playable-hivers:` info lines when `MEITOU_PLAYABLE_HIVERS_DEBUG=1`.

## Dev console FCS inspector (`ph-fcs`)

You can inspect the merged live Hiver FCS records directly inside Meitou's developer console without leaving the game:

```text
ph-fcs [list | all | selected | <filter...> | <recordId>] [--diff] [--export [path]]
```

- `ph-fcs list` — lists active playable Hiver race IDs, names, and source mods.
- `ph-fcs southern prince --diff` — shows merged attributes for matching races plus a diff against clean vanilla `BaseGameData`.
- `ph-fcs selected --export` — exports the currently selected character's merged race record to structured JSON (written to `AppContext.BaseDirectory` by default, or to `[path]` when provided).

## Common issues

### Mod does not load or fails version check

- Verify you are running **Meitou Client `>=0.35.0`** (API v9).
- Confirm the extracted folder structure is `<Kenshi>/mods/PlayableHivers/PlayableHivers.mod` with `PlayableHivers.dll`, `meitou.json`, `editor/`, and `locale/` sitting directly beside `PlayableHivers.mod`.
- Confirm `PlayableHivers.mod` is enabled in your launcher or `mods.cfg`.

### Multiplayer mod-data rejection when joining a host

- In Experimental Multiplayer, players must match the host's exact Playable Hivers mod settings (especially data-phase **Restart** settings such as **Organic Queens** and compatibility toggles) to avoid mod-data parity rejections, even after syncing to the host's mods and load order. See [Known Issues & Limitations](./known-limitations.md#known-issues) for details.

### Startup warning about `QueenBirth.mod`, `QueenBirthing.mod`, or `DarkHiveBirthing.mod`

Playable Hivers declares `"incompatible": ["dxseba.queenbirthing"]` in `meitou.json` (flagged in the Meitou Launcher and refused by Meitou's mod loader in either load order so both birthing DLLs never collide) and logs an explicit `INCOMPATIBLE MOD DETECTED` error + one-time startup warning if `QueenBirth.mod` (`3777203526`), `QueenBirthing.mod` (`3844431111`, `[Meitou Client] Queen Birthing Port`), or `DarkHiveBirthing.mod` (`3786129514`) is active. Disable all three in `mods.cfg` — Playable Hivers replaces them natively.

### Startup warning about `Animation - Collection Pack.mod` load order

If you see **`Load order warning: Animation - Collection Pack.mod is loaded after Hiver race/equipment mods`**, move `Animation - Collection Pack.mod` (`3066628535`) near the **top** of `mods.cfg` — above external Hiver race, visual, armor, and overhaul mods (check `log.txt` for the exact list of overwritten mods). See the [MEGA All-In-One Compatibility Pack guide](../compatibility/equipment-visuals/animation-collection-pack.md#required-load-order).

### `Give birth` does not appear or fails

- Ensure **Settings → Mods → Playable Hivers → Birth → Allow Queen births** is **On**.
- Ensure the Queen is **alive**, **conscious**, belongs to the player faction, and is **selected** when you **hold right-click** directly on her.
- In multiplayer (Free Clans or Shared Co-op), make sure you control the selected Queen and that the host has **Allow Queen births** enabled. If the birth modal confirms but posts an error, check that your squad/faction is not at the member limit, the Queen has enough hunger, and her cooldown has expired. Failed births never consume hunger or knock out the Queen.

### `Feed` does not appear or stops unexpectedly

- Check that the selected Hiver's own Hive has **Consume corpses** (dead targets) or **Feed on incapacitated** (downed/caged targets) enabled.
- Feeders already at `>= 298 / 300` effective hunger (including stomach food still digesting) see **Feed** greyed out / unavailable (posting `"Already full."` in Faithful mode); feeders that are **zero-hunger robots** (`is robot = true` with `hunger rate <= 0`, such as `Use Unlocked Subraces robotic Queen`), in combat, carrying a body, being carried, down/unconscious, or imprisoned cannot feed. *(Playable Hivers' default hunger-enabled robotic Queens with `hunger rate > 0` **can** feed normally.)*
- Robots/Skeletons, carried targets, unconscious characters resting in a bed, and living player-faction squadmates cannot be fed on.
- See [Predatory Feeding — Troubleshooting and limitations](../mechanics/predatory-feeding.md#troubleshooting-and-limitations).

### Settings changes did not take effect

- Settings marked **Live** in the [Settings Reference](../settings/reference.md) apply immediately (or on next New Game for `Starts`, or next vendor restock for `Blueprints`).
- Settings marked **Restart** (such as **Races → Organic Queens**, external Hive **Enable `<Hive>` compatibility**, per-Hive companion trait propagation toggles like **Propagate Pearl traits to Queen & Praetorian** / **Propagate Primordial swim speed to Praetorian**, and all **Compatibility — ...** toggles) are data-phase settings read from `meitou.user.json` on startup — **restart Meitou Client** after changing them. *(Note: **Use Unlocked Subraces robotic Queen** is hidden and ignored whenever **Races → Organic Queens** is On.)*

### Duplicate Hiver races or missing compatibility features

- Check `log.txt` with `MEITOU_PLAYABLE_HIVERS_DEBUG=1` to confirm the external mod's `.mod` file was detected in `EditData`.
- Verify the external Hive's master toggle (**Enable `<Hive>` compatibility**) is **On** (and restart if you changed it).
- Verify whether the mod is in the [Supported Mods Matrix](../compatibility/overview.md).

## Reporting a bug

First check [Known Issues & Limitations](./known-limitations.md#known-issues) to see if the behavior is already tracked. Otherwise, open an issue on [GitHub Issues](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers/issues) (issues posted on Steam Workshop or Nexus Mods may be missed) and include:

1. Your **Meitou Client** version and **Playable Hivers** version.
2. Your `mods.cfg` load order.
3. Relevant `playable-hivers:` lines from Meitou's `log.txt` (ideally with `MEITOU_PLAYABLE_HIVERS_DEBUG=1`).
4. Steps to reproduce and whether it occurs on a new game or an existing save.
