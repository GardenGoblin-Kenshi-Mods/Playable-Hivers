---
title: Southern Hive Queen and Fog Queen (Queen Retexture)
description: Recommended visual mod compatibility for Southern Hive Queen and Deadhive Queen meshes, textures, stats, blood colours, and dialogue in Playable Hivers.
---

## Mod links & attribution

| Role | Mod | Steam Workshop | `.mod` File | Required? |
| --- | --- | --- | --- | --- |
| **Recommended Visual Mod** | **Southern Hive Queen and Fog Queen** | [Workshop `1737749536`](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536) | `QueenRetexture.mod` | Optional (Recommended; load in any order) |

All custom Southern Hive Queen and Fog Queen meshes, textures, heads, blood colours, severed limbs, and dialogue belong to the original Steam Workshop creator(s) — see the [Steam Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=1737749536) for full credits.

---

## What happens with vs. without `QueenRetexture.mod`

- **Without `QueenRetexture.mod`:** Playable Hivers works completely normally — Southern Hive Queen and Deadhive Queen fall back cleanly to Western Hive Queen visuals, and **Compatibility — Queen Retexture** stays hidden in Settings.
- **With `QueenRetexture.mod` (in any load order):** Playable Hivers borrows its distinct visuals and optional traits onto Playable Hivers' Southern Hive Queen (`37`) and Deadhive Queen (`41`) while suppressing its competing duplicate Queen entries (`1535101`, `1535099`) from character creation.

## Preserved from `QueenRetexture.mod` vs. Playable Hivers integration

- **Alternate Queen meshes & heads** (**Compatibility — Queen Retexture → Use alternate Queen meshes**, default **On**, **Restart**): Copies Southern Hive Queen and Fog Queen body meshes, textures, and heads onto Playable Hivers' Southern Hive Queen and Deadhive Queen. Turn Off to keep all three native Queens on the Western Hive Queen mesh.
- **Queen Retexture stats, blood & severed limbs** (**Compatibility — Queen Retexture → Use Queen Retexture stats & traits**, default **On**, **Restart**): Propagates `QueenRetexture.mod`'s custom Queen stats (`hunger rate = 1.5`, speed `70–140`, bleed `0.1`, max blood `75`), lineage blood colours, and Southern/Deadhive `severed limbs` onto Southern and Deadhive Queens (while keeping `is robot` governed by **Races → Organic Queens** — native Queens default to robotic unless **Races → Organic Queens** is On). *(When `Ultimate Hive Mod.mod` is also loaded with **Apply UHM Hive & Queen stat rebalance** On, Playable Hivers keeps uniform UHM Queen stats across `33`/`37`/`41` while still inheriting `QueenRetexture.mod`'s lineage `blood colour` and `severed limbs`.)*
- **`"QUEENIE!"` dialogue (`4999116`):** Automatically propagated to **all active playable Queens** (Western `33`, Southern `37`, Deadhive `41`, and all enabled external Queens), gated by `Target is Hive Queen` (`DC 400002 == 1`) and `Reject other Hives` (`DC 400000 == 0`).
- **Competing race & group suppression:** Playable Hivers hides `1535101-QueenRetexture.mod`, `1535099-QueenRetexture.mod`, and `QueenRetexture.mod`'s duplicate `Dead Hive` race group (`1535103-QueenRetexture.mod`) from character creation so Western, Southern, and Deadhive Queens all appear once under their canonical groups and obey **Races → Playable Queens** identically in any load order, without mutating `QueenRetexture.mod`'s own Queen race records.

See exact setting details in [Settings Reference — Compatibility Settings](../../settings/reference.md#compatibility-settings).
