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

    static readonly (string RaceId, bool IsDeadhive)[] DirectVanillaRaceSpecs =
    [
        (HiveLineageRegistry.VanillaHiveWorkerId, false),
        (HiveLineageRegistry.VanillaHiveSoldierId, false),
        (HiveLineageRegistry.VanillaHivePrinceId, false),
        (HiverRaceRegistry.SouthernWorkerId, false),
        (HiverRaceRegistry.SouthernSoldierId, false),
        (HiverRaceRegistry.SouthernPrinceId, false),
        (HiverRaceRegistry.DeadhiveWorkerId, true),
        (HiverRaceRegistry.DeadhiveSoldierId, true),
        (HiverRaceRegistry.DeadhivePrinceId, true),
    ];

    /// <summary>Returns whether <c>Ultimate Hive Mod.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find("24-Ultimate Hive Mod.mod") is { Type: FcsRecordType.Race }
                || db.Find("13-Ultimate Hive Mod.mod") is { Type: FcsRecordType.Race }
                || db.Find("27-Ultimate Hive Mod.mod") is { Type: FcsRecordType.RaceGroup }
                || db.Find(HiveLineageRegistry.UhmDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup }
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

        int touched = 0;

        var darkRaceIds = session.Lineages.GetPlayableRaceIdsForHive(HiveId.Dark);
        var primordialWeatherRaceIds = session.Lineages.GetPlayableRaceIdsForHive(HiveId.Primordial);
        var primordialRebalanceRaceIds = primordialWeatherRaceIds
            .Where(id => session.Lineages.TryGetPlayableCaste(id, out var caste) && caste != HiveCaste.Praetorian)
            .ToList();
        string? darkQueenId = darkRaceIds.FirstOrDefault(id =>
            session.Lineages.TryGetPlayableCaste(id, out var caste) && caste == HiveCaste.Queen);
        string? darkPraetorianId = darkRaceIds.FirstOrDefault(id =>
            session.Lineages.TryGetPlayableCaste(id, out var caste) && caste == HiveCaste.Praetorian);

        // 1. Per-Hive Weather Immunities (applied wholesale across Western, Southern, Queens, Dark, Primordial)
        if (useWeather)
        {
            foreach (string westId in new[]
            {
                HiveLineageRegistry.VanillaHiveWorkerId,
                HiveLineageRegistry.VanillaHiveSoldierId,
                HiveLineageRegistry.VanillaHivePrinceId,
                HiverRaceRegistry.WesternPraetorianId,
            })
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, westId, WeatherAffecting.Gas))
                    touched++;
            }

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

            foreach (string darkId in darkRaceIds)
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, darkId, WeatherAffecting.DustStorm))
                    touched++;
            }

            foreach (string primId in primordialWeatherRaceIds)
            {
                if (CompatRaceMechanics.AppendWeatherImmunity(session, primId, WeatherAffecting.Gas))
                    touched++;
                if (CompatRaceMechanics.AppendWeatherImmunity(session, primId, WeatherAffecting.Burning))
                    touched++;
            }
        }
        else
        {
            bool uweGasEnabled = UniversalWastelandExpansionCompat.IsPresent(session.Data)
                && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweGasImmunity), defaultValue: true);

            foreach (string westId in new[]
            {
                HiveLineageRegistry.VanillaHiveWorkerId,
                HiveLineageRegistry.VanillaHiveSoldierId,
                HiveLineageRegistry.VanillaHivePrinceId,
            })
            {
                // Preserve UWE's active Gas immunity on Western Hive Soldier when both UWE and UHM are loaded.
                if (uweGasEnabled && string.Equals(westId, HiveLineageRegistry.VanillaHiveSoldierId, StringComparison.Ordinal))
                    continue;

                if (CompatRaceMechanics.RestoreWeatherImmunityFromBase(session, westId, WeatherAffecting.Gas))
                    touched++;
            }

            foreach (string southId in new[]
            {
                HiverRaceRegistry.SouthernWorkerId,
                HiverRaceRegistry.SouthernSoldierId,
                HiverRaceRegistry.SouthernPrinceId,
            })
            {
                if (CompatRaceMechanics.RestoreWeatherImmunityFromBase(session, southId, WeatherAffecting.Burning))
                    touched++;
            }

            if (CompatRaceMechanics.RemoveWeatherImmunity(session, HiverRaceRegistry.WesternPraetorianId, WeatherAffecting.Gas))
                touched++;
            if (CompatRaceMechanics.RemoveWeatherImmunity(session, HiverRaceRegistry.SouthernPraetorianId, WeatherAffecting.Burning))
                touched++;

            foreach (string darkId in darkRaceIds)
            {
                if (CompatRaceMechanics.RemoveWeatherImmunity(session, darkId, WeatherAffecting.DustStorm))
                    touched++;
            }

            foreach (string primId in primordialWeatherRaceIds)
            {
                if (CompatRaceMechanics.RemoveWeatherImmunity(session, primId, WeatherAffecting.Gas))
                    touched++;
                if (CompatRaceMechanics.RemoveWeatherImmunity(session, primId, WeatherAffecting.Burning))
                    touched++;
            }
        }

        // 2. Hive & Queen Stat / Regeneration / Anatomy Rebalance
        //    (Vanilla Southern & Deadhive non-Queens already carry UHM's edits directly; propagate to explicit Queens.)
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
        }
        else
        {
            bool uweRebalanceEnabled = UniversalWastelandExpansionCompat.IsPresent(session.Data)
                && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweHiveRebalance), defaultValue: true);

            // Reverse UHM's race-attribute rebalance on the 9 shared vanilla races using clean BaseGameData
            // (skipped if UWE's rebalance is simultaneously enabled so we don't clobber UWE's active overhaul).
            if (session.BaseGameData is null)
            {
                session.Log("compat UHM: BaseGameData unavailable; cannot revert vanilla race attributes when UseUhmHiveRebalance=false");
            }
            else if (!uweRebalanceEnabled)
            {
                foreach (var (raceId, isDeadhive) in DirectVanillaRaceSpecs)
                {
                    bool hasRestored = false;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "heal rate"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "bleed rate"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "max blood"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "min blood"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "strength"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "dexterity"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "combat move speed mult"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "vision range mult"))
                        hasRestored = true;
                    if (isDeadhive && CompatRaceMechanics.RestoreFloatFromBase(session, raceId, "hunger rate"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreIntFromBase(session, raceId, "speed max skill"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreIntFromBase(session, raceId, "blood colour"))
                        hasRestored = true;
                    if (CompatRaceMechanics.RestoreAnatomyFromBase(session, raceId))
                        hasRestored = true;

                    if (hasRestored)
                        touched++;
                }
            }

            // Restore Hives Expanded Praetorian baseline floats (UHM edits heal rate, strength, hunger rate in-place),
            // skipped if UWE's rebalance is simultaneously enabled so UHM opt-out never clobbers UWE's Praetorian stats.
            if (HivesExpanded.IsPresent(session.Data) && !uweRebalanceEnabled)
            {
                foreach (string praeId in new[]
                {
                    HiverRaceRegistry.WesternPraetorianId,
                    HiverRaceRegistry.SouthernPraetorianId,
                    HiverRaceRegistry.DeadhivePraetorianId,
                })
                {
                    if (!session.HasRace(praeId))
                        continue;

                    var praeEdit = session.GetOrEdit(praeId);
                    praeEdit.Floats["heal rate"] = 1.0f;
                    praeEdit.Floats["strength"] = 1.1f;
                    praeEdit.Floats["hunger rate"] = 3.0f;
                    touched++;
                }
            }

            // Restore source-mod baselines for UHM-mutated external races (Dark Queen/Praetorian, Pearl, Primordial)
            if (darkQueenId is not null && session.HasRace(darkQueenId))
            {
                var darkQueen = session.GetOrEdit(darkQueenId);
                darkQueen.Floats["heal rate"] = 3.0f;
                darkQueen.Floats["bleed rate"] = 0.15f;
                darkQueen.Floats["combat move speed mult"] = 1.35f;
                darkQueen.Floats["vision range mult"] = 1.0f;
                darkQueen.Ints["speed min skill"] = 80;
                darkQueen.Ints["speed max skill"] = 135;
                touched++;
            }

            if (darkPraetorianId is not null && session.HasRace(darkPraetorianId))
            {
                var darkPrae = session.GetOrEdit(darkPraetorianId);
                darkPrae.Bools["self healing"] = true;
                darkPrae.Floats["heal rate"] = 1.0f;
                touched++;
            }

            foreach (string pearlId in session.Lineages.GetPlayableRaceIdsForHive(HiveId.Pearl))
            {
                if (!session.Lineages.TryGetPlayableCaste(pearlId, out var caste))
                    continue;
                if (caste == HiveCaste.Worker)
                    RestorePearlBaseline(session, pearlId, healRate: 4.0f, hungerRate: 0.6f, ref touched);
                else if (caste == HiveCaste.Soldier)
                    RestorePearlBaseline(session, pearlId, healRate: 5.0f, hungerRate: 0.7f, ref touched);
                else if (caste == HiveCaste.Prince)
                    RestorePearlBaseline(session, pearlId, healRate: 5.0f, hungerRate: 0.6f, ref touched);
            }

            foreach (string primId in primordialRebalanceRaceIds)
            {
                if (!session.Lineages.TryGetPlayableCaste(primId, out var caste))
                    continue;
                bool isQueen = caste == HiveCaste.Queen;
                RestorePrimordialBaseline(session, primId, hungerRate: isQueen ? 2.0f : 0.5f, isQueen: isQueen, ref touched);
            }
        }

        // 3. Shared Queen natural armour (standardized Queen shirt-slot unlocking runs in CompatRaceMechanics.ReconcileHiverEquipmentSlots)
        touched += CompatRaceMechanics.ApplyQueenNaturalArmourIfEnabled(session);

        session.Log(FormattableString.Invariant(
            $"compat UHM: applied {touched} update(s) (weather={useWeather}, rebalance={useRebalance})"));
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
