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
/// <param name="Hive">Canonical <see cref="HiveId"/> for this mapping.</param>
public sealed record HiverRaceMapping(
    string SourceRaceId,
    string SwapTargetId,
    IReadOnlyList<string> DerivedPlayableIds,
    HiveFamily Family,
    HiveCaste Caste,
    bool SuppressInCreation = true,
    HiveId Hive = HiveId.Western);

/// <summary>
/// Central registry of explicit source-to-playable Hiver race mappings shared by character-creation
/// visibility filtering, player-only race conversion, dialogue reconciliation, equipment propagation,
/// and new-game scenario reconciliation. Combines immutable built-in mappings with per-database
/// dynamic external Hive mappings from <see cref="HiveLineageRegistry"/>.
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
            HiveCaste.Queen,
            SuppressInCreation: true,
            Hive: HiveId.Western),
        new(
            VanillaSouthernWorkerId,
            SouthernWorkerId,
            [SouthernWorkerId],
            HiveFamily.Southern,
            HiveCaste.Worker,
            SuppressInCreation: true,
            Hive: HiveId.Southern),
        new(
            VanillaSouthernSoldierId,
            SouthernSoldierId,
            [SouthernSoldierId],
            HiveFamily.Southern,
            HiveCaste.Soldier,
            SuppressInCreation: true,
            Hive: HiveId.Southern),
        new(
            VanillaSouthernPrinceId,
            SouthernPrinceId,
            [SouthernPrinceId],
            HiveFamily.Southern,
            HiveCaste.Prince,
            SuppressInCreation: true,
            Hive: HiveId.Southern),
        new(
            VanillaDeadhiveWorkerId,
            DeadhiveWorkerId,
            [DeadhiveWorkerId],
            HiveFamily.Deadhive,
            HiveCaste.Worker,
            SuppressInCreation: true,
            Hive: HiveId.Deadhive),
        new(
            VanillaDeadhiveSoldierId,
            DeadhiveSoldierId,
            [DeadhiveSoldierId],
            HiveFamily.Deadhive,
            HiveCaste.Soldier,
            SuppressInCreation: true,
            Hive: HiveId.Deadhive),
        new(
            VanillaDeadhivePrinceId,
            DeadhivePrinceId,
            [DeadhivePrinceId],
            HiveFamily.Deadhive,
            HiveCaste.Prince,
            SuppressInCreation: true,
            Hive: HiveId.Deadhive),

        // Unlocked Subraces competing playable Queen.
        new(
            UnlockedSubracesQueenId,
            WesternQueenId,
            [WesternQueenId],
            HiveFamily.Western,
            HiveCaste.Queen,
            SuppressInCreation: true,
            Hive: HiveId.Western),

        // Queen Retexture competing playable Queens.
        new(
            QueenRetextureSouthernQueenId,
            SouthernQueenId,
            [SouthernQueenId],
            HiveFamily.Southern,
            HiveCaste.Queen,
            SuppressInCreation: true,
            Hive: HiveId.Southern),
        new(
            QueenRetextureDeadhiveQueenId,
            DeadhiveQueenId,
            [DeadhiveQueenId],
            HiveFamily.Deadhive,
            HiveCaste.Queen,
            SuppressInCreation: true,
            Hive: HiveId.Deadhive),

        // Hives Expanded distinct giant Praetorian castes.
        new(
            HivesExpandedWesternPraetorianId,
            WesternPraetorianId,
            [WesternPraetorianId],
            HiveFamily.Western,
            HiveCaste.Praetorian,
            SuppressInCreation: true,
            Hive: HiveId.Western),
        new(
            HivesExpandedSouthernPraetorianId,
            SouthernPraetorianId,
            [SouthernPraetorianId],
            HiveFamily.Southern,
            HiveCaste.Praetorian,
            SuppressInCreation: true,
            Hive: HiveId.Southern),
        new(
            HivesExpandedDeadhivePraetorianId,
            DeadhivePraetorianId,
            [DeadhivePraetorianId],
            HiveFamily.Deadhive,
            HiveCaste.Praetorian,
            SuppressInCreation: true,
            Hive: HiveId.Deadhive),
    ];

    static readonly Dictionary<string, HiverRaceMapping> s_bySource =
        s_mappings.ToDictionary(mapping => mapping.SourceRaceId, StringComparer.Ordinal);

    static readonly HashSet<string> s_builtInPlayablePraetorianIds = new(StringComparer.Ordinal)
    {
        WesternPraetorianId,
        SouthernPraetorianId,
        DeadhivePraetorianId,
    };

    /// <summary>All static built-in source-to-playable Hiver race mappings.</summary>
    public static IReadOnlyList<HiverRaceMapping> All => s_mappings;

    /// <summary>Looks up a built-in or active runtime mapping by <paramref name="sourceRaceId"/>.</summary>
    public static bool TryGetMapping(string? sourceRaceId, [NotNullWhen(true)] out HiverRaceMapping? mapping) =>
        TryGetMapping(database: null, sourceRaceId, out mapping);

    /// <summary>Looks up a built-in or per-database dynamic mapping by <paramref name="sourceRaceId"/>.</summary>
    public static bool TryGetMapping(
        GameDatabase? database,
        string? sourceRaceId,
        [NotNullWhen(true)] out HiverRaceMapping? mapping)
    {
        if (string.IsNullOrEmpty(sourceRaceId))
        {
            mapping = null;
            return false;
        }

        if (database is not null && HiveLineageRegistry.ForDatabase(database).TryGetDynamicMapping(sourceRaceId, out mapping))
            return true;

        if (s_bySource.TryGetValue(sourceRaceId, out mapping))
            return true;

        if (database is null && HiveLineageRegistry.Active.TryGetDynamicMapping(sourceRaceId, out mapping))
            return true;

        mapping = null;
        return false;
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
            && TryGetMapping(database, sourceRaceId, out var mapping)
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
    /// from character creation because its Playable Hivers equivalent is loaded in <paramref name="database"/>
    /// or because it was explicitly suppressed (e.g. duplicate Executor/UHM race).
    /// </summary>
    public static bool IsSuppressedInCreation(GameDatabase database, string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;

        var lineages = HiveLineageRegistry.ForDatabase(database);
        if (lineages.IsSuppressedRace(raceId))
            return true;

        if (!TryGetMapping(database, raceId, out var mapping) || !mapping.SuppressInCreation)
            return false;

        return database.Find(mapping.SwapTargetId) is { Type: FcsRecordType.Race };
    }

    /// <summary>Returns whether <paramref name="groupId"/> is a duplicate Hive race group hidden from character creation.</summary>
    public static bool IsSuppressedRaceGroup(GameDatabase database, string? groupId) =>
        !string.IsNullOrEmpty(groupId) && HiveLineageRegistry.ForDatabase(database).IsSuppressedRaceGroup(groupId);

    /// <summary>Returns whether <paramref name="raceId"/> is any Playable Hivers cloned Praetorian (Hives Expanded or external patch).</summary>
    public static bool IsPlayablePraetorian(string? raceId, GameDatabase? database = null)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;

        if (s_builtInPlayablePraetorianIds.Contains(raceId))
            return true;

        if (database is not null && HiveLineageRegistry.ForDatabase(database).IsPlayablePraetorian(raceId))
            return true;

        return HiveLineageRegistry.Active.IsPlayablePraetorian(raceId);
    }

    /// <summary>
    /// Returns active exact <c>SourceRaceId -&gt; DerivedPlayableIds</c> pairs (built-in + dynamic external Hives)
    /// where both source and at least one derived target exist in <paramref name="session"/>.
    /// </summary>
    internal static Dictionary<string, IReadOnlyList<string>> BuildActiveDerivedMap(CompatEditSession session)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        void AddMapping(HiverRaceMapping mapping)
        {
            if (session.Data.Find(mapping.SourceRaceId) is not { Type: FcsRecordType.Race })
                return;

            List<string> activeTargets = map.TryGetValue(mapping.SourceRaceId, out var existing)
                ? [.. existing]
                : [];
            foreach (string targetId in mapping.DerivedPlayableIds)
            {
                if (session.HasRace(targetId) && !activeTargets.Contains(targetId, StringComparer.Ordinal))
                    activeTargets.Add(targetId);
            }

            if (activeTargets.Count > 0)
            {
                activeTargets.Sort(StringComparer.Ordinal);
                map[mapping.SourceRaceId] = activeTargets;
            }
        }

        foreach (var mapping in s_mappings)
            AddMapping(mapping);

        foreach (var dynamicMapping in session.Lineages.GetAllDynamicMappings())
            AddMapping(dynamicMapping);

        return map;
    }

    /// <summary>
    /// Builds the scoped caste-template propagation map (vanilla Western caste templates + Hives Expanded
    /// Western Praetorian → all active external cloned Hiver races of the same caste), used exclusively on
    /// vanilla base files, <c>Hiver_Expansion.mod</c>, and <c>Just a Hiver Mod.mod</c> equipment records.
    /// </summary>
    internal static Dictionary<string, IReadOnlyList<string>> BuildCasteTemplateDerivedMap(CompatEditSession session)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        void BindTemplate(string templateRaceId, HiveCaste caste)
        {
            var targets = session.Lineages.GetClonedPlayableIdsByCaste(caste)
                .Where(session.HasRace)
                .ToList();
            if (targets.Count > 0)
                map[templateRaceId] = targets;
        }

        BindTemplate(HiveLineageRegistry.VanillaHiveWorkerId, HiveCaste.Worker);
        BindTemplate(HiveLineageRegistry.VanillaHiveSoldierId, HiveCaste.Soldier);
        BindTemplate(HiveLineageRegistry.VanillaHivePrinceId, HiveCaste.Prince);
        BindTemplate(VanillaHiveQueenId, HiveCaste.Queen);
        BindTemplate(HivesExpandedWesternPraetorianId, HiveCaste.Praetorian);

        return map;
    }
}
