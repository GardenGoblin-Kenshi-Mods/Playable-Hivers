using System.Diagnostics.CodeAnalysis;
using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>Hive lineage family for explicit cross-mod race mappings.</summary>
public enum HiveFamily
{
    Western,
    Southern,
    Deadhive,
}

/// <summary>Hive caste for explicit cross-mod race mappings.</summary>
public enum HiveCaste
{
    Worker,
    Soldier,
    Prince,
    Queen,
    Praetorian,
}

/// <summary>
/// Explicit mapping from an external or vanilla NPC/unlock <c>RACE</c> StringId to Playable Hivers'
/// canonical playable equivalent(s).
/// </summary>
/// <param name="SourceRaceId">Original NPC or third-party unlock race StringId.</param>
/// <param name="SwapTargetId">Canonical 1-to-1 Playable Hivers race StringId for player conversion.</param>
/// <param name="DerivedPlayableIds">Playable Hivers race StringIds that inherit equipment/dialogue/start rules from <paramref name="SourceRaceId"/>.</param>
/// <param name="Family">Hive lineage family.</param>
/// <param name="Caste">Hive caste.</param>
/// <param name="SuppressInCreation">Whether <paramref name="SourceRaceId"/> is hidden from character creation when <paramref name="SwapTargetId"/> exists.</param>
public sealed record HiverRaceMapping(
    string SourceRaceId,
    string SwapTargetId,
    IReadOnlyList<string> DerivedPlayableIds,
    HiveFamily Family,
    HiveCaste Caste,
    bool SuppressInCreation = true);

/// <summary>
/// Central registry of explicit source-to-playable Hiver race mappings shared by character-creation
/// visibility filtering, player-only race conversion, dialogue reconciliation, equipment propagation,
/// and new-game scenario reconciliation.
/// </summary>
public static class HiverRaceRegistry
{
    // Vanilla & Playable Hivers canonical race IDs.
    public const string VanillaHiveQueenId = "57335-Newwworld.mod";
    public const string VanillaSouthernPrinceId = "57770-Newwworld.mod";
    public const string VanillaSouthernSoldierId = "57771-Newwworld.mod";
    public const string VanillaSouthernWorkerId = "57772-Newwworld.mod";
    public const string VanillaDeadhiveWorkerId = "42027-rebirth.mod";
    public const string VanillaDeadhiveSoldierId = "42031-rebirth.mod";
    public const string VanillaDeadhivePrinceId = "18915-small_changes_otto.mod";

    public const string WesternQueenId = "33-PlayableHivers.mod";
    public const string SouthernWorkerId = "34-PlayableHivers.mod";
    public const string SouthernSoldierId = "35-PlayableHivers.mod";
    public const string SouthernPrinceId = "36-PlayableHivers.mod";
    public const string SouthernQueenId = "37-PlayableHivers.mod";
    public const string DeadhiveWorkerId = "38-PlayableHivers.mod";
    public const string DeadhiveSoldierId = "39-PlayableHivers.mod";
    public const string DeadhivePrinceId = "40-PlayableHivers.mod";
    public const string DeadhiveQueenId = "41-PlayableHivers.mod";

    // Runtime-cloned Hives Expanded Praetorian race IDs (created only when Hiver_Expansion is present).
    public const string WesternPraetorianId = "68-PlayableHivers.mod";
    public const string SouthernPraetorianId = "69-PlayableHivers.mod";
    public const string DeadhivePraetorianId = "70-PlayableHivers.mod";

    // Known third-party race IDs.
    public const string UnlockedSubracesQueenId = "1535114-UnlockRaces.mod";
    public const string QueenRetextureSouthernQueenId = "1535101-QueenRetexture.mod";
    public const string QueenRetextureDeadhiveQueenId = "1535099-QueenRetexture.mod";
    public const string HivesExpandedWesternPraetorianId = "1535109-Hiver_Expansion.mod";
    public const string HivesExpandedSouthernPraetorianId = "1535117-Hiver_Expansion.mod";
    public const string HivesExpandedDeadhivePraetorianId = "1535116-Hiver_Expansion.mod";

    static readonly HiverRaceMapping[] s_mappings =
    [
        // Vanilla NPC Hivers (also unlocked by Playable Races Unlocked / Unlocked Subraces).
        new(
            VanillaHiveQueenId,
            WesternQueenId,
            [WesternQueenId, SouthernQueenId, DeadhiveQueenId],
            HiveFamily.Western,
            HiveCaste.Queen),
        new(
            VanillaSouthernWorkerId,
            SouthernWorkerId,
            [SouthernWorkerId],
            HiveFamily.Southern,
            HiveCaste.Worker),
        new(
            VanillaSouthernSoldierId,
            SouthernSoldierId,
            [SouthernSoldierId],
            HiveFamily.Southern,
            HiveCaste.Soldier),
        new(
            VanillaSouthernPrinceId,
            SouthernPrinceId,
            [SouthernPrinceId],
            HiveFamily.Southern,
            HiveCaste.Prince),
        new(
            VanillaDeadhiveWorkerId,
            DeadhiveWorkerId,
            [DeadhiveWorkerId],
            HiveFamily.Deadhive,
            HiveCaste.Worker),
        new(
            VanillaDeadhiveSoldierId,
            DeadhiveSoldierId,
            [DeadhiveSoldierId],
            HiveFamily.Deadhive,
            HiveCaste.Soldier),
        new(
            VanillaDeadhivePrinceId,
            DeadhivePrinceId,
            [DeadhivePrinceId],
            HiveFamily.Deadhive,
            HiveCaste.Prince),

        // Unlocked Subraces competing playable Queen.
        new(
            UnlockedSubracesQueenId,
            WesternQueenId,
            [WesternQueenId],
            HiveFamily.Western,
            HiveCaste.Queen),

        // Queen Retexture competing playable Queens.
        new(
            QueenRetextureSouthernQueenId,
            SouthernQueenId,
            [SouthernQueenId],
            HiveFamily.Southern,
            HiveCaste.Queen),
        new(
            QueenRetextureDeadhiveQueenId,
            DeadhiveQueenId,
            [DeadhiveQueenId],
            HiveFamily.Deadhive,
            HiveCaste.Queen),

        // Hives Expanded distinct giant Praetorian castes.
        new(
            HivesExpandedWesternPraetorianId,
            WesternPraetorianId,
            [WesternPraetorianId],
            HiveFamily.Western,
            HiveCaste.Praetorian),
        new(
            HivesExpandedSouthernPraetorianId,
            SouthernPraetorianId,
            [SouthernPraetorianId],
            HiveFamily.Southern,
            HiveCaste.Praetorian),
        new(
            HivesExpandedDeadhivePraetorianId,
            DeadhivePraetorianId,
            [DeadhivePraetorianId],
            HiveFamily.Deadhive,
            HiveCaste.Praetorian),
    ];

    static readonly Dictionary<string, HiverRaceMapping> s_bySource =
        s_mappings.ToDictionary(mapping => mapping.SourceRaceId, StringComparer.Ordinal);

    static readonly HashSet<string> s_playablePraetorianIds = new(StringComparer.Ordinal)
    {
        WesternPraetorianId,
        SouthernPraetorianId,
        DeadhivePraetorianId,
    };

    /// <summary>All registered explicit source-to-playable Hiver race mappings.</summary>
    public static IReadOnlyList<HiverRaceMapping> All => s_mappings;

    /// <summary>Looks up a mapping by <paramref name="sourceRaceId"/>.</summary>
    public static bool TryGetMapping(string? sourceRaceId, [NotNullWhen(true)] out HiverRaceMapping? mapping)
    {
        if (string.IsNullOrEmpty(sourceRaceId))
        {
            mapping = null;
            return false;
        }

        return s_bySource.TryGetValue(sourceRaceId, out mapping);
    }

    /// <summary>
    /// Resolves the canonical 1-to-1 Playable Hivers target race ID for <paramref name="sourceRaceId"/>,
    /// requiring that target race to be loaded in <paramref name="database"/>.
    /// </summary>
    public static bool TryMapToPlayable(
        GameDatabase? database,
        string? sourceRaceId,
        [NotNullWhen(true)] out string? playableRaceId)
    {
        if (database is not null
            && TryGetMapping(sourceRaceId, out var mapping)
            && database.Find(mapping.SwapTargetId) is { Type: FcsRecordType.Race })
        {
            playableRaceId = mapping.SwapTargetId;
            return true;
        }

        playableRaceId = null;
        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="raceId"/> is a competing or NPC source race that should be hidden
    /// from character creation because its Playable Hivers equivalent is loaded in <paramref name="database"/>.
    /// </summary>
    public static bool IsSuppressedInCreation(GameDatabase database, string? raceId)
    {
        if (!TryGetMapping(raceId, out var mapping) || !mapping.SuppressInCreation)
            return false;

        return database.Find(mapping.SwapTargetId) is { Type: FcsRecordType.Race };
    }

    /// <summary>Returns whether <paramref name="raceId"/> is one of Playable Hivers' cloned Hives Expanded Praetorians.</summary>
    public static bool IsPlayablePraetorian(string? raceId) =>
        !string.IsNullOrEmpty(raceId) && s_playablePraetorianIds.Contains(raceId);

    /// <summary>
    /// Returns active <c>SourceRaceId -> DerivedPlayableIds</c> pairs where both source and at least one
    /// derived target exist in <paramref name="session"/>.
    /// </summary>
    internal static Dictionary<string, IReadOnlyList<string>> BuildActiveDerivedMap(CompatEditSession session)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var mapping in s_mappings)
        {
            if (session.Data.Find(mapping.SourceRaceId) is not { Type: FcsRecordType.Race })
                continue;

            List<string> activeTargets = [];
            foreach (string targetId in mapping.DerivedPlayableIds)
            {
                if (session.HasRace(targetId))
                    activeTargets.Add(targetId);
            }

            if (activeTargets.Count > 0)
                map[mapping.SourceRaceId] = activeTargets;
        }

        return map;
    }
}
