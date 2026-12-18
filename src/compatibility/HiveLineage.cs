using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Meitou.Data;
using Meitou.Data.Gameplay;

namespace PlayableHivers.Compatibility;

/// <summary>Canonical Hive lineage identifiers (bit positions 0..15 in <c>uint</c> census masks).</summary>
public enum HiveId
{
    Western = 0,
    Southern = 1,
    Deadhive = 2,
    Pearl = 3,
    Primordial = 4,
    Northern = 5,
    Dark = 6,
    Veil = 7,
    Eastern = 8,
    Ashland = 9,
    Feral = 10,
    Sandstorm = 11,
    Swampland = 12,
    Ashen = 13,
    Visceral = 14,
    Midland = 15,
}

/// <summary>Static specification for an external Workshop Hive lineage cloned into Playable Hivers' <c>100</c>–<c>229</c> block.</summary>
public sealed record ExternalHiveSpec(
    HiveId Hive,
    string DisplayName,
    string EnableSettingProperty,
    string PrimaryModFile,
    string PrimaryRaceGroupId,
    string[] AlternateRaceGroupIds,
    string? SourceWorkerId,
    string? SourceSoldierId,
    string? SourcePrinceId,
    string? SourceQueenId,
    string? SourcePraetorianId,
    string[] AlternateWorkerIds,
    string[] AlternateSoldierIds,
    string[] AlternatePrinceIds,
    string[] AlternateQueenIds,
    string[] AlternatePraetorianIds,
    string CloneWorkerId,
    string CloneSoldierId,
    string ClonePrinceId,
    string CloneQueenId,
    string ClonePraetorianId,
    string SpawnWorkerCharId,
    string SpawnSoldierCharId,
    string SpawnPrinceCharId,
    string SpawnQueenCharId,
    string SpawnPraetorianCharId,
    string[] NpcFactionIds,
    string[] ModStartIds,
    string? QueenPatchModFile = null,
    string? PraetorianPatchModFile = null);

/// <summary>Per-database lineage state tracking dynamic external clones, UHM aliases, active Queens/Praetorians, and detected mods.</summary>
public sealed class HiveLineageData
{
    readonly Lock _sync = new();
    readonly Dictionary<string, HiverRaceMapping> _dynamicMappings = new(StringComparer.Ordinal);
    readonly Dictionary<string, HiveId> _playableRaceToHive = new(StringComparer.Ordinal);
    readonly Dictionary<string, HiveCaste> _playableRaceToCaste = new(StringComparer.Ordinal);
    readonly Dictionary<string, HiveId> _npcRaceToHive = new(StringComparer.Ordinal);
    readonly Dictionary<string, HiveId> _factionIdToHive = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _cloneToSourceMod = new(StringComparer.Ordinal);
    readonly Dictionary<string, string> _cloneToSourceRace = new(StringComparer.Ordinal);
    readonly Dictionary<HiveId, QueenProfile> _queenProfiles = [];
    readonly HashSet<string> _playablePraetorianIds = new(StringComparer.Ordinal);
    readonly HashSet<string> _unclonedThirdPartyRaceIds = new(StringComparer.Ordinal);
    readonly HashSet<string> _suppressedRaceGroupIds = new(StringComparer.Ordinal);
    readonly HashSet<string> _suppressedRaceIds = new(StringComparer.Ordinal);
    readonly HashSet<HiveId> _loadedHives = [];
    readonly HashSet<HiveId> _enabledHives = [];
    readonly HashSet<HiveId> _hivesWithFactions = [];
    readonly HashSet<HiveId> _hivesWithQueen = [];
    readonly HashSet<HiveId> _hivesWithPraetorian = [];
    readonly HashSet<string> _hiveStartIds = new(StringComparer.Ordinal);
    readonly HashSet<string> _queenLedStartIds = new(StringComparer.Ordinal);
    readonly List<string> _incompatibleWarnings = [];

    public HiveLineageData()
    {
        // Seed immutable built-in Western, Southern, and Deadhive lineages.
        _loadedHives.Add(HiveId.Western);
        _loadedHives.Add(HiveId.Southern);
        _loadedHives.Add(HiveId.Deadhive);
        _enabledHives.Add(HiveId.Western);
        _enabledHives.Add(HiveId.Southern);
        _enabledHives.Add(HiveId.Deadhive);
        _hivesWithFactions.Add(HiveId.Western);
        _hivesWithFactions.Add(HiveId.Southern);
        _hivesWithFactions.Add(HiveId.Deadhive);
        _hivesWithQueen.Add(HiveId.Western);
        _hivesWithQueen.Add(HiveId.Southern);
        _hivesWithQueen.Add(HiveId.Deadhive);

        RegisterPlayableCore(HiveLineageRegistry.VanillaHiveWorkerId, HiveId.Western, HiveCaste.Worker);
        RegisterPlayableCore(HiveLineageRegistry.VanillaHiveSoldierId, HiveId.Western, HiveCaste.Soldier);
        RegisterPlayableCore(HiveLineageRegistry.VanillaHivePrinceId, HiveId.Western, HiveCaste.Prince);
        RegisterPlayableCore(HiverRaceRegistry.WesternQueenId, HiveId.Western, HiveCaste.Queen);

        RegisterPlayableCore(HiverRaceRegistry.SouthernWorkerId, HiveId.Southern, HiveCaste.Worker);
        RegisterPlayableCore(HiverRaceRegistry.SouthernSoldierId, HiveId.Southern, HiveCaste.Soldier);
        RegisterPlayableCore(HiverRaceRegistry.SouthernPrinceId, HiveId.Southern, HiveCaste.Prince);
        RegisterPlayableCore(HiverRaceRegistry.SouthernQueenId, HiveId.Southern, HiveCaste.Queen);

        RegisterPlayableCore(HiverRaceRegistry.DeadhiveWorkerId, HiveId.Deadhive, HiveCaste.Worker);
        RegisterPlayableCore(HiverRaceRegistry.DeadhiveSoldierId, HiveId.Deadhive, HiveCaste.Soldier);
        RegisterPlayableCore(HiverRaceRegistry.DeadhivePrinceId, HiveId.Deadhive, HiveCaste.Prince);
        RegisterPlayableCore(HiverRaceRegistry.DeadhiveQueenId, HiveId.Deadhive, HiveCaste.Queen);

        _npcRaceToHive[HiverRaceRegistry.VanillaHiveQueenId] = HiveId.Western;
        _npcRaceToHive[HiveLineageRegistry.VanillaHiveWorkerId] = HiveId.Western;
        _npcRaceToHive[HiveLineageRegistry.VanillaHiveSoldierId] = HiveId.Western;
        _npcRaceToHive[HiveLineageRegistry.VanillaHivePrinceId] = HiveId.Western;
        _npcRaceToHive[HiverRaceRegistry.VanillaSouthernWorkerId] = HiveId.Southern;
        _npcRaceToHive[HiverRaceRegistry.VanillaSouthernSoldierId] = HiveId.Southern;
        _npcRaceToHive[HiverRaceRegistry.VanillaSouthernPrinceId] = HiveId.Southern;
        _npcRaceToHive[HiverRaceRegistry.VanillaDeadhiveWorkerId] = HiveId.Deadhive;
        _npcRaceToHive[HiverRaceRegistry.VanillaDeadhiveSoldierId] = HiveId.Deadhive;
        _npcRaceToHive[HiverRaceRegistry.VanillaDeadhivePrinceId] = HiveId.Deadhive;

        _factionIdToHive[HiveLineageRegistry.WesternHiveFactionId] = HiveId.Western;
        _factionIdToHive[HiveLineageRegistry.SouthernHiveFactionId] = HiveId.Southern;
        _factionIdToHive[FogmenRaces.DeadhiveFactionId] = HiveId.Deadhive;

        _suppressedRaceGroupIds.Add(PlayableRacesUnlocked.DeadhiveGroupId);
        _suppressedRaceGroupIds.Add(UnlockedSubraces.DeadhiveGroupId);
        _suppressedRaceGroupIds.Add(QueenRetexture.DeadhiveGroupId);
        _suppressedRaceGroupIds.Add(HiveLineageRegistry.UhmDeadhiveGroupId);
        _suppressedRaceGroupIds.Add(HiveLineageRegistry.UweDeadhiveGroupId);
        _suppressedRaceGroupIds.Add(HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId);

        _hiveStartIds.Add(HiveCreationAndStartsRuntime.ExiledQueenStartId);
        _hiveStartIds.Add(HiveCreationAndStartsRuntime.ExiledTroupeStartId);
        _hiveStartIds.Add(HiveCreationAndStartsRuntime.DeadhiveQueenStartId);
        _hiveStartIds.Add(HiveCreationAndStartsRuntime.FogPrinceStartId);
        _hiveStartIds.Add(HiveLineageRegistry.VanillaHiveExileStartId);
        _hiveStartIds.Add(AllHiversTestStart.StartId);

        _queenLedStartIds.Add(HiveCreationAndStartsRuntime.ExiledQueenStartId);
        _queenLedStartIds.Add(HiveCreationAndStartsRuntime.DeadhiveQueenStartId);

        _queenProfiles[HiveId.Western] = QueenProfile.WesternDefault;
        _queenProfiles[HiveId.Southern] = QueenProfile.SouthernDefault;
        _queenProfiles[HiveId.Deadhive] = QueenProfile.DeadhiveDefault;
    }

    void RegisterPlayableCore(string raceId, HiveId hive, HiveCaste caste)
    {
        _playableRaceToHive[raceId] = hive;
        _playableRaceToCaste[raceId] = caste;
    }

    public bool HasAnimationCollectionPack { get; set; }
    public bool HasHiveBuildingsMod { get; set; }
    public bool HasHoserHiveBuildingsMod { get; set; }
    public bool HasJustAHiverMod { get; set; }
    public bool HasPraetorianFixMod { get; set; }
    public bool HasUltimateHiveMod { get; set; }
    public bool HasUniversalWastelandExpansion { get; set; }

    public void MarkHiveLoaded(HiveId hive, bool isEnabled)
    {
        lock (_sync)
        {
            _loadedHives.Add(hive);
            if (isEnabled)
                _enabledHives.Add(hive);
            else
                _enabledHives.Remove(hive);
        }
    }

    public bool IsHiveLoaded(HiveId hive)
    {
        lock (_sync)
            return _loadedHives.Contains(hive);
    }

    public bool IsHiveEnabled(HiveId hive)
    {
        lock (_sync)
            return _enabledHives.Contains(hive);
    }

    public bool HasQueen(HiveId hive)
    {
        lock (_sync)
            return _hivesWithQueen.Contains(hive);
    }

    public bool HasPraetorian(HiveId hive)
    {
        lock (_sync)
            return _hivesWithPraetorian.Contains(hive);
    }

    public bool HasAnyPraetorian()
    {
        lock (_sync)
            return _hivesWithPraetorian.Count > 0;
    }

    public bool HasAnyQueenWithPraetorian()
    {
        lock (_sync)
        {
            foreach (var hive in _hivesWithPraetorian)
            {
                if (_hivesWithQueen.Contains(hive))
                    return true;
            }

            return false;
        }
    }

    public void RegisterFaction(string factionId, HiveId hive)
    {
        if (string.IsNullOrEmpty(factionId))
            return;
        lock (_sync)
        {
            _factionIdToHive[factionId] = hive;
            _hivesWithFactions.Add(hive);
        }
    }

    public bool HasRegisteredFactions(HiveId hive)
    {
        lock (_sync)
            return _hivesWithFactions.Contains(hive);
    }

    public void RegisterHiveStart(string startId)
    {
        if (string.IsNullOrEmpty(startId))
            return;
        lock (_sync)
            _hiveStartIds.Add(startId);
    }

    public bool IsHiveStart(string? startId)
    {
        if (string.IsNullOrEmpty(startId))
            return false;
        lock (_sync)
            return _hiveStartIds.Contains(startId);
    }

    public void RegisterQueenLedStart(string startId)
    {
        if (string.IsNullOrEmpty(startId))
            return;
        lock (_sync)
            _queenLedStartIds.Add(startId);
    }

    public bool IsQueenLedStart(string? startId)
    {
        if (string.IsNullOrEmpty(startId))
            return false;
        lock (_sync)
            return _queenLedStartIds.Contains(startId);
    }

    public void SuppressRaceInCreation(string raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return;
        lock (_sync)
            _suppressedRaceIds.Add(raceId);
    }

    public void SuppressRaceGroupInCreation(string groupId)
    {
        if (string.IsNullOrEmpty(groupId))
            return;
        lock (_sync)
            _suppressedRaceGroupIds.Add(groupId);
    }

    public void AddIncompatibleWarning(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        lock (_sync)
        {
            if (!_incompatibleWarnings.Contains(message, StringComparer.Ordinal))
                _incompatibleWarnings.Add(message);
        }
    }

    public IReadOnlyList<string> GetIncompatibleWarnings()
    {
        lock (_sync)
            return [.. _incompatibleWarnings];
    }

    public void RegisterClonedRace(
        HiveId hive,
        HiveCaste caste,
        string sourceRaceId,
        string cloneRaceId,
        string sourceModFile,
        bool suppressSourceInCreation = true)
    {
        lock (_sync)
        {
            _playableRaceToHive[cloneRaceId] = hive;
            _playableRaceToCaste[cloneRaceId] = caste;
            _npcRaceToHive[sourceRaceId] = hive;
            _cloneToSourceMod[cloneRaceId] = sourceModFile;
            _cloneToSourceRace[cloneRaceId] = sourceRaceId;

            if (caste == HiveCaste.Queen)
                _hivesWithQueen.Add(hive);
            if (caste == HiveCaste.Praetorian)
            {
                _hivesWithPraetorian.Add(hive);
                _playablePraetorianIds.Add(cloneRaceId);
            }

            _dynamicMappings[sourceRaceId] = new HiverRaceMapping(
                sourceRaceId,
                cloneRaceId,
                [cloneRaceId],
                ToFamily(hive),
                caste,
                suppressSourceInCreation,
                hive);
        }
    }

    public void RegisterBuiltInPraetorian(HiveId hive, string sourceRaceId, string cloneRaceId)
    {
        lock (_sync)
        {
            _playableRaceToHive[cloneRaceId] = hive;
            _playableRaceToCaste[cloneRaceId] = HiveCaste.Praetorian;
            _npcRaceToHive[sourceRaceId] = hive;
            _hivesWithPraetorian.Add(hive);
            _playablePraetorianIds.Add(cloneRaceId);

            if (_queenProfiles.TryGetValue(hive, out var existing))
            {
                string? spawnChar = hive switch
                {
                    HiveId.Western => HivesExpanded.WesternPraetorianSpawnCharId,
                    HiveId.Southern => HivesExpanded.SouthernPraetorianSpawnCharId,
                    HiveId.Deadhive => HivesExpanded.DeadhivePraetorianSpawnCharId,
                    _ => existing.GiantPraetorian,
                };
                _queenProfiles[hive] = existing with { GiantPraetorian = spawnChar };
            }
        }
    }

    public void RegisterSourceAlias(
        HiveId hive,
        HiveCaste caste,
        string aliasSourceRaceId,
        string targetPlayableRaceId,
        bool suppressInCreation = true)
    {
        lock (_sync)
        {
            _npcRaceToHive[aliasSourceRaceId] = hive;
            _dynamicMappings[aliasSourceRaceId] = new HiverRaceMapping(
                aliasSourceRaceId,
                targetPlayableRaceId,
                [targetPlayableRaceId],
                ToFamily(hive),
                caste,
                suppressInCreation,
                hive);
        }
    }

    public void RegisterUnclonedHiveRace(HiveId hive, HiveCaste caste, string raceId, bool includeInPlayableLists = false)
    {
        lock (_sync)
        {
            _playableRaceToHive[raceId] = hive;
            _playableRaceToCaste[raceId] = caste;
            _npcRaceToHive[raceId] = hive;
            if (includeInPlayableLists)
                _unclonedThirdPartyRaceIds.Remove(raceId);
            else
                _unclonedThirdPartyRaceIds.Add(raceId);
        }
    }

    public void RegisterQueenProfile(HiveId hive, QueenProfile profile)
    {
        lock (_sync)
        {
            _queenProfiles[hive] = profile;
            _hivesWithQueen.Add(hive);
        }
    }

    public bool TryGetDynamicMapping(string? sourceRaceId, [NotNullWhen(true)] out HiverRaceMapping? mapping)
    {
        if (string.IsNullOrEmpty(sourceRaceId))
        {
            mapping = null;
            return false;
        }

        lock (_sync)
            return _dynamicMappings.TryGetValue(sourceRaceId, out mapping);
    }

    public IReadOnlyList<HiverRaceMapping> GetAllDynamicMappings()
    {
        lock (_sync)
            return [.. _dynamicMappings.Values];
    }

    public bool TryGetPlayableHive(string? raceId, out HiveId hive)
    {
        if (string.IsNullOrEmpty(raceId))
        {
            hive = default;
            return false;
        }

        lock (_sync)
            return _playableRaceToHive.TryGetValue(raceId, out hive);
    }

    public bool TryGetPlayableCaste(string? raceId, out HiveCaste caste)
    {
        if (string.IsNullOrEmpty(raceId))
        {
            caste = default;
            return false;
        }

        lock (_sync)
            return _playableRaceToCaste.TryGetValue(raceId, out caste);
    }

    public bool TryGetNpcHive(string? raceId, out HiveId hive)
    {
        if (string.IsNullOrEmpty(raceId))
        {
            hive = default;
            return false;
        }

        lock (_sync)
            return _npcRaceToHive.TryGetValue(raceId, out hive);
    }

    public bool TryGetFactionHive(string? factionId, out HiveId hive)
    {
        if (string.IsNullOrEmpty(factionId))
        {
            hive = default;
            return false;
        }

        lock (_sync)
            return _factionIdToHive.TryGetValue(factionId, out hive);
    }

    public bool TryGetSourceModForClone(string? cloneRaceId, [NotNullWhen(true)] out string? sourceModFile)
    {
        if (string.IsNullOrEmpty(cloneRaceId))
        {
            sourceModFile = null;
            return false;
        }

        lock (_sync)
            return _cloneToSourceMod.TryGetValue(cloneRaceId, out sourceModFile);
    }

    public bool TryGetSourceRaceForClone(string? cloneRaceId, [NotNullWhen(true)] out string? sourceRaceId)
    {
        if (string.IsNullOrEmpty(cloneRaceId))
        {
            sourceRaceId = null;
            return false;
        }

        lock (_sync)
            return _cloneToSourceRace.TryGetValue(cloneRaceId, out sourceRaceId);
    }

    public bool IsPlayablePraetorian(string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;
        lock (_sync)
            return _playablePraetorianIds.Contains(raceId);
    }

    public bool IsSuppressedRace(string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;
        lock (_sync)
            return _suppressedRaceIds.Contains(raceId);
    }

    public bool IsSuppressedRaceGroup(string? groupId)
    {
        if (string.IsNullOrEmpty(groupId))
            return false;
        lock (_sync)
            return _suppressedRaceGroupIds.Contains(groupId);
    }

    public IReadOnlyList<string> GetAllActivePlayableRaceIds()
    {
        lock (_sync)
        {
            return [.. _playableRaceToHive.Keys
                .Where(id => !_unclonedThirdPartyRaceIds.Contains(id))
                .OrderBy(static id => id, StringComparer.Ordinal)];
        }
    }

    public IReadOnlyList<string> GetAllPlayablePraetorianIds()
    {
        lock (_sync)
            return [.. _playablePraetorianIds.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    public IReadOnlyList<string> GetAllPlayableSoldierAndPraetorianIds()
    {
        lock (_sync)
        {
            var result = new HashSet<string>(StringComparer.Ordinal)
            {
                HiveLineageRegistry.VanillaHiveSoldierId,
            };

            foreach (var (raceId, caste) in _playableRaceToCaste)
            {
                if (caste is HiveCaste.Soldier or HiveCaste.Praetorian
                    && !_unclonedThirdPartyRaceIds.Contains(raceId))
                {
                    result.Add(raceId);
                }
            }

            foreach (string praeId in _playablePraetorianIds)
                result.Add(praeId);

            return [.. result.OrderBy(static id => id, StringComparer.Ordinal)];
        }
    }

    public IReadOnlyList<string> GetAllPlayableNonQueenIds()
    {
        lock (_sync)
        {
            var result = new HashSet<string>(StringComparer.Ordinal)
            {
                HiveLineageRegistry.VanillaHiveWorkerId,
                HiveLineageRegistry.VanillaHiveSoldierId,
                HiveLineageRegistry.VanillaHivePrinceId,
            };

            foreach (var (raceId, caste) in _playableRaceToCaste)
            {
                if (caste != HiveCaste.Queen && !_unclonedThirdPartyRaceIds.Contains(raceId))
                    result.Add(raceId);
            }

            foreach (string praeId in _playablePraetorianIds)
                result.Add(praeId);

            return [.. result.OrderBy(static id => id, StringComparer.Ordinal)];
        }
    }

    public IReadOnlyList<string> GetPlayableRaceIdsForHive(HiveId hive)
    {
        lock (_sync)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            if (hive == HiveId.Western)
            {
                result.Add(HiveLineageRegistry.VanillaHiveWorkerId);
                result.Add(HiveLineageRegistry.VanillaHiveSoldierId);
                result.Add(HiveLineageRegistry.VanillaHivePrinceId);
            }

            foreach (var (raceId, mappedHive) in _playableRaceToHive)
            {
                if (mappedHive == hive && !_unclonedThirdPartyRaceIds.Contains(raceId))
                    result.Add(raceId);
            }

            return [.. result.OrderBy(static id => id, StringComparer.Ordinal)];
        }
    }

    public IReadOnlyList<string> GetClonedPlayableIdsByCaste(HiveCaste caste)
    {
        lock (_sync)
        {
            var result = new List<string>();
            foreach (var (raceId, mappedCaste) in _playableRaceToCaste)
            {
                if (mappedCaste == caste && _cloneToSourceRace.ContainsKey(raceId))
                    result.Add(raceId);
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }
    }

    public IReadOnlyList<string> GetPlayableIdsByCaste(HiveCaste caste)
    {
        lock (_sync)
        {
            var result = new List<string>();
            foreach (var (raceId, mappedCaste) in _playableRaceToCaste)
            {
                if (mappedCaste == caste && !_unclonedThirdPartyRaceIds.Contains(raceId))
                    result.Add(raceId);
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }
    }

    public QueenProfile? TryGetQueenProfile(string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return null;

        lock (_sync)
        {
            foreach (var profile in _queenProfiles.Values)
            {
                if (string.Equals(profile.RaceId, raceId, StringComparison.Ordinal))
                    return profile;
            }

            return null;
        }
    }

    public IReadOnlyCollection<string> GetSourceRacesForMod(string modFile, HiveCaste? casteFilter = null)
    {
        lock (_sync)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (cloneId, cloneMod) in _cloneToSourceMod)
            {
                if (string.Equals(cloneMod, modFile, StringComparison.Ordinal)
                    && _cloneToSourceRace.TryGetValue(cloneId, out string? sourceId)
                    && (casteFilter is null
                        || (_playableRaceToCaste.TryGetValue(cloneId, out var caste) && caste == casteFilter.Value)))
                {
                    result.Add(sourceId);
                }
            }

            return result;
        }
    }

    static HiveFamily ToFamily(HiveId hive) => hive switch
    {
        HiveId.Southern => HiveFamily.Southern,
        HiveId.Deadhive => HiveFamily.Deadhive,
        _ => HiveFamily.Western,
    };
}

/// <summary>
/// Central parallel-test-safe registry of all 16 Hive lineages, per-database <see cref="HiveLineageData"/>
/// (via <see cref="ConditionalWeakTable{TKey, TValue}"/>), and the atomic active runtime snapshot.
/// </summary>
public static class HiveLineageRegistry
{
    public const string VanillaHiveWorkerId = "18960-gamedata.base";
    public const string VanillaHiveSoldierId = "18961-gamedata.base";
    public const string VanillaHivePrinceId = "5346-stick_people.mod";
    public const string VanillaHiveExileStartId = "1533657-rebirth.mod";

    public const string WesternHiveGroupId = "42901-rebirth.mod";
    public const string SouthernHiveGroupId = "1533856-rebirth.mod";
    public const string DeadhiveGroupId = "44-PlayableHivers.mod";

    public const string WesternHiveFactionId = "18000-gamedata.base";
    public const string SouthernHiveFactionId = "56777-Dialogue.mod";

    public const string UhmDeadhiveGroupId = "333-Ultimate Hive Mod.mod";
    public const string UweDeadhiveGroupId = "5022194-Universal Wasteland Expansion.mod";
    public const string UweWrathOfTheFogStartId = "5030384-Universal Wasteland Expansion.mod";
    public const string PlayablePraetorianModDeadhiveGroupId = "1535100-Playable Hive Praetorian Race for Hives Expanded.mod";
    public const string PearlExecutorRaceId = "5007342-Pearl Hive.mod";
    public const string DarkHiveQueensPuppyId = "5131069-Dark Hive.mod";

    public static readonly HiveId[] AllHives = Enum.GetValues<HiveId>();

    public static readonly HiveId[] ExternalHives =
    [
        HiveId.Pearl,
        HiveId.Primordial,
        HiveId.Northern,
        HiveId.Dark,
        HiveId.Veil,
        HiveId.Eastern,
        HiveId.Ashland,
        HiveId.Feral,
        HiveId.Sandstorm,
        HiveId.Swampland,
        HiveId.Ashen,
        HiveId.Visceral,
        HiveId.Midland,
    ];

    public static readonly ExternalHiveSpec[] ExternalSpecs =
    [
        // Pearl Hive (100-109)
        new(
            Hive: HiveId.Pearl,
            DisplayName: "Pearl Hive",
            EnableSettingProperty: nameof(HiveSettings.EnablePearlCompat),
            PrimaryModFile: "Pearl Hive.mod",
            PrimaryRaceGroupId: "5007288-Pearl Hive.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007282-Pearl Hive.mod",
            SourceSoldierId: "5007286-Pearl Hive.mod",
            SourcePrinceId: "5007287-Pearl Hive.mod",
            SourceQueenId: "10-Pearl queen patch.mod",
            SourcePraetorianId: "10-Pearl Hive Praetorian.mod",
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "100-PlayableHivers.mod",
            CloneSoldierId: "101-PlayableHivers.mod",
            ClonePrinceId: "102-PlayableHivers.mod",
            CloneQueenId: "103-PlayableHivers.mod",
            ClonePraetorianId: "104-PlayableHivers.mod",
            SpawnWorkerCharId: "105-PlayableHivers.mod",
            SpawnSoldierCharId: "106-PlayableHivers.mod",
            SpawnPrinceCharId: "107-PlayableHivers.mod",
            SpawnQueenCharId: "108-PlayableHivers.mod",
            SpawnPraetorianCharId: "109-PlayableHivers.mod",
            NpcFactionIds: ["5007293-Pearl Hive.mod"],
            ModStartIds: ["5007294-Pearl Hive.mod", "782-Ultimate Hive Mod.mod"],
            QueenPatchModFile: "Pearl queen patch.mod",
            PraetorianPatchModFile: "Pearl Hive Praetorian.mod"),

        // Primordial Hive (110-119)
        new(
            Hive: HiveId.Primordial,
            DisplayName: "Primordial Hive",
            EnableSettingProperty: nameof(HiveSettings.EnablePrimordialCompat),
            PrimaryModFile: "Radiant Ancient Hive.mod",
            PrimaryRaceGroupId: "5007296-Radiant Ancient Hive.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007304-Radiant Ancient Hive.mod",
            SourceSoldierId: "5007301-Radiant Ancient Hive.mod",
            SourcePrinceId: "5007305-Radiant Ancient Hive.mod",
            SourceQueenId: "5011714-Radiant Ancient Hive.mod",
            SourcePraetorianId: "10-Radiant Primordial Hive - Praetorian Patch.mod",
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "110-PlayableHivers.mod",
            CloneSoldierId: "111-PlayableHivers.mod",
            ClonePrinceId: "112-PlayableHivers.mod",
            CloneQueenId: "113-PlayableHivers.mod",
            ClonePraetorianId: "114-PlayableHivers.mod",
            SpawnWorkerCharId: "115-PlayableHivers.mod",
            SpawnSoldierCharId: "116-PlayableHivers.mod",
            SpawnPrinceCharId: "117-PlayableHivers.mod",
            SpawnQueenCharId: "118-PlayableHivers.mod",
            SpawnPraetorianCharId: "119-PlayableHivers.mod",
            NpcFactionIds: ["54-Ultimate Hive Mod.mod"],
            ModStartIds: ["5011720-Radiant Ancient Hive.mod", "783-Ultimate Hive Mod.mod"],
            PraetorianPatchModFile: "Radiant Primordial Hive - Praetorian Patch.mod"),

        // Northern Hive (120-129) — standalone Northern Hive Race.mod > UWE Northern > UHM Northern (correlated!)
        new(
            Hive: HiveId.Northern,
            DisplayName: "Northern Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableNorthernCompat),
            PrimaryModFile: "Northern Hive Race.mod",
            PrimaryRaceGroupId: "10-Northern Hive Race.mod",
            AlternateRaceGroupIds: ["5007825-Universal Wasteland Expansion.mod", "23-Ultimate Hive Mod.mod"],
            SourceWorkerId: "11-Northern Hive Race.mod",
            SourceSoldierId: "12-Northern Hive Race.mod",
            SourcePrinceId: "14-Northern Hive Race.mod",
            SourceQueenId: "13-Northern Hive Race.mod",
            SourcePraetorianId: "10-Northern Hive Race Praetorian.mod",
            AlternateWorkerIds: ["1531909-Northern Hivers.mod", "13-Ultimate Hive Mod.mod"],
            AlternateSoldierIds: ["1531906-Northern Hivers.mod", "20-Ultimate Hive Mod.mod"],
            AlternatePrinceIds: ["1531900-Northern Hivers.mod", "21-Ultimate Hive Mod.mod"],
            AlternateQueenIds: ["2759081-Hiver Expansion.mod"],
            AlternatePraetorianIds: ["5032401-Universal Wasteland Expansion.mod", "22-Ultimate Hive Mod.mod"],
            CloneWorkerId: "120-PlayableHivers.mod",
            CloneSoldierId: "121-PlayableHivers.mod",
            ClonePrinceId: "122-PlayableHivers.mod",
            CloneQueenId: "123-PlayableHivers.mod",
            ClonePraetorianId: "124-PlayableHivers.mod",
            SpawnWorkerCharId: "125-PlayableHivers.mod",
            SpawnSoldierCharId: "126-PlayableHivers.mod",
            SpawnPrinceCharId: "127-PlayableHivers.mod",
            SpawnQueenCharId: "128-PlayableHivers.mod",
            SpawnPraetorianCharId: "129-PlayableHivers.mod",
            NpcFactionIds: ["24-Northern Hive Race.mod", "1531903-Northern Hivers.mod", "29-Ultimate Hive Mod.mod"],
            ModStartIds: ["449-Northern Hive Race.mod", "2758497-Hiver Expansion.mod", "779-Ultimate Hive Mod.mod"],
            PraetorianPatchModFile: "Northern Hive Race Praetorian.mod"),

        // Dark Hive (130-139)
        new(
            Hive: HiveId.Dark,
            DisplayName: "Dark Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableDarkCompat),
            PrimaryModFile: "Dark Hive.mod",
            PrimaryRaceGroupId: "5007277-Dark Hive.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007275-Dark Hive.mod",
            SourceSoldierId: "5007284-Dark Hive.mod",
            SourcePrinceId: "5007271-Dark Hive.mod",
            SourceQueenId: "5007287-Dark Hive.mod",
            SourcePraetorianId: "5007285-Dark Hive.mod",
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "130-PlayableHivers.mod",
            CloneSoldierId: "131-PlayableHivers.mod",
            ClonePrinceId: "132-PlayableHivers.mod",
            CloneQueenId: "133-PlayableHivers.mod",
            ClonePraetorianId: "134-PlayableHivers.mod",
            SpawnWorkerCharId: "135-PlayableHivers.mod",
            SpawnSoldierCharId: "136-PlayableHivers.mod",
            SpawnPrinceCharId: "137-PlayableHivers.mod",
            SpawnQueenCharId: "138-PlayableHivers.mod",
            SpawnPraetorianCharId: "139-PlayableHivers.mod",
            NpcFactionIds: ["5007286-Dark Hive.mod"],
            ModStartIds: ["5132376-Dark Hive.mod", "781-Ultimate Hive Mod.mod"]),

        // Veil Hive (140-149)
        new(
            Hive: HiveId.Veil,
            DisplayName: "Veil Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableVeilCompat),
            PrimaryModFile: "Veil_Hive.mod",
            PrimaryRaceGroupId: "10-Veil_Hive.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "14-Veil_Hive.mod",
            SourceSoldierId: "13-Veil_Hive.mod",
            SourcePrinceId: "11-Veil_Hive.mod",
            SourceQueenId: "12-Veil_Hive.mod",
            SourcePraetorianId: "10-Veil_Hive_Praetorian.mod",
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "140-PlayableHivers.mod",
            CloneSoldierId: "141-PlayableHivers.mod",
            ClonePrinceId: "142-PlayableHivers.mod",
            CloneQueenId: "143-PlayableHivers.mod",
            ClonePraetorianId: "144-PlayableHivers.mod",
            SpawnWorkerCharId: "145-PlayableHivers.mod",
            SpawnSoldierCharId: "146-PlayableHivers.mod",
            SpawnPrinceCharId: "147-PlayableHivers.mod",
            SpawnQueenCharId: "148-PlayableHivers.mod",
            SpawnPraetorianCharId: "149-PlayableHivers.mod",
            NpcFactionIds: [],
            ModStartIds: ["16-Veil_Hive.mod"],
            PraetorianPatchModFile: "Veil_Hive_Praetorian.mod"),

        // Eastern Hive — UHM (150-159; no Queen or Praetorian in UHM)
        new(
            Hive: HiveId.Eastern,
            DisplayName: "Eastern Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableEasternCompat),
            PrimaryModFile: "Ultimate Hive Mod.mod",
            PrimaryRaceGroupId: "27-Ultimate Hive Mod.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "26-Ultimate Hive Mod.mod",
            SourceSoldierId: "25-Ultimate Hive Mod.mod",
            SourcePrinceId: "24-Ultimate Hive Mod.mod",
            SourceQueenId: null,
            SourcePraetorianId: null,
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "150-PlayableHivers.mod",
            CloneSoldierId: "151-PlayableHivers.mod",
            ClonePrinceId: "152-PlayableHivers.mod",
            CloneQueenId: "153-PlayableHivers.mod",
            ClonePraetorianId: "154-PlayableHivers.mod",
            SpawnWorkerCharId: "155-PlayableHivers.mod",
            SpawnSoldierCharId: "156-PlayableHivers.mod",
            SpawnPrinceCharId: "157-PlayableHivers.mod",
            SpawnQueenCharId: "158-PlayableHivers.mod",
            SpawnPraetorianCharId: "159-PlayableHivers.mod",
            NpcFactionIds: ["44-Ultimate Hive Mod.mod"],
            ModStartIds: ["780-Ultimate Hive Mod.mod"]),

        // Hive Life — Ashland Hive (160-169)
        new(
            Hive: HiveId.Ashland,
            DisplayName: "Ashland Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableAshlandCompat),
            PrimaryModFile: "hivelife.mod",
            PrimaryRaceGroupId: "5007309-only races.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007312-only races.mod",
            SourceSoldierId: "5007311-only races.mod",
            SourcePrinceId: "5007310-only races.mod",
            SourceQueenId: "5007315-only races.mod",
            SourcePraetorianId: null,
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "160-PlayableHivers.mod",
            CloneSoldierId: "161-PlayableHivers.mod",
            ClonePrinceId: "162-PlayableHivers.mod",
            CloneQueenId: "163-PlayableHivers.mod",
            ClonePraetorianId: "164-PlayableHivers.mod",
            SpawnWorkerCharId: "165-PlayableHivers.mod",
            SpawnSoldierCharId: "166-PlayableHivers.mod",
            SpawnPrinceCharId: "167-PlayableHivers.mod",
            SpawnQueenCharId: "168-PlayableHivers.mod",
            SpawnPraetorianCharId: "169-PlayableHivers.mod",
            NpcFactionIds: ["5007388-ashketchumfrompallettown.mod"],
            ModStartIds: ["5007369-this sucks.mod"]),

        // Hive Life — Feral Hive (170-179)
        new(
            Hive: HiveId.Feral,
            DisplayName: "Feral Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableFeralCompat),
            PrimaryModFile: "hivelife.mod",
            PrimaryRaceGroupId: "5007291-only races.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007293-only races.mod",
            SourceSoldierId: "5007294-only races.mod",
            SourcePrinceId: "5007292-only races.mod",
            SourceQueenId: "5007298-only races.mod",
            SourcePraetorianId: null,
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "170-PlayableHivers.mod",
            CloneSoldierId: "171-PlayableHivers.mod",
            ClonePrinceId: "172-PlayableHivers.mod",
            CloneQueenId: "173-PlayableHivers.mod",
            ClonePraetorianId: "174-PlayableHivers.mod",
            SpawnWorkerCharId: "175-PlayableHivers.mod",
            SpawnSoldierCharId: "176-PlayableHivers.mod",
            SpawnPrinceCharId: "177-PlayableHivers.mod",
            SpawnQueenCharId: "178-PlayableHivers.mod",
            SpawnPraetorianCharId: "179-PlayableHivers.mod",
            NpcFactionIds: ["5007379-feral.mod"],
            ModStartIds: ["5007369-this sucks.mod"]),

        // Hive Life — Sandstorm Hive (180-189)
        new(
            Hive: HiveId.Sandstorm,
            DisplayName: "Sandstorm Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableSandstormCompat),
            PrimaryModFile: "hivelife.mod",
            PrimaryRaceGroupId: "5007282-only races.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007284-only races.mod",
            SourceSoldierId: "5007285-only races.mod",
            SourcePrinceId: "5007283-only races.mod",
            SourceQueenId: "5007289-only races.mod",
            SourcePraetorianId: null,
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "180-PlayableHivers.mod",
            CloneSoldierId: "181-PlayableHivers.mod",
            ClonePrinceId: "182-PlayableHivers.mod",
            CloneQueenId: "183-PlayableHivers.mod",
            ClonePraetorianId: "184-PlayableHivers.mod",
            SpawnWorkerCharId: "185-PlayableHivers.mod",
            SpawnSoldierCharId: "186-PlayableHivers.mod",
            SpawnPrinceCharId: "187-PlayableHivers.mod",
            SpawnQueenCharId: "188-PlayableHivers.mod",
            SpawnPraetorianCharId: "189-PlayableHivers.mod",
            NpcFactionIds: ["5007319-this sucks.mod"],
            ModStartIds: ["5007369-this sucks.mod"]),

        // Hive Life — Swampland Hive (190-199)
        new(
            Hive: HiveId.Swampland,
            DisplayName: "Swampland Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableSwamplandCompat),
            PrimaryModFile: "hivelife.mod",
            PrimaryRaceGroupId: "5007300-only races.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "5007303-only races.mod",
            SourceSoldierId: "5007302-only races.mod",
            SourcePrinceId: "5007301-only races.mod",
            SourceQueenId: "5007307-only races.mod",
            SourcePraetorianId: null,
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "190-PlayableHivers.mod",
            CloneSoldierId: "191-PlayableHivers.mod",
            ClonePrinceId: "192-PlayableHivers.mod",
            CloneQueenId: "193-PlayableHivers.mod",
            ClonePraetorianId: "194-PlayableHivers.mod",
            SpawnWorkerCharId: "195-PlayableHivers.mod",
            SpawnSoldierCharId: "196-PlayableHivers.mod",
            SpawnPrinceCharId: "197-PlayableHivers.mod",
            SpawnQueenCharId: "198-PlayableHivers.mod",
            SpawnPraetorianCharId: "199-PlayableHivers.mod",
            NpcFactionIds: ["5007383-shrek.mod"],
            ModStartIds: ["5007369-this sucks.mod"]),

        // Ashen Hive (200-209; Workshop 3260477992, distinct from Hive Life's Ashland Hive)
        new(
            Hive: HiveId.Ashen,
            DisplayName: "Ashen Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableAshenCompat),
            PrimaryModFile: "Ashen_HIve.mod",
            PrimaryRaceGroupId: "13-Ashen_HIve.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "12-Ashen_HIve.mod",
            SourceSoldierId: "11-Ashen_HIve.mod",
            SourcePrinceId: "10-Ashen_HIve.mod",
            SourceQueenId: "32-Ashen_HIve.mod",
            SourcePraetorianId: null,
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "200-PlayableHivers.mod",
            CloneSoldierId: "201-PlayableHivers.mod",
            ClonePrinceId: "202-PlayableHivers.mod",
            CloneQueenId: "203-PlayableHivers.mod",
            ClonePraetorianId: "204-PlayableHivers.mod",
            SpawnWorkerCharId: "205-PlayableHivers.mod",
            SpawnSoldierCharId: "206-PlayableHivers.mod",
            SpawnPrinceCharId: "207-PlayableHivers.mod",
            SpawnQueenCharId: "208-PlayableHivers.mod",
            SpawnPraetorianCharId: "209-PlayableHivers.mod",
            NpcFactionIds: ["18-Ashen_HIve.mod"],
            ModStartIds: ["33-Ashen_HIve.mod"]),

        // Visceral Hive (210-219; Workshop 3338584075, 5 castes incl. giant Apex Soldier Drone as Praetorian tier)
        new(
            Hive: HiveId.Visceral,
            DisplayName: "Visceral Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableVisceralCompat),
            PrimaryModFile: "Ashen_Hive.mod",
            PrimaryRaceGroupId: "28-Ashen_Hive.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "12-Ashen_Hive.mod",
            SourceSoldierId: "11-Ashen_Hive.mod",
            SourcePrinceId: "10-Ashen_Hive.mod",
            SourceQueenId: "99-Ashen_Hive.mod",
            SourcePraetorianId: "13-Ashen_Hive.mod",
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "210-PlayableHivers.mod",
            CloneSoldierId: "211-PlayableHivers.mod",
            ClonePrinceId: "212-PlayableHivers.mod",
            CloneQueenId: "213-PlayableHivers.mod",
            ClonePraetorianId: "214-PlayableHivers.mod",
            SpawnWorkerCharId: "215-PlayableHivers.mod",
            SpawnSoldierCharId: "216-PlayableHivers.mod",
            SpawnPrinceCharId: "217-PlayableHivers.mod",
            SpawnQueenCharId: "218-PlayableHivers.mod",
            SpawnPraetorianCharId: "219-PlayableHivers.mod",
            NpcFactionIds: ["131-Visceral_hive.mod"],
            ModStartIds:
            [
                "29-Ashen_Hive.mod",
                "31-Ashen_Hive.mod",
                "102-Ashen_Hive.mod",
                "104-Ashen_Hive.mod",
                "123-Ashen_Hive.mod",
                "124-Visceral_hive.mod",
            ]),

        // Midland Hive — Universal Wasteland Expansion (220-229; Workshop 2142406806, 5 castes)
        new(
            Hive: HiveId.Midland,
            DisplayName: "Midland Hive",
            EnableSettingProperty: nameof(HiveSettings.EnableMidlandCompat),
            PrimaryModFile: "Universal Wasteland Expansion.mod",
            PrimaryRaceGroupId: "5007824-Universal Wasteland Expansion.mod",
            AlternateRaceGroupIds: [],
            SourceWorkerId: "1533845-Midland Hivers.mod",
            SourceSoldierId: "1533844-Midland Hivers.mod",
            SourcePrinceId: "1533843-Midland Hivers.mod",
            SourceQueenId: "1533847-Midland Hivers.mod",
            SourcePraetorianId: "5032400-Universal Wasteland Expansion.mod",
            AlternateWorkerIds: [],
            AlternateSoldierIds: [],
            AlternatePrinceIds: [],
            AlternateQueenIds: [],
            AlternatePraetorianIds: [],
            CloneWorkerId: "220-PlayableHivers.mod",
            CloneSoldierId: "221-PlayableHivers.mod",
            ClonePrinceId: "222-PlayableHivers.mod",
            CloneQueenId: "223-PlayableHivers.mod",
            ClonePraetorianId: "224-PlayableHivers.mod",
            SpawnWorkerCharId: "225-PlayableHivers.mod",
            SpawnSoldierCharId: "226-PlayableHivers.mod",
            SpawnPrinceCharId: "227-PlayableHivers.mod",
            SpawnQueenCharId: "228-PlayableHivers.mod",
            SpawnPraetorianCharId: "229-PlayableHivers.mod",
            NpcFactionIds: ["1533842-Midland Hivers.mod"],
            ModStartIds: ["2758498-Hiver Expansion.mod"]),
    ];

    static readonly Dictionary<HiveId, ExternalHiveSpec> s_specsByHive =
        ExternalSpecs.ToDictionary(spec => spec.Hive);

    static readonly ConditionalWeakTable<GameDatabase, HiveLineageData> s_byDatabase = new();
    static HiveLineageData s_activeRuntime = new();

    /// <summary>Gets or creates the isolated <see cref="HiveLineageData"/> attached to <paramref name="database"/>.</summary>
    public static HiveLineageData ForDatabase(GameDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        return s_byDatabase.GetOrCreateValue(database);
    }

    /// <summary>Active runtime snapshot bound during <see cref="PlayableHiversMod.Initialize"/>.</summary>
    public static HiveLineageData Active => Volatile.Read(ref s_activeRuntime);

    /// <summary>Atomically binds <paramref name="data"/> as the active runtime lineage snapshot.</summary>
    public static void BindRuntime(HiveLineageData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Volatile.Write(ref s_activeRuntime, data);
    }

    /// <summary>Resets the active runtime snapshot to built-in defaults (useful in test cleanup).</summary>
    public static void ResetRuntime() => Volatile.Write(ref s_activeRuntime, new HiveLineageData());

    /// <summary>Looks up the static external specification for <paramref name="hive"/>.</summary>
    public static bool TryGetExternalSpec(HiveId hive, [NotNullWhen(true)] out ExternalHiveSpec? spec) =>
        s_specsByHive.TryGetValue(hive, out spec);

    /// <summary>Returns the bitmask bit (<c>1u &lt;&lt; (int)hive</c>) for <paramref name="hive"/>.</summary>
    public static uint MaskBit(HiveId hive) => 1u << (int)hive;

    /// <summary>Returns the <see cref="HiveSettings"/> property name controlling per-Hive raw food consumption.</summary>
    public static string ConsumeRawFoodsSettingProperty(HiveId hive) => hive switch
    {
        HiveId.Western => nameof(HiveSettings.WesternConsumeRawFoods),
        HiveId.Southern => nameof(HiveSettings.SouthernConsumeRawFoods),
        HiveId.Deadhive => nameof(HiveSettings.DeadhiveConsumeRawFoods),
        HiveId.Pearl => nameof(HiveSettings.PearlConsumeRawFoods),
        HiveId.Primordial => nameof(HiveSettings.PrimordialConsumeRawFoods),
        HiveId.Northern => nameof(HiveSettings.NorthernConsumeRawFoods),
        HiveId.Dark => nameof(HiveSettings.DarkConsumeRawFoods),
        HiveId.Veil => nameof(HiveSettings.VeilConsumeRawFoods),
        HiveId.Eastern => nameof(HiveSettings.EasternConsumeRawFoods),
        HiveId.Ashland => nameof(HiveSettings.AshlandConsumeRawFoods),
        HiveId.Feral => nameof(HiveSettings.FeralConsumeRawFoods),
        HiveId.Sandstorm => nameof(HiveSettings.SandstormConsumeRawFoods),
        HiveId.Swampland => nameof(HiveSettings.SwamplandConsumeRawFoods),
        HiveId.Ashen => nameof(HiveSettings.AshenConsumeRawFoods),
        HiveId.Visceral => nameof(HiveSettings.VisceralConsumeRawFoods),
        HiveId.Midland => nameof(HiveSettings.MidlandConsumeRawFoods),
        _ => nameof(HiveSettings.WesternConsumeRawFoods),
    };

    /// <summary>Resolves the playable <see cref="HiveId"/> for <paramref name="raceId"/> from the active runtime snapshot (including bridge Fogmen).</summary>
    public static bool TryGetPlayableHive(string? raceId, out HiveId hive)
    {
        if (Active.TryGetPlayableHive(raceId, out hive))
            return true;

        if (FogmenRaces.IsPlayableFogman(raceId))
        {
            hive = HiveId.Deadhive;
            return true;
        }

        hive = default;
        return false;
    }

    /// <summary>Resolves the playable <see cref="HiveCaste"/> for <paramref name="raceId"/> from the active runtime snapshot.</summary>
    public static bool TryGetPlayableCaste(string? raceId, out HiveCaste caste)
    {
        if (Active.TryGetPlayableCaste(raceId, out caste))
            return true;

        if (FogmenRaces.IsFogPrinceOrQueen(raceId))
        {
            caste = HiveCaste.Prince;
            return true;
        }

        if (FogmenRaces.IsPlayableFogman(raceId))
        {
            caste = HiveCaste.Worker;
            return true;
        }

        caste = default;
        return false;
    }

    /// <summary>
    /// Hostile rogue/bandit factions whose squads reuse Hiver races (e.g. UWE's mixed-lineage <c>Savage Hive</c>
    /// and Dark Hive's <c>Dark Reavers</c>/<c>Steel Raiders</c>/<c>Traitors</c>). Excluded before the race-ID
    /// fallback in <see cref="TryGetNpcHive"/> so they are never falsely spared or made recruitable.
    /// </summary>
    static readonly HashSet<string> s_hostileRogueHiveFactionIds = new(StringComparer.Ordinal)
    {
        "2759716-Hiver Expansion.mod", // UWE: Savage Hive
        "5131014-Dark Hive.mod",       // Dark Hive: Dark Reavers
        "5131935-Dark Hive.mod",       // Dark Hive: Steel Raiders
        "5132544-Dark Hive.mod",       // Dark Hive: Traitors
    };

    /// <summary>Resolves the NPC <see cref="HiveId"/> for an NPC character using its faction ID and race ID.</summary>
    public static bool TryGetNpcHive(FactionRelations? relations, int factionIndex, string? raceId, out HiveId hive)
    {
        var active = Active;
        if (relations is not null && relations.IsClan(factionIndex))
        {
            hive = default;
            return false;
        }

        if (relations is not null && relations.Contains(factionIndex))
        {
            string factionId = relations.Factions[factionIndex].Id;
            if (s_hostileRogueHiveFactionIds.Contains(factionId))
            {
                hive = default;
                return false;
            }

            if (active.TryGetFactionHive(factionId, out hive))
                return true;

            // Known non-Hive faction (e.g. United Cities, Bandits, Slavers, Tech Hunters):
            // never fall back to race ID when an NPC explicitly belongs to a non-Hive faction,
            // even for factionless external Hive mods (e.g. standalone Primordial / Veil Hive).
            hive = default;
            return false;
        }

        if (active.TryGetNpcHive(raceId, out hive))
            return true;

        if (FogmenRaces.IsNpcFogman(raceId))
        {
            hive = HiveId.Deadhive;
            return true;
        }

        hive = default;
        return false;
    }

    /// <summary>Returns whether a playable character of <paramref name="raceId"/> is a leader caste (Prince or Queen).</summary>
    public static bool IsLeaderCaste(string? raceId) =>
        TryGetPlayableCaste(raceId, out var caste) && caste is HiveCaste.Prince or HiveCaste.Queen;

    /// <summary>
    /// Static lookup for recovering missing dynamic PH race IDs (<c>68</c>–<c>70</c> or <c>100</c>–<c>199</c>)
    /// during save load when an external mod was uninstalled or its compatibility toggle was turned Off.
    /// </summary>
    public static bool TryResolveDynamicRaceRecovery(
        string? raceId,
        out HiveCaste caste,
        out string[] preferredSourceIds,
        out string builtInFallbackRaceId)
    {
        switch (raceId)
        {
            case HiverRaceRegistry.LegacySouthernWorkerId:
                caste = HiveCaste.Worker;
                preferredSourceIds = [HiverRaceRegistry.VanillaSouthernWorkerId];
                builtInFallbackRaceId = HiverRaceRegistry.VanillaSouthernWorkerId;
                return true;
            case HiverRaceRegistry.LegacySouthernSoldierId:
                caste = HiveCaste.Soldier;
                preferredSourceIds = [HiverRaceRegistry.VanillaSouthernSoldierId];
                builtInFallbackRaceId = HiverRaceRegistry.VanillaSouthernSoldierId;
                return true;
            case HiverRaceRegistry.LegacySouthernPrinceId:
                caste = HiveCaste.Prince;
                preferredSourceIds = [HiverRaceRegistry.VanillaSouthernPrinceId];
                builtInFallbackRaceId = HiverRaceRegistry.VanillaSouthernPrinceId;
                return true;
            case HiverRaceRegistry.LegacyDeadhiveWorkerId:
                caste = HiveCaste.Worker;
                preferredSourceIds = [HiverRaceRegistry.VanillaDeadhiveWorkerId];
                builtInFallbackRaceId = HiverRaceRegistry.VanillaDeadhiveWorkerId;
                return true;
            case HiverRaceRegistry.LegacyDeadhiveSoldierId:
                caste = HiveCaste.Soldier;
                preferredSourceIds = [HiverRaceRegistry.VanillaDeadhiveSoldierId];
                builtInFallbackRaceId = HiverRaceRegistry.VanillaDeadhiveSoldierId;
                return true;
            case HiverRaceRegistry.LegacyDeadhivePrinceId:
                caste = HiveCaste.Prince;
                preferredSourceIds = [HiverRaceRegistry.VanillaDeadhivePrinceId];
                builtInFallbackRaceId = HiverRaceRegistry.VanillaDeadhivePrinceId;
                return true;
            case HiverRaceRegistry.LegacyWesternPraetorianId:
            case HiverRaceRegistry.HivesExpandedWesternPraetorianId:
                caste = HiveCaste.Praetorian;
                preferredSourceIds = [HiverRaceRegistry.HivesExpandedWesternPraetorianId];
                builtInFallbackRaceId = VanillaHiveSoldierId;
                return true;
            case HiverRaceRegistry.LegacySouthernPraetorianId:
            case HiverRaceRegistry.HivesExpandedSouthernPraetorianId:
                caste = HiveCaste.Praetorian;
                preferredSourceIds = [HiverRaceRegistry.HivesExpandedSouthernPraetorianId];
                builtInFallbackRaceId = HiverRaceRegistry.SouthernSoldierId;
                return true;
            case HiverRaceRegistry.LegacyDeadhivePraetorianId:
            case HiverRaceRegistry.HivesExpandedDeadhivePraetorianId:
                caste = HiveCaste.Praetorian;
                preferredSourceIds = [HiverRaceRegistry.HivesExpandedDeadhivePraetorianId];
                builtInFallbackRaceId = HiverRaceRegistry.DeadhiveSoldierId;
                return true;
            case PearlExecutorRaceId:
                caste = HiveCaste.Praetorian;
                preferredSourceIds = [PearlExecutorRaceId];
                builtInFallbackRaceId = VanillaHiveSoldierId;
                return true;
            case "1535101-QueenRetexture.mod":
                caste = HiveCaste.Queen;
                preferredSourceIds = [HiverRaceRegistry.SouthernQueenId];
                builtInFallbackRaceId = HiverRaceRegistry.SouthernQueenId;
                return true;
            case "1535099-QueenRetexture.mod":
                caste = HiveCaste.Queen;
                preferredSourceIds = [HiverRaceRegistry.DeadhiveQueenId];
                builtInFallbackRaceId = HiverRaceRegistry.DeadhiveQueenId;
                return true;
            case "1535114-UnlockRaces.mod":
                caste = HiveCaste.Queen;
                preferredSourceIds = [HiverRaceRegistry.WesternQueenId];
                builtInFallbackRaceId = HiverRaceRegistry.WesternQueenId;
                return true;
        }

        foreach (var spec in ExternalSpecs)
        {
            if (string.Equals(raceId, spec.CloneWorkerId, StringComparison.Ordinal)
                || string.Equals(raceId, spec.SourceWorkerId, StringComparison.Ordinal)
                || spec.AlternateWorkerIds.Contains(raceId, StringComparer.Ordinal))
            {
                caste = HiveCaste.Worker;
                preferredSourceIds = CollectSources(spec.SourceWorkerId, spec.AlternateWorkerIds);
                builtInFallbackRaceId = VanillaHiveWorkerId;
                return true;
            }

            if (string.Equals(raceId, spec.CloneSoldierId, StringComparison.Ordinal)
                || string.Equals(raceId, spec.SourceSoldierId, StringComparison.Ordinal)
                || spec.AlternateSoldierIds.Contains(raceId, StringComparer.Ordinal))
            {
                caste = HiveCaste.Soldier;
                preferredSourceIds = CollectSources(spec.SourceSoldierId, spec.AlternateSoldierIds);
                builtInFallbackRaceId = VanillaHiveSoldierId;
                return true;
            }

            if (string.Equals(raceId, spec.ClonePrinceId, StringComparison.Ordinal)
                || string.Equals(raceId, spec.SourcePrinceId, StringComparison.Ordinal)
                || spec.AlternatePrinceIds.Contains(raceId, StringComparer.Ordinal))
            {
                caste = HiveCaste.Prince;
                preferredSourceIds = CollectSources(spec.SourcePrinceId, spec.AlternatePrinceIds);
                builtInFallbackRaceId = VanillaHivePrinceId;
                return true;
            }

            if (string.Equals(raceId, spec.CloneQueenId, StringComparison.Ordinal)
                || string.Equals(raceId, spec.SourceQueenId, StringComparison.Ordinal)
                || spec.AlternateQueenIds.Contains(raceId, StringComparer.Ordinal))
            {
                caste = HiveCaste.Queen;
                preferredSourceIds = CollectSources(spec.SourceQueenId, spec.AlternateQueenIds);
                builtInFallbackRaceId = HiverRaceRegistry.WesternQueenId;
                return true;
            }

            if (string.Equals(raceId, spec.ClonePraetorianId, StringComparison.Ordinal)
                || string.Equals(raceId, spec.SourcePraetorianId, StringComparison.Ordinal)
                || spec.AlternatePraetorianIds.Contains(raceId, StringComparer.Ordinal))
            {
                caste = HiveCaste.Praetorian;
                preferredSourceIds = CollectSources(spec.SourcePraetorianId, spec.AlternatePraetorianIds);
                builtInFallbackRaceId = VanillaHiveSoldierId;
                return true;
            }
        }

        caste = default;
        preferredSourceIds = [];
        builtInFallbackRaceId = "";
        return false;
    }

    /// <summary>
    /// Static lookup for recovering missing dynamic PH birth-spawn <c>CHARACTER</c> IDs (<c>71</c>–<c>73</c>
    /// or <c>105</c>–<c>199</c>) onto a guaranteed built-in Playable Hivers birth character record.
    /// </summary>
    public static bool TryResolveDynamicSpawnCharRecovery(string? recordId, out string fallbackCharId)
    {
        switch (recordId)
        {
            case HivesExpanded.WesternPraetorianSpawnCharId:
                fallbackCharId = "10-PlayableHivers.mod";
                return true;
            case HivesExpanded.SouthernPraetorianSpawnCharId:
                fallbackCharId = "19-PlayableHivers.mod";
                return true;
            case HivesExpanded.DeadhivePraetorianSpawnCharId:
                fallbackCharId = "23-PlayableHivers.mod";
                return true;
        }

        foreach (var spec in ExternalSpecs)
        {
            if (string.Equals(recordId, spec.SpawnWorkerCharId, StringComparison.Ordinal))
            {
                fallbackCharId = "12-PlayableHivers.mod";
                return true;
            }

            if (string.Equals(recordId, spec.SpawnSoldierCharId, StringComparison.Ordinal))
            {
                fallbackCharId = "10-PlayableHivers.mod";
                return true;
            }

            if (string.Equals(recordId, spec.SpawnPrinceCharId, StringComparison.Ordinal))
            {
                fallbackCharId = "11-PlayableHivers.mod";
                return true;
            }

            if (string.Equals(recordId, spec.SpawnQueenCharId, StringComparison.Ordinal))
            {
                fallbackCharId = "13-PlayableHivers.mod";
                return true;
            }

            if (string.Equals(recordId, spec.SpawnPraetorianCharId, StringComparison.Ordinal))
            {
                fallbackCharId = "10-PlayableHivers.mod";
                return true;
            }
        }

        fallbackCharId = "";
        return false;
    }

    static string[] CollectSources(string? primary, string[] alternates, string? fallback = null)
    {
        var list = new List<string>(1 + alternates.Length + (fallback is null ? 0 : 1));
        if (!string.IsNullOrEmpty(primary))
            list.Add(primary);
        if (!string.IsNullOrEmpty(fallback) && !list.Contains(fallback, StringComparer.Ordinal))
            list.Add(fallback);
        foreach (string alt in alternates)
        {
            if (!string.IsNullOrEmpty(alt) && !list.Contains(alt, StringComparer.Ordinal))
                list.Add(alt);
        }

        return [.. list];
    }
}
