using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Ultimate Hive Mod</c> (<c>Ultimate Hive Mod.mod</c>, Workshop <c>3178825357</c>).
/// Propagates UHM's per-Hive weather immunities, Hive Queen self-healing/physiology, Hive stat/anatomy
/// rebalance, equipment slot unlocks, and Hive Queen natural armour onto Playable Hivers' vanilla-derived
/// Hivers (<c>33</c>–<c>41</c>), and provides clean opt-out restoration of source-mod baselines for
/// UHM-edited external clones (<c>68</c>–<c>70</c>, <c>100</c>–<c>134</c>).
/// Never mutates external NPC records.
/// </summary>
static class UltimateHiveModCompat
{
    public const string ModFileName = "Ultimate Hive Mod.mod";

    static readonly string[] VanillaDerivedQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    static readonly (string PlayableId, string VanillaSourceId, bool IsDeadhive)[] VanillaNonQueenPairs =
    [
        (HiverRaceRegistry.SouthernWorkerId, HiverRaceRegistry.VanillaSouthernWorkerId, false),
        (HiverRaceRegistry.SouthernSoldierId, HiverRaceRegistry.VanillaSouthernSoldierId, false),
        (HiverRaceRegistry.SouthernPrinceId, HiverRaceRegistry.VanillaSouthernPrinceId, false),
        (HiverRaceRegistry.DeadhiveWorkerId, HiverRaceRegistry.VanillaDeadhiveWorkerId, true),
        (HiverRaceRegistry.DeadhiveSoldierId, HiverRaceRegistry.VanillaDeadhiveSoldierId, true),
        (HiverRaceRegistry.DeadhivePrinceId, HiverRaceRegistry.VanillaDeadhivePrinceId, true),
    ];

    static readonly string[] DarkCloneIds =
    [
        "130-PlayableHivers.mod",
        "131-PlayableHivers.mod",
        "132-PlayableHivers.mod",
        "133-PlayableHivers.mod",
        "134-PlayableHivers.mod",
    ];

    static readonly string[] PrimordialCloneIds =
    [
        "110-PlayableHivers.mod",
        "111-PlayableHivers.mod",
        "112-PlayableHivers.mod",
        "113-PlayableHivers.mod",
    ];

    static readonly string[] HivesExpandedPraetorianIds =
    [
        HiverRaceRegistry.WesternPraetorianId,
        HiverRaceRegistry.SouthernPraetorianId,
        HiverRaceRegistry.DeadhivePraetorianId,
    ];

    /// <summary>Returns whether <c>Ultimate Hive Mod.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find("24-Ultimate Hive Mod.mod") is { Type: FcsRecordType.Race }
                || db.Find("13-Ultimate Hive Mod.mod") is { Type: FcsRecordType.Race }
                || (db.Find(HiverRaceRegistry.VanillaHiveQueenId) is { Type: FcsRecordType.Race } q
                    && q.GetBool("self healing")));

    /// <summary>
    /// Data-phase (<c>EditData</c>, runs after <see cref="UniversalWastelandExpansionCompat"/> and
    /// <see cref="JustAHiverModCompat"/>): applies or reverts UHM weather immunities, Hive/Queen rebalance,
    /// slot unlocks, and Queen natural armour.
    /// </summary>
    public static int EditData(CompatEditSession session)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasUltimateHiveMod = true;

        bool useWeather = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUhmWeatherImmunities), defaultValue: true);
        bool useRebalance = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUhmHiveRebalance), defaultValue: true);
        bool useSlotUnlocks = session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUhmSlotUnlocks), defaultValue: true);

        int touched = 0;

        // 1. Per-Hive Weather Immunities
        if (useWeather)
        {
            if (CompatRaceMechanics.AppendWeatherImmunity(session, HiverRaceRegistry.WesternPraetorianId, WeatherAffecting.Gas))
                touched++;

            foreach (string southId in new[]
            {
                HiverRaceRegistry.SouthernWorkerId,
                HiverRaceRegistry.SouthernSoldierId,
                HiverRaceRegistry.SouthernPrinceId,
                HiverRaceRegistry.SouthernPraetorianId,
            })
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, southId, WeatherAffecting.Burning))
                    touched++;
            }

            foreach (string queenId in VanillaDerivedQueenIds)
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, queenId, WeatherAffecting.Gas))
                    touched++;
                if (CompatRaceMechanics.AppendWeatherImmunity(session, queenId, WeatherAffecting.Burning))
                    touched++;
                if (CompatRaceMechanics.AppendWeatherImmunity(session, queenId, WeatherAffecting.DustStorm))
                    touched++;
            }

            foreach (string darkId in DarkCloneIds)
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, darkId, WeatherAffecting.DustStorm))
                    touched++;
            }

            foreach (string primId in PrimordialCloneIds)
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, primId, WeatherAffecting.Gas))
                    touched++;
                if (CompatRaceMechanics.AppendWeatherImmunity(session, primId, WeatherAffecting.Burning))
                    touched++;
            }
        }
        else
        {
            if (CompatRaceMechanics.RemoveWeatherImmunity(session, HiverRaceRegistry.WesternPraetorianId, WeatherAffecting.Gas))
                touched++;
            if (CompatRaceMechanics.RemoveWeatherImmunity(session, HiverRaceRegistry.SouthernPraetorianId, WeatherAffecting.Burning))
                touched++;

            foreach (string darkId in DarkCloneIds)
            {
                if (CompatRaceMechanics.RemoveWeatherImmunity(session, darkId, WeatherAffecting.DustStorm))
                    touched++;
            }

            foreach (string primId in PrimordialCloneIds)
            {
                if (CompatRaceMechanics.RemoveWeatherImmunity(session, primId, WeatherAffecting.Gas))
                    touched++;
                if (CompatRaceMechanics.RemoveWeatherImmunity(session, primId, WeatherAffecting.Burning))
                    touched++;
            }
        }

        // 2. Hive & Queen Stat / Regeneration / Anatomy Rebalance
        if (useRebalance)
        {
            // Hive Queen physiology (33, 37, 41)
            if (session.Data.Find(HiverRaceRegistry.VanillaHiveQueenId) is { Type: FcsRecordType.Race } queenSource)
            {
                foreach (string queenId in VanillaDerivedQueenIds)
                {
                    if (!session.HasRace(queenId))
                        continue;

                    var edit = session.GetOrEdit(queenId);
                    if (queenSource.GetBool("self healing"))
                        edit.Bools["self healing"] = true;
                    CopyFloatIfPositive(queenSource, edit, "max blood");
                    CopyFloatIfPositive(queenSource, edit, "min blood");
                    CopyFloatIfPositive(queenSource, edit, "strength");
                    CopyFloatIfPositive(queenSource, edit, "vision range mult");
                    CompatRaceMechanics.MergeAnatomyFrom(session, queenId, queenSource);
                    touched++;
                }
            }

            // Southern (34-36) & Deadhive (38-40) rebalance
            foreach (var (playableId, sourceId, isDeadhive) in VanillaNonQueenPairs)
            {
                if (!session.HasRace(playableId)
                    || session.Data.Find(sourceId) is not { Type: FcsRecordType.Race } source)
                {
                    continue;
                }

                var edit = session.GetOrEdit(playableId);
                CopyFloatIfPositive(source, edit, "heal rate");
                CopyFloatIfPositive(source, edit, "bleed rate");
                CopyFloatIfPositive(source, edit, "max blood");
                CopyFloatIfPositive(source, edit, "min blood");
                CopyFloatIfPositive(source, edit, "strength");
                CopyFloatIfPositive(source, edit, "dexterity");
                CopyFloatIfPositive(source, edit, "combat move speed mult");
                CopyFloatIfPositive(source, edit, "vision range mult");
                if (isDeadhive)
                    CopyFloatIfPositive(source, edit, "hunger rate");
                if (source.Ints.TryGetValue("speed max skill", out int maxSpeed) && maxSpeed > 0)
                    edit.Ints["speed max skill"] = maxSpeed;
                if (source.Ints.TryGetValue("blood colour", out int bloodColour) && bloodColour != 0)
                    edit.Ints["blood colour"] = bloodColour;

                CompatRaceMechanics.MergeAnatomyFrom(session, playableId, source);
                touched++;
            }
        }
        else
        {
            // Restore source-mod baselines for UHM-mutated external clones (Dark, Pearl, Primordial)
            if (session.HasRace("134-PlayableHivers.mod"))
            {
                var darkPrae = session.GetOrEdit("134-PlayableHivers.mod");
                darkPrae.Bools["self healing"] = true;
                darkPrae.Floats["heal rate"] = 1.0f;
                touched++;
            }

            RestorePearlBaseline(session, "100-PlayableHivers.mod", healRate: 4.0f, hungerRate: 0.6f, ref touched);
            RestorePearlBaseline(session, "101-PlayableHivers.mod", healRate: 5.0f, hungerRate: 0.7f, ref touched);
            RestorePearlBaseline(session, "102-PlayableHivers.mod", healRate: 5.0f, hungerRate: 0.6f, ref touched);

            RestorePrimordialBaseline(session, "110-PlayableHivers.mod", hungerRate: 0.5f, isQueen: false, ref touched);
            RestorePrimordialBaseline(session, "111-PlayableHivers.mod", hungerRate: 0.5f, isQueen: false, ref touched);
            RestorePrimordialBaseline(session, "112-PlayableHivers.mod", hungerRate: 0.5f, isQueen: false, ref touched);
            RestorePrimordialBaseline(session, "113-PlayableHivers.mod", hungerRate: 2.0f, isQueen: true, ref touched);
        }

        // 3. UHM Equipment Shirt Slot Unlocks (Soldier/Praetorian Hiver Shell hats handled via ApplyHiverShellHelmets)
        bool jhmSlotUnlocksActive = session.Lineages.HasJustAHiverMod
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.ApplyJustAHiverModSlotUnlocks), defaultValue: true);
        bool pfixShirtUnlocksActive = session.Lineages.HasPraetorianFixMod
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.ApplyPraetorianFixShirtUnlocks), defaultValue: true);

        if (useSlotUnlocks)
        {
            foreach (string shirtUnlockId in new[]
            {
                HiverRaceRegistry.WesternQueenId,
                HiverRaceRegistry.SouthernQueenId,
                HiverRaceRegistry.DeadhiveQueenId,
                HiverRaceRegistry.DeadhiveWorkerId,
                HiverRaceRegistry.DeadhiveSoldierId,
                HiverRaceRegistry.DeadhivePrinceId,
                HiverRaceRegistry.WesternPraetorianId,
                HiverRaceRegistry.SouthernPraetorianId,
                HiverRaceRegistry.DeadhivePraetorianId,
                "134-PlayableHivers.mod",
            })
            {
                if (!session.HasRace(shirtUnlockId))
                    continue;

                session.GetOrEdit(shirtUnlockId).Bools["no shirts"] = false;
                touched++;
            }
        }
        else
        {
            if (!pfixShirtUnlocksActive)
            {
                foreach (string praeId in HivesExpandedPraetorianIds)
                {
                    if (!session.HasRace(praeId))
                        continue;

                    session.GetOrEdit(praeId).Bools["no shirts"] = true;
                    touched++;
                }
            }

            if (session.HasRace("134-PlayableHivers.mod"))
            {
                session.GetOrEdit("134-PlayableHivers.mod").Bools["no shirts"] = true;
                touched++;
            }

            if (!jhmSlotUnlocksActive && !pfixShirtUnlocksActive)
            {
                // Ensure vanilla-derived Queens stay on no shirts = true when UWE rebalance is not also unlocking them
                bool uweUnlocksShirts = session.Lineages.HasUniversalWastelandExpansion
                    && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweHiveRebalance), defaultValue: true);
                if (!uweUnlocksShirts)
                {
                    foreach (string queenId in VanillaDerivedQueenIds)
                    {
                        if (session.HasRace(queenId))
                            session.GetOrEdit(queenId).Bools["no shirts"] = true;
                    }
                }
            }
        }

        // 4. Shared Soldier/Praetorian Hiver Shell helmet compatibility & Queen natural armour
        touched += CompatRaceMechanics.ApplyHiverShellHelmetCompatibility(session);
        touched += CompatRaceMechanics.ApplyQueenNaturalArmourIfEnabled(session);

        session.Log(FormattableString.Invariant(
            $"compat UHM: applied {touched} update(s) (weather={useWeather}, rebalance={useRebalance}, slots={useSlotUnlocks})"));
        return touched;
    }

    static void CopyFloatIfPositive(GameRecord source, FcsRecord edit, string field)
    {
        if (source.Floats.TryGetValue(field, out float value) && value > 0f)
            edit.Floats[field] = value;
    }

    static void RestorePearlBaseline(CompatEditSession session, string raceId, float healRate, float hungerRate, ref int touched)
    {
        if (!session.HasRace(raceId))
            return;

        var edit = session.GetOrEdit(raceId);
        edit.Floats["heal rate"] = healRate;
        edit.Floats["bleed rate"] = 0.15f;
        edit.Floats["hunger rate"] = hungerRate;
        touched++;
    }

    static void RestorePrimordialBaseline(CompatEditSession session, string raceId, float hungerRate, bool isQueen, ref int touched)
    {
        if (!session.HasRace(raceId))
            return;

        var edit = session.GetOrEdit(raceId);
        edit.Floats["heal rate"] = 1.0f;
        edit.Floats["min blood"] = 50f;
        edit.Floats["max blood"] = 50f;
        edit.Floats["hunger rate"] = hungerRate;
        if (isQueen)
            edit.Bools["self healing"] = false;
        touched++;
    }
}
