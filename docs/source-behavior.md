# Source behavior: Queen Start with Birthing

Scope: local read-only inspection of Workshop item `3777203526`, title `Queen Start with Birthing`. No source, data, DLL, configuration, log or asset from that item is present in this repository.

## Package classification

- **Verified** — The package declares `QueenBirth.dll` in `RE_Kenshi.json`; it is a native RE_Kenshi plugin, not a data-only mod.
- **Verified** — `QueenBirth.mod` declares dependencies on `Newwworld.mod` and `rebirth.mod`. With that file enabled, Meitou lists the mod's `Exiled Queen` start, confirming its gameplay records load from the installed package.
- **Verified** — The native source creates a Windows-only plugin using RE_Kenshi/Kenshi headers and hooks the game's `GameWorld` and `OptionsWindow` update methods.

## Player behavior

- **Verified** — The plugin identifies a Queen by a case-sensitive `Queen` substring in race string id or name, or a `57335-Newwworld.mod` substring in the race string id.
- **Verified** — The base `Hive Queen` race record (`57335-Newwworld.mod`) sets `is robot=true`, while the Worker and Soldier Drone race records set it false. The plugin does not change that race flag.
- **Verified** — For a selected Queen, the inventory window adds a `GIVE BIRTH` button and shifts the original Arrange button. At hunger below 1.30 it instead reads `TOO HUNGRY`.
- **Verified** — Selecting the button opens a 176 x 100 floating menu at the pointer with three buttons: `WORKER DRONE (130)`, `SOLDIER DRONE (230)`, and `HIVE PRINCE (230)`. Buttons whose cost exceeds current hunger are disabled.
- **Verified** — A Worker birth costs 1.30 hunger and creates `12-QueenBirth.mod`; Soldier costs 2.30 and creates `10-QueenBirth.mod`; Prince costs 2.30 and creates `11-QueenBirth.mod`.
- **Verified** — A successful attempt deducts the Queen's hunger, forces her unconscious for 10 seconds (gated in the Meitou port by Mods **Queen unconscious after birth**), and spawns the newborn two world X units beside her in the same platoon and faction.
- **Verified** — The newborn starts with hunger 1.75 and is forced unconscious for 600 seconds.
- **Verified** — The plugin can defer opening the normal character editor for the newborn by one frame. Its default is enabled; if the game was paused, the plugin unpauses it and sets speed to 1 before opening the editor.
- **Verified** — The Options MODS tab receives a native checkbox, `OPEN EDITOR ON BIRTH`, persisted as `ShowEditorOnBirth=0|1` under the Windows `LOCALAPPDATA` Kenshi directory. The native plugin also writes a sibling trace log.

## Dependencies and data identifiers

The source refers to the three character ids above and the source Queen character id `13-QueenBirth.mod`. Those identifiers are file-format/data facts needed to call the installed data mod; their records are not copied into this port.

## Compatibility boundary

- **Verified** — Meitou intentionally ignores RE_Kenshi native plugin DLLs. It can read the Workshop package's ordinary FCS data but cannot execute `QueenBirth.dll`.
- **Verified** — The source plugin's behavior is code-specialized: it dynamically injects native UI and calls native character-factory/medical/editor APIs. An FCS-only port cannot faithfully express it.
