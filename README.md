![Playable Hivers](assets/Playable_Hivers_readme_banner.png)

# Playable Hivers - A meitou client mod for Kenshi

Play as Hive, Southern Hive, and Fogmen — including Queens who give birth into your squad. Hold right-click a selected Queen for Give birth actions; pair with Workshop Southern Hive Queen and Fog Queen for Southern/Fog looks.

## Features

- Makes Hive, Southern Hive, and Fogmen playable as separate groups with matching Worker/Praetorian/Prince and organic Queens.
- Exiled Queen and Exiled Troupe starts; Hive Buildings research unlocks commune hut, queen hut, doors, and throne.
- Requires Workshop `QueenRetexture.mod` (Southern Hive Queen and Fog Queen, item `1737749536`) ahead in the load order; **Compatibility → Use alternate Queen meshes** borrows Southern/Fog looks at data load.
- Hold right-click a selected player Queen for four `Give birth:` actions (Drone, Praetorian, Prince, Queen) into the current player squad.
- Hunger costs scale by form; Fogmen births cost one third. Newborns open the recruit editor; optional Queen KO after birth.
- Port-owned Hiver races eat Raw Meat / Foul Raw Meat and inherit Hive Worker weather/acid immunity fields.
- Optional Playable Hivers × Kenshi Kids Patch: child counterparts and child births when Kenshi Kids is also installed; without it, births stay adults.

## Screenshots

Screenshots live under `assets/screenshots/` in this mod repository (documentation assets; not package payload unless a packager copies them).

![Screenshot placeholder](assets/screenshots/placeholder_1080p.png)

## Requirements

- **[Meitou Client](https://github.com/MeitouEngine/MeitouClient)** (latest compatible build for `>=0.22.2 <0.23.0`)
- **[Southern Hive Queen and Fog Queen](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536)** (`QueenRetexture.mod`, item `1737749536`) ([Nexus Mods placeholder](https://www.nexusmods.com/kenshi/mods/placeholder)) — **required** upstream dependency; must load ahead of `PlayableHivers.mod` in the load order.

### Optional Compatibility Layers

- **[Playable Hivers × Kenshi Kids Patch](https://github.com/GardenGoblin-Kenshi-Mods/Playable-Hivers-Kenshi-Kids-Patch)** ([Steam Workshop placeholder](https://steamcommunity.com/sharedfiles/filedetails/?id=placeholder) / [Nexus Mods placeholder](https://www.nexusmods.com/kenshi/mods/placeholder)) — optional compatibility patch; provides child Hiver counterparts and child births when Kenshi Kids is also installed.

## AI disclosure

This mod is designed, architected, and reviewed by me, but much of the code is AI-generated. Documentation and supporting development tools also contain AI-generated content. <u>**This mod does not contain any AI generated art, models, prose, or audio.**</u>

I respect the strong feelings surrounding AI and deeply share the concerns about its impact on artists, workers, communities, and the environment. These are real problems that deserve meaningful action. I encourage those who feel strongly about these issues to push for protections and accountability through their local and national governments.

For me, AI is also a tool that makes creative projects like this more accessible. I work a demanding job, and AI allows me to put my 14 years of software development experience and love for these games toward bringing ideas I'd like to see in the game to life. Without it, many of these ideas would likely remain just that. I'm glad to be able to share them, and I hope you enjoy them too.

## Documentation

- `docs/package.md`: acceptance brief, package/stage instructions, and debug trace.
- `docs/source-behavior.md`: inspected source behavior.
- `docs/implementation-notes.md`: port mapping and intentional differences.
- [`playable-hivers-kenshi-kids-bridge`](../playable-hivers-kenshi-kids-bridge/README.md): optional Playable Hivers × Kenshi Kids Patch (ownership in `../playable-hivers-kenshi-kids-bridge/docs/ownership.md`).
- `AGENTS.md`: mod-local agent guidance complementary to the Factory skills.
