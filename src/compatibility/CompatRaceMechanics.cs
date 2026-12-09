using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Reusable, deterministic data-phase helpers for propagating or reverting compatibility-mod race
/// mechanics (weather immunities, natural armour, fists weapons, anatomy deltas, heads, animations,
/// AI goals, and skill stat multipliers) on Playable Hivers' playable race records.
/// </summary>
internal static class CompatRaceMechanics
{
    public const string HiverExoskeletonId = "1532525-Hiver Shell Experiment.mod";
    public const string HiverShellId = "1532526-Hiver Shell Experiment.mod";
    public const string HealCrippledLegsGoalId = "96153-rebirth.mod";
    public const int HeadArmourSlot = 3;
    public const int ShirtArmourSlot = 8;
    public const int BootsArmourSlot = 9;
    const string HiveSoldierChestMeshSuffix = "HiveSoldierChest.mesh";
    const string NorthernHiveBerserkerArmourId = "88-Ultimate Hive Mod.mod";
    const string NorthernHiveBerserkerMeshSuffix = "NorthernHiveBerserkerArmour.mesh";

    static readonly HashSet<string> HiveSoldierPlateArmourIds = new(StringComparer.Ordinal)
    {
        "1535099-Hiver_Expansion.mod", // Western Hive Soldier Plate Armor
        "1535124-Hiver_Expansion.mod", // Hive Soldier Plate Armor
        "1535136-Hiver_Expansion.mod", // Southern Hive Soldier Plate Armor
        "1535229-Hiver_Expansion.mod", // Black Carapace Hive Soldier Plate Armor
    };

    /// <summary>
    /// 34 Hives Expanded, Pearl Hive, and UHM plate chestplates &amp; helmets that are explicitly Queen-excluded
    /// by their owning mods but polluted with 15/16 Queens in <c>Animation - Collection Pack.mod</c> (ACP).
    /// </summary>
    static readonly HashSet<string> AcpQueenPollutedArmourIds = new(StringComparer.Ordinal)
    {
        // 12 Hives Expanded Heavy/Medium/Light Plate chestplates
        "1535110-Hiver_Expansion.mod",
        "1535111-Hiver_Expansion.mod",
        "1535118-Hiver_Expansion.mod",
        "1535120-Hiver_Expansion.mod",
        "1535122-Hiver_Expansion.mod",
        "1535123-Hiver_Expansion.mod",
        "1535130-Hiver_Expansion.mod",
        "1535134-Hiver_Expansion.mod",
        "1535135-Hiver_Expansion.mod",
        "1535225-Hiver_Expansion.mod",
        "1535227-Hiver_Expansion.mod",
        "1535228-Hiver_Expansion.mod",
        // 13 Hives Expanded Hive Helmets
        "1535140-Hiver_Expansion.mod",
        "1535142-Hiver_Expansion.mod",
        "1535144-Hiver_Expansion.mod",
        "1535147-Hiver_Expansion.mod",
        "1535149-Hiver_Expansion.mod",
        "1535150-Hiver_Expansion.mod",
        "1535151-Hiver_Expansion.mod",
        "1535153-Hiver_Expansion.mod",
        "1535154-Hiver_Expansion.mod",
        "1535155-Hiver_Expansion.mod",
        "1535233-Hiver_Expansion.mod",
        "1535235-Hiver_Expansion.mod",
        "1535236-Hiver_Expansion.mod",
        // 7 Pearl Hive custom plate chestplates & helmets
        "5007360-Pearl Hive.mod",
        "5007361-Pearl Hive.mod",
        "5007362-Pearl Hive.mod",
        "5007363-Pearl Hive.mod",
        "5007364-Pearl Hive.mod",
        "5007365-Pearl Hive.mod",
        "5007366-Pearl Hive.mod",
        // 2 UHM Northern Hive plate chestplates
        "90-Ultimate Hive Mod.mod",
        "91-Ultimate Hive Mod.mod",
    };

    /// <summary>4 Hives Expanded Bone armors/helmets that UHM &amp; UWE exclude Queens from, overridden by ACP.</summary>
    static readonly HashSet<string> AcpUhmUweQueenExcludedBoneArmourIds = new(StringComparer.Ordinal)
    {
        "1535112-Hiver_Expansion.mod", // Bone Armor
        "1535145-Hiver_Expansion.mod", // Rib Cage
        "1535115-Hiver_Expansion.mod", // Pelvis Helmet
        "1535252-Hiver_Expansion.mod", // Bone Ronin Helmet
    };

    /// <summary>
    /// Returns whether <paramref name="armour"/> is a Hives Expanded / UWE / UHM Hive Soldier Plate Armor
    /// (known canonical ID or using <c>HiveSoldierChest.mesh</c>), restricted to Soldier Drones and Praetorians.
    /// </summary>
    public static bool IsHiveSoldierPlateArmour(GameRecord armour) =>
        HiveSoldierPlateArmourIds.Contains(armour.StringId)
        || armour.GetPath("mesh").EndsWith(HiveSoldierChestMeshSuffix, StringComparison.OrdinalIgnoreCase)
        || armour.GetPath("mesh female").EndsWith(HiveSoldierChestMeshSuffix, StringComparison.OrdinalIgnoreCase);

    static bool IsNorthernHiveBerserkerArmour(GameRecord armour) =>
        string.Equals(armour.StringId, NorthernHiveBerserkerArmourId, StringComparison.Ordinal)
        || armour.GetPath("mesh").EndsWith(NorthernHiveBerserkerMeshSuffix, StringComparison.OrdinalIgnoreCase)
        || armour.GetPath("mesh female").EndsWith(NorthernHiveBerserkerMeshSuffix, StringComparison.OrdinalIgnoreCase);

    static bool IsTouchedByAcp(GameRecord record) =>
        string.Equals(record.DefinedBy, AnimationCollectionPackCompat.ModFileName, StringComparison.OrdinalIgnoreCase)
        || record.ModifiedBy.Any(static m => string.Equals(m, AnimationCollectionPackCompat.ModFileName, StringComparison.OrdinalIgnoreCase));

    static readonly string[] VanillaWesternHiverIds =
    [
        HiveLineageRegistry.VanillaHiveWorkerId,
        HiveLineageRegistry.VanillaHiveSoldierId,
        HiveLineageRegistry.VanillaHivePrinceId,
    ];

    static readonly string[] VanillaWorkerIds =
    [
        HiveLineageRegistry.VanillaHiveWorkerId,
        HiverRaceRegistry.VanillaSouthernWorkerId,
        HiverRaceRegistry.VanillaDeadhiveWorkerId,
    ];

    static readonly string[] VanillaSoldierIds =
    [
        HiveLineageRegistry.VanillaHiveSoldierId,
        HiverRaceRegistry.VanillaSouthernSoldierId,
        HiverRaceRegistry.VanillaDeadhiveSoldierId,
    ];

    static readonly string[] VanillaPrinceIds =
    [
        HiveLineageRegistry.VanillaHivePrinceId,
        HiverRaceRegistry.VanillaSouthernPrinceId,
        HiverRaceRegistry.VanillaDeadhivePrinceId,
    ];

    static readonly string[] HivesExpandedPraetorianIds =
    [
        HiverRaceRegistry.HivesExpandedWesternPraetorianId,
        HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
        HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
    ];

    static readonly string[] CompetingQueenSourceIds =
    [
        HiverRaceRegistry.QueenRetextureSouthernQueenId,
        HiverRaceRegistry.QueenRetextureDeadhiveQueenId,
        HiverRaceRegistry.UnlockedSubracesQueenId,
    ];

    static readonly string[] NativeQueenIds =
    [
        HiverRaceRegistry.VanillaHiveQueenId,
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    static readonly string[] QueenRetextureQueenIds =
    [
        HiverRaceRegistry.QueenRetextureSouthernQueenId,
        HiverRaceRegistry.QueenRetextureDeadhiveQueenId,
    ];

    static readonly string[] UnlockedSubracesQueenIds =
    [
        HiverRaceRegistry.UnlockedSubracesQueenId,
    ];

    static readonly string[] NativeAndCompetingQueenIds =
    [
        HiverRaceRegistry.VanillaHiveQueenId,
        HiverRaceRegistry.QueenRetextureSouthernQueenId,
        HiverRaceRegistry.QueenRetextureDeadhiveQueenId,
        HiverRaceRegistry.UnlockedSubracesQueenId,
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    /// <summary>Returns whether a real (non-phantom-stub) <c>Hiver Shell</c> (<c>1532526-Hiver Shell Experiment.mod</c>) armour record is loaded in <paramref name="data"/>.</summary>
    public static bool HasHiverShellItem(GameDatabase data) =>
        data.Find(HiverShellId) is { Type: FcsRecordType.Armour } armour
        && CompatEditSession.IsRealRecord(armour);

    /// <summary>
    /// Returns whether any loaded real mod unlocks the shirt slot (<c>no shirts = false</c>) on vanilla
    /// <c>Hive Queen</c> (<c>57335-Newwworld.mod</c>), a real competing Queen record, or any active enabled
    /// Playable Hivers Queen (e.g. <c>Just a Hiver Mod</c>, <c>Ultimate Hive Mod</c>,
    /// <c>Universal Wasteland Expansion</c>, <c>Ashen_Hive.mod</c> / Visceral Hive, or a custom Queen shirt mod).
    /// </summary>
    public static bool HasQueenShirtUnlockMod(GameDatabase data, HiveLineageData lineages)
    {
        if (HasExplicitQueenShirtUnlock(data, HiverRaceRegistry.VanillaHiveQueenId))
            return true;

        foreach (string competingQueenId in CompetingQueenSourceIds)
        {
            if (HasExplicitQueenShirtUnlock(data, competingQueenId))
                return true;
        }

        foreach (string activeQueenId in lineages.GetPlayableIdsByCaste(HiveCaste.Queen))
        {
            if (HasExplicitQueenShirtUnlock(data, activeQueenId))
                return true;
        }

        return false;
    }

    /// <summary>Convenience overload of <see cref="HasQueenShirtUnlockMod(GameDatabase, HiveLineageData)"/> for an active <see cref="CompatEditSession"/>.</summary>
    public static bool HasQueenShirtUnlockMod(CompatEditSession session) =>
        HasQueenShirtUnlockMod(session.Data, session.Lineages);

    static bool HasExplicitQueenShirtUnlock(GameDatabase data, string raceId) =>
        data.Find(raceId) is { Type: FcsRecordType.Race } race
        && CompatEditSession.IsRealRecord(race)
        && !race.GetBool("no shirts", true);

    public const int SpecialFoodItemFunction = 15;
    public const string RawMeatId = "42243-rebirth.mod";
    public const string FoulRawMeatId = "50567-rebirth.mod";
    public const string HumanTeethId = "51372-rebirth.mod";
    public const string GrandFishId = "50514-Newwworld.mod";
    public const string ThinfishId = "50517-Newwworld.mod";

    static readonly string[] KnownRawFoodIds =
    [
        RawMeatId,
        FoulRawMeatId,
        HumanTeethId,
        GrandFishId,
        ThinfishId,
    ];

    /// <summary>
    /// Collects all raw/restricted food item IDs present in <paramref name="data"/>: the known vanilla &amp; UWE
    /// raw foods (<c>Raw Meat</c>, <c>Foul Raw Meat</c>, <c>Human Teeth</c>, <c>Grand Fish</c>, <c>Thinfish</c>)
    /// plus every <see cref="FcsRecordType.Item"/> with <c>item function == 15</c> (<c>ITEM_FOOD_RESTRICTED</c>)
    /// added by any overhaul or fishing/hunting mod.
    /// </summary>
    public static IReadOnlyList<string> CollectRawFoodItemIds(GameDatabase data)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string knownId in KnownRawFoodIds)
        {
            if (data.Find(knownId) is { Type: FcsRecordType.Item })
                ids.Add(knownId);
        }

        foreach (var item in data.OfType(FcsRecordType.Item))
        {
            if (item.GetInt("item function", -1) == SpecialFoodItemFunction)
                ids.Add(item.StringId);
        }

        return [.. ids.OrderBy(static id => id, StringComparer.Ordinal)];
    }

    static readonly string[] HeadCategories = ["heads male", "heads female"];

    /// <summary>
    /// Post-FCS-merge data-phase pass reconciling shirt equipment slots across all active playable Hivers
    /// (headgear <c>no hats</c> flags are reconciled authoritatively in <see cref="ReconcileHiverHeadAndShirtRules"/>
    /// during <c>EditLateData</c> after ACP cleanup and <see cref="HiverHeadgearRegistry"/> discovery):
    /// <list type="bullet">
    ///   <item><b>Shoes (<c>no shoes</c>):</b> preserved as merged from FCS (never defensively forced to
    ///   <c>true</c>), so third-party Hiver boot/shoe mods work without being clobbered.</item>
    ///   <item><b>Non-Queen shirts (<c>no shirts</c>):</b> sets <c>no shirts = false</c> on all active
    ///   playable non-Queen Hivers (Workers, Soldiers, Princes, Praetorians) so they can wear Hiver shirts,
    ///   Hives Expanded shirts, and <c>Hiver Exoskeleton</c> while <see cref="ReconcileHiverHeadAndShirtRules"/>
    ///   preserves vanilla/mod-author exclusions on non-Hiver shirts.</item>
    ///   <item><b>Standardized Queen shirts (<c>no shirts</c>):</b> keys off <see cref="HasQueenShirtUnlockMod(CompatEditSession)"/>.
    ///   Whenever any loaded real mod enables the shirt slot on a Queen (<c>no shirts = false</c>), standardizes
    ///   <c>no shirts = false</c> across every active playable Queen; otherwise enforces vanilla <c>no shirts = true</c>.</item>
    /// </list>
    /// </summary>
    public static int ReconcileHiverEquipmentSlots(CompatEditSession session)
    {
        bool hasQueenShirtUnlock = HasQueenShirtUnlockMod(session);
        bool queenNoShirts = !hasQueenShirtUnlock;
        int nonQueenShirtUpdated = 0;
        int queenShirtUpdated = 0;

        foreach (string raceId in session.Lineages.GetAllPlayableNonQueenIds())
        {
            if (!session.HasRace(raceId))
                continue;

            bool current = ReadEffectiveBool(session, raceId, "no shirts", false);
            if (current)
            {
                session.GetOrEdit(raceId).Bools["no shirts"] = false;
                nonQueenShirtUpdated++;
            }
        }

        foreach (string queenId in session.Lineages.GetPlayableIdsByCaste(HiveCaste.Queen))
        {
            if (!session.HasRace(queenId))
                continue;

            bool current = ReadEffectiveBool(session, queenId, "no shirts", false);
            if (current != queenNoShirts)
            {
                session.GetOrEdit(queenId).Bools["no shirts"] = queenNoShirts;
                queenShirtUpdated++;
            }
        }

        if (nonQueenShirtUpdated > 0 || queenShirtUpdated > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat HiverEquipmentSlots: hasQueenShirtUnlock={hasQueenShirtUnlock}, updated {nonQueenShirtUpdated} non-Queen no shirts=false, {queenShirtUpdated} Queen no shirts={queenNoShirts}"));
        }

        return nonQueenShirtUpdated + queenShirtUpdated;
    }

    /// <summary>
    /// Data-phase physiology, AI goal, and skill-bonus sanitization across all active playable Hivers:
    /// <list type="bullet">
    ///   <item>Appends vanilla AI Goal <c>96153-rebirth.mod</c> (<c>Heal my legs when crippled</c>, <c>4/100/0</c>) to any active playable Hiver missing it (Queens, Southern W/S, Deadhive, Ashen Hive).</item>
    ///   <item>Sanitizes <c>stats good*</c> / <c>stats bad*</c> integer fields on active playable Hivers: clears out-of-range <see cref="StatsEnumerated"/> IDs, removes duplicates, and clears any stat duplicated in both <c>stats good</c> and <c>stats bad</c> (preserving <c>stats bad</c> to match Meitou's precedence).</item>
    /// </list>
    /// </summary>
    public static int ReconcileHiverPhysiologyAndAi(CompatEditSession session)
    {
        bool hasHealLegsGoal = session.Data.Find(HealCrippledLegsGoalId) is not null;
        int goalEdits = 0;
        int statEdits = 0;

        foreach (string raceId in session.Lineages.GetAllActivePlayableRaceIds())
        {
            if (!session.HasRace(raceId))
                continue;

            if (hasHealLegsGoal
                && session.TryAppendReference(raceId, "AI Goals", HealCrippledLegsGoalId, value0: 4, value1: 100))
            {
                goalEdits++;
            }

            statEdits += SanitizeRaceStatBonusFields(session, raceId);
        }

        if (goalEdits > 0 || statEdits > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat HiverPhysiologyAndAi: added {goalEdits} crippled-leg AI goal(s) and sanitized {statEdits} invalid/conflicting stat bonus field(s)"));
        }

        return goalEdits + statEdits;
    }

    static int SanitizeRaceStatBonusFields(CompatEditSession session, string raceId)
    {
        if (session.Data.Find(raceId) is not { Type: FcsRecordType.Race } record)
            return 0;

        var effectiveInts = new Dictionary<string, int>(record.Ints, StringComparer.Ordinal);
        if (session.PendingEdits.TryGetValue(raceId, out var pending))
        {
            foreach (var (k, v) in pending.Ints)
                effectiveInts[k] = v;
        }

        var badKeys = effectiveInts.Keys
            .Where(static k => k.StartsWith("stats bad", StringComparison.Ordinal))
            .OrderBy(static k => k, StringComparer.Ordinal)
            .ToList();
        var goodKeys = effectiveInts.Keys
            .Where(static k => k.StartsWith("stats good", StringComparison.Ordinal))
            .OrderBy(static k => k, StringComparer.Ordinal)
            .ToList();

        int edits = 0;
        var seenBadStats = new HashSet<int>();
        foreach (string key in badKeys)
        {
            int val = effectiveInts[key];
            if (val == 0)
                continue;

            if (val < 0 || val >= (int)StatsEnumerated.End || !seenBadStats.Add(val))
            {
                session.GetOrEdit(raceId).Ints[key] = 0;
                edits++;
            }
        }

        var seenGoodStats = new HashSet<int>();
        foreach (string key in goodKeys)
        {
            int val = effectiveInts[key];
            if (val == 0)
                continue;

            if (val < 0 || val >= (int)StatsEnumerated.End || seenBadStats.Contains(val) || !seenGoodStats.Add(val))
            {
                session.GetOrEdit(raceId).Ints[key] = 0;
                edits++;
            }
        }

        return edits;
    }

    /// <summary>
    /// Late data-phase 4-pass reconciliation (runs after <see cref="EquipmentCompat.EditLateData"/>):
    /// <list type="number">
    ///   <item><b>Pass 1 (Soldier Plate, ACP cleanup, Shirts):</b> restricts Soldier Plate Armors strictly to Soldiers
    ///   and Praetorians, strips ACP Queen pollution (or extends ACP overrides when <c>UseAcpArmourOverrides</c> is On)
    ///   before headgear discovery, and reconciles <c>slot == 8</c> Hiver shirts and <c>races exclude</c> blacklists.</item>
    ///   <item><b>Pass 2 (Generalized headgear discovery):</b> collects registered headgear from
    ///   <see cref="HiverHeadgearRegistry"/> (including built-in <c>Hiver Shell</c> and dependent code-mod registrations)
    ///   and post-ACP Hiver-only FCS <c>slot == 3</c> headgear whitelists.</item>
    ///   <item><b>Pass 3 (<c>no hats</c> reconciliation):</b> unlocks <c>no hats = false</c> on Soldiers/Praetorians
    ///   and Queens whenever active headgear explicitly targets their caste, while preserving each race's merged FCS
    ///   <c>no hats</c> value when no targeted headgear is loaded (keeping vanilla <c>no hats = true</c> defaults while
    ///   respecting external pure-FCS hat-unlocking mods).</item>
    ///   <item><b>Pass 4 (Headgear allowlist &amp; exclusion pass):</b> propagates active Hiver headgear allowlists
    ///   across matching castes and excludes unlocked Soldiers/Praetorians and Queens from all non-matching helmets.</item>
    /// </list>
    /// </summary>
    public static int ReconcileHiverHeadAndShirtRules(CompatEditSession session)
    {
        bool hasQueenShirtUnlock = HasQueenShirtUnlockMod(session);
        bool hasAcp = AnimationCollectionPackCompat.IsPresent(session.Data);
        bool useAcpArmourOverrides = hasAcp
            && session.UserSettings.ReadBoolOrDefault(
                nameof(HiveSettings.UseAcpArmourOverrides),
                defaultValue: false);
        bool hasUhmOrUwe = session.Lineages.HasUltimateHiveMod || session.Lineages.HasUniversalWastelandExpansion;

        var allPlayableIds = session.Lineages.GetAllActivePlayableRaceIds()
            .Where(session.HasRace)
            .ToList();
        var nonQueenIds = session.Lineages.GetAllPlayableNonQueenIds()
            .Where(session.HasRace)
            .ToList();
        var activeQueenIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Queen)
            .Where(session.HasRace)
            .ToList();
        var activePrinceIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Prince)
            .Where(session.HasRace)
            .ToList();
        var activeWorkerIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Worker)
            .Where(session.HasRace)
            .ToList();
        var activeWorkersAndPrincesIds = activeWorkerIds.Concat(activePrinceIds).ToList();
        var soldierIds = session.Lineages.GetAllPlayableSoldierAndPraetorianIds()
            .Where(session.HasRace)
            .ToList();
        var soldierIdSet = new HashSet<string>(soldierIds, StringComparer.Ordinal);
        var nonSoldierPlayableIds = allPlayableIds
            .Where(id => !soldierIdSet.Contains(id))
            .ToList();
        var allQueenCleanupIds = activeQueenIds
            .Concat([HiverRaceRegistry.VanillaHiveQueenId])
            .Concat(CompetingQueenSourceIds)
            .Concat(HiveLineageRegistry.ExternalSpecs.Select(static s => s.SourceQueenId).OfType<string>().Where(static id => id.Length > 0))
            .Concat(HiveLineageRegistry.ExternalSpecs.SelectMany(static s => s.AlternateQueenIds))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToList();
        var allQueenSet = new HashSet<string>(allQueenCleanupIds, StringComparer.Ordinal);
        var nonSoldierWhitelistCleanupIds = nonSoldierPlayableIds
            .Concat(allQueenCleanupIds)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToList();

        var allSoldierAndPraetorianSet = new HashSet<string>(soldierIds, StringComparer.Ordinal)
        {
            HiveLineageRegistry.VanillaHiveSoldierId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
            HiveLineageRegistry.PearlExecutorRaceId,
        };
        var allKnownHiverRaceIds = new HashSet<string>(allPlayableIds, StringComparer.Ordinal)
        {
            HiveLineageRegistry.VanillaHiveWorkerId,
            HiveLineageRegistry.VanillaHiveSoldierId,
            HiveLineageRegistry.VanillaHivePrinceId,
            HiverRaceRegistry.VanillaHiveQueenId,
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
            HiveLineageRegistry.PearlExecutorRaceId,
        };
        foreach (string qId in allQueenCleanupIds)
            allKnownHiverRaceIds.Add(qId);

        foreach (var spec in HiveLineageRegistry.ExternalSpecs)
        {
            foreach (string? id in new[] { spec.SourceWorkerId, spec.SourceSoldierId, spec.SourcePrinceId, spec.SourceQueenId, spec.SourcePraetorianId })
            {
                if (!string.IsNullOrEmpty(id))
                    allKnownHiverRaceIds.Add(id);
            }

            foreach (string id in spec.AlternateWorkerIds.Concat(spec.AlternateSoldierIds).Concat(spec.AlternatePrinceIds).Concat(spec.AlternateQueenIds).Concat(spec.AlternatePraetorianIds))
                allKnownHiverRaceIds.Add(id);

            if (!string.IsNullOrEmpty(spec.SourceSoldierId))
                allSoldierAndPraetorianSet.Add(spec.SourceSoldierId);
            if (!string.IsNullOrEmpty(spec.SourcePraetorianId))
                allSoldierAndPraetorianSet.Add(spec.SourcePraetorianId);
            foreach (string id in spec.AlternateSoldierIds)
                allSoldierAndPraetorianSet.Add(id);
            foreach (string id in spec.AlternatePraetorianIds)
                allSoldierAndPraetorianSet.Add(id);
        }

        foreach (var mapping in HiverRaceRegistry.All.Concat(session.Lineages.GetAllDynamicMappings()))
        {
            allKnownHiverRaceIds.Add(mapping.SourceRaceId);
            foreach (string targetId in mapping.DerivedPlayableIds)
                allKnownHiverRaceIds.Add(targetId);

            if (mapping.Caste is HiveCaste.Soldier or HiveCaste.Praetorian)
            {
                allSoldierAndPraetorianSet.Add(mapping.SourceRaceId);
                foreach (string targetId in mapping.DerivedPlayableIds)
                    allSoldierAndPraetorianSet.Add(targetId);
            }
            else if (mapping.Caste == HiveCaste.Queen)
            {
                allQueenSet.Add(mapping.SourceRaceId);
                foreach (string targetId in mapping.DerivedPlayableIds)
                    allQueenSet.Add(targetId);
            }
        }

        int headEdits = 0;
        int hatSlotEdits = 0;
        int shirtEdits = 0;
        int soldierPlateEdits = 0;
        int acpOverrideEdits = 0;
        HashSet<string>? acpOptedInQueenHeadgear = null;

        // Pass 1: Soldier Plate Armor, ACP Queen-pollution cleanup, and Shirt (slot == 8) reconciliation.
        // Running ACP cleanup BEFORE headgear discovery ensures ACP's polluted Queen references never
        // falsely trigger Queen headgear unlocking when UseAcpArmourOverrides is Off.
        foreach (var armour in session.Data
                     .OfType(FcsRecordType.Armour)
                     .OrderBy(static r => r.StringId, StringComparer.Ordinal))
        {
            if (CompatEditSession.IsPhantomStub(armour))
                continue;

            int slot = armour.GetInt("slot", -1);

            // 1a. Hive Soldier Plate Armor (Hives Expanded / UWE / UHM) & Northern Hive Berserker Plate Armor (88-UHM):
            //     strictly Soldiers & Praetorians only (unless 88-UHM is under ACP with UseAcpArmourOverrides=On).
            bool isBerserker = IsNorthernHiveBerserkerArmour(armour);
            if (IsHiveSoldierPlateArmour(armour) || (isBerserker && !(useAcpArmourOverrides && IsTouchedByAcp(armour))))
            {
                var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
                if (effectiveAllow.Count > 0)
                {
                    foreach (string soldierId in soldierIds)
                    {
                        if (!effectiveAllow.Contains(soldierId)
                            && session.TryAppendReference(armour.StringId, "races", soldierId))
                        {
                            soldierPlateEdits++;
                        }
                    }

                    foreach (string nonSoldierId in nonSoldierWhitelistCleanupIds)
                    {
                        if (effectiveAllow.Contains(nonSoldierId)
                            && session.TryRemoveReference(armour.StringId, "races", nonSoldierId))
                        {
                            soldierPlateEdits++;
                        }
                    }
                }
                else
                {
                    var effectiveExclude = BuildEffectiveReferenceSet(session, armour, "races exclude");
                    foreach (string soldierId in soldierIds)
                    {
                        if (effectiveExclude.Contains(soldierId)
                            && session.TryRemoveReference(armour.StringId, "races exclude", soldierId))
                        {
                            soldierPlateEdits++;
                        }
                    }

                    foreach (string nonSoldierId in nonSoldierPlayableIds)
                    {
                        if (!effectiveExclude.Contains(nonSoldierId)
                            && session.TryAppendReference(armour.StringId, "races exclude", nonSoldierId))
                        {
                            soldierPlateEdits++;
                        }
                    }
                }

                continue;
            }

            // 1b. ACP Hiver armor overrides (gated behind UseAcpArmourOverrides, default Off):
            //     - When Off: undo ACP's Queen/Prince pollution on 34 HE/Pearl/UHM plate/helmets and 4 UHM/UWE Queen-excluded
            //       HE Bone armors/helmets.
            //     - When On: preserve ACP's overrides and extend them consistently across all active Queens (and Princes on 88-UHM).
            if (hasAcp && IsTouchedByAcp(armour))
            {
                if (isBerserker && useAcpArmourOverrides)
                {
                    var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
                    if (effectiveAllow.Count > 0)
                    {
                        foreach (string targetId in soldierIds.Concat(activePrinceIds).Concat(activeQueenIds))
                        {
                            if (!effectiveAllow.Contains(targetId)
                                && session.TryAppendReference(armour.StringId, "races", targetId))
                            {
                                acpOverrideEdits++;
                            }
                        }
                    }
                }
                else if (AcpQueenPollutedArmourIds.Contains(armour.StringId)
                    || (hasUhmOrUwe && AcpUhmUweQueenExcludedBoneArmourIds.Contains(armour.StringId)))
                {
                    var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
                    if (effectiveAllow.Count > 0)
                    {
                        if (!useAcpArmourOverrides)
                        {
                            foreach (string queenId in allQueenCleanupIds)
                            {
                                if (effectiveAllow.Contains(queenId)
                                    && session.TryRemoveReference(armour.StringId, "races", queenId))
                                {
                                    acpOverrideEdits++;
                                }
                            }
                        }
                        else
                        {
                            foreach (string queenId in activeQueenIds)
                            {
                                if (!effectiveAllow.Contains(queenId)
                                    && session.TryAppendReference(armour.StringId, "races", queenId))
                                {
                                    acpOverrideEdits++;
                                }
                            }

                            // Preserve ACP-opted-in multi-race bone helmets (e.g. Pelvis / Bone Ronin Helmet)
                            // through Pass 4's Queen headgear filter so Pass 4 does not strip what Pass 1b just added.
                            if (slot == HeadArmourSlot)
                            {
                                acpOptedInQueenHeadgear ??= new HashSet<string>(StringComparer.Ordinal);
                                acpOptedInQueenHeadgear.Add(armour.StringId);
                            }
                        }
                    }
                }
            }

            // 1c. Shirt slot (slot == 8): allow all non-Queen Hivers (and all Queens when Queen shirts are unlocked)
            //     on Hiver shirts & Hiver Exoskeleton, while keeping vanilla/mod-author exclusions intact on Human & non-Hiver shirts.
            if (slot == ShirtArmourSlot)
            {
                bool isExoskeleton = string.Equals(armour.StringId, HiverExoskeletonId, StringComparison.Ordinal);
                var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
                if (effectiveAllow.Count > 0)
                {
                    bool isHiverShirt = isExoskeleton
                        || VanillaWesternHiverIds.All(effectiveAllow.Contains);
                    if (isHiverShirt)
                    {
                        bool allowQueens = hasQueenShirtUnlock
                            || (!isExoskeleton && effectiveAllow.Contains(HiverRaceRegistry.VanillaHiveQueenId));
                        var targetIds = allowQueens ? allPlayableIds : nonQueenIds;
                        foreach (string targetId in targetIds)
                        {
                            if (!effectiveAllow.Contains(targetId)
                                && session.TryAppendReference(armour.StringId, "races", targetId))
                            {
                                shirtEdits++;
                            }
                        }
                    }
                }
                else
                {
                    var effectiveExclude = BuildEffectiveReferenceSet(session, armour, "races exclude");
                    var authoredExclude = new HashSet<string>(
                        armour.GetReferences("races exclude").Select(static r => r.TargetStringId),
                        StringComparer.Ordinal);
                    if (isExoskeleton)
                    {
                        var unblockIds = hasQueenShirtUnlock ? allPlayableIds : nonQueenIds;
                        foreach (string raceId in unblockIds)
                        {
                            if (effectiveExclude.Contains(raceId)
                                && session.TryRemoveReference(armour.StringId, "races exclude", raceId))
                            {
                                shirtEdits++;
                            }
                        }
                    }
                    else
                    {
                        bool excludesAllVanillaHivers = effectiveExclude.Count > 0
                            && VanillaWesternHiverIds.All(effectiveExclude.Contains);
                        if (excludesAllVanillaHivers)
                        {
                            foreach (string activeId in allPlayableIds)
                            {
                                if (effectiveExclude.Contains(activeId))
                                    continue;

                                bool isQueen = session.Lineages.TryGetPlayableCaste(activeId, out var caste)
                                    && caste == HiveCaste.Queen;

                                bool overrideQueenSkip = isQueen && !IsArmourDefinedByQueensSourceMod(session, armour, activeId);
                                if (!overrideQueenSkip && ShouldSkipExternalModExclusion(session, armour, authoredExclude, activeId))
                                    continue;

                                if (session.TryAppendReference(armour.StringId, "races exclude", activeId))
                                    shirtEdits++;
                            }
                        }
                    }
                }
            }
        }

        // Pass 2: Generalized Hiver headgear discovery (registered items + post-ACP Hiver-only FCS slot == 3 whitelists).
        var headgear = HiverHeadgearRegistry.DiscoverActiveHeadgear(
            session,
            allKnownHiverRaceIds,
            allSoldierAndPraetorianSet,
            allQueenSet,
            armour => BuildEffectiveReferenceSet(session, armour, "races"));
        if (acpOptedInQueenHeadgear is not null)
            headgear.QueenAllowedIds.UnionWith(acpOptedInQueenHeadgear);

        // Pass 3: Reconcile no hats on active playable Hivers in EditLateData.
        // Unlock no hats = false whenever active Hiver headgear targets Soldiers/Praetorians or Queens;
        // when no targeted Hiver headgear is loaded, preserve each race's merged FCS no hats value so vanilla
        // no hats = true defaults hold while external pure-FCS hat-unlocking mods are respected.
        if (headgear.HasSoldierHeadgear)
        {
            foreach (string soldierId in soldierIds)
            {
                if (ReadEffectiveBool(session, soldierId, "no hats", false))
                {
                    session.GetOrEdit(soldierId).Bools["no hats"] = false;
                    hatSlotEdits++;
                }
            }
        }

        if (headgear.HasQueenHeadgear)
        {
            foreach (string queenId in activeQueenIds)
            {
                if (ReadEffectiveBool(session, queenId, "no hats", false))
                {
                    session.GetOrEdit(queenId).Bools["no hats"] = false;
                    hatSlotEdits++;
                }
            }
        }

        foreach (string nonRestrictedId in activeWorkersAndPrincesIds)
        {
            if (ReadEffectiveBool(session, nonRestrictedId, "no hats", false))
            {
                session.GetOrEdit(nonRestrictedId).Bools["no hats"] = false;
                hatSlotEdits++;
            }
        }

        // Pass 4: Extend active Hiver headgear allowlists across matching castes, and exclude Soldiers/Praetorians
        // and Queens from all non-matching slot == 3 helmets whenever their headgear slot is unlocked.
        foreach (var (armourId, scope) in headgear.ScopedItems.OrderBy(static kv => kv.Key, StringComparer.Ordinal))
        {
            if ((scope & HiverHeadgearScope.WorkersAndPrinces) != 0)
            {
                foreach (string raceId in activeWorkersAndPrincesIds)
                {
                    if (session.TryAppendReference(armourId, "races", raceId))
                        headEdits++;
                }
            }

            if ((scope & HiverHeadgearScope.SoldiersAndPraetorians) != 0)
            {
                foreach (string soldierId in soldierIds)
                {
                    if (session.TryAppendReference(armourId, "races", soldierId))
                        headEdits++;
                }
            }

            if ((scope & HiverHeadgearScope.Queens) != 0)
            {
                foreach (string queenId in activeQueenIds)
                {
                    if (session.TryAppendReference(armourId, "races", queenId))
                        headEdits++;
                }
            }
        }

        if (headgear.HasSoldierHeadgear || headgear.HasQueenHeadgear)
        {
            foreach (var armour in session.Data
                         .OfType(FcsRecordType.Armour)
                         .OrderBy(static r => r.StringId, StringComparer.Ordinal))
            {
                if (CompatEditSession.IsPhantomStub(armour) || armour.GetInt("slot", -1) != HeadArmourSlot)
                    continue;

                bool excludeSoldiers = headgear.HasSoldierHeadgear && !headgear.SoldierAllowedIds.Contains(armour.StringId);
                bool excludeQueens = headgear.HasQueenHeadgear && !headgear.QueenAllowedIds.Contains(armour.StringId);
                if (!excludeSoldiers && !excludeQueens)
                    continue;

                var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
                if (effectiveAllow.Count > 0)
                {
                    if (excludeSoldiers && effectiveAllow.Any(id => !allSoldierAndPraetorianSet.Contains(id)))
                    {
                        foreach (string soldierId in soldierIds)
                        {
                            if (effectiveAllow.Contains(soldierId)
                                && session.TryRemoveReference(armour.StringId, "races", soldierId))
                            {
                                headEdits++;
                            }
                        }
                    }

                    if (excludeQueens && effectiveAllow.Any(id => !allQueenSet.Contains(id)))
                    {
                        foreach (string queenId in allQueenCleanupIds)
                        {
                            if (effectiveAllow.Contains(queenId)
                                && session.TryRemoveReference(armour.StringId, "races", queenId))
                            {
                                headEdits++;
                            }
                        }
                    }
                }
                else
                {
                    if (excludeSoldiers)
                    {
                        foreach (string soldierId in soldierIds)
                        {
                            if (session.TryAppendReference(armour.StringId, "races exclude", soldierId))
                                headEdits++;
                        }
                    }

                    if (excludeQueens)
                    {
                        foreach (string queenId in activeQueenIds)
                        {
                            if (session.TryAppendReference(armour.StringId, "races exclude", queenId))
                                headEdits++;
                        }
                    }
                }
            }
        }

        if (headEdits > 0 || hatSlotEdits > 0 || shirtEdits > 0 || soldierPlateEdits > 0 || acpOverrideEdits > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat HiverEquipmentRules: headEdits={headEdits}, hatSlotEdits={hatSlotEdits} (soldierHeadgear={headgear.SoldierAllowedIds.Count}, queenHeadgear={headgear.QueenAllowedIds.Count}), shirtEdits={shirtEdits} (hasQueenShirtUnlock={hasQueenShirtUnlock}), soldierPlateEdits={soldierPlateEdits}, acpOverrideEdits={acpOverrideEdits} (useAcpArmourOverrides={useAcpArmourOverrides})"));
        }

        return headEdits + hatSlotEdits + shirtEdits + soldierPlateEdits + acpOverrideEdits;
    }

    /// <summary>
    /// Late data-phase strictly additive footwear reconciliation (runs in <c>EditLateData</c> after
    /// <see cref="EquipmentCompat.EditLateData"/> so both pure-FCS mods and code mods loaded below
    /// Playable Hivers are honored):
    /// <list type="number">
    ///   <item><b>Per-caste <c>no shoes = false</c> propagation (including Queens):</b> detects explicit
    ///   <c>no shoes = false</c> unlocks on vanilla/native Hiver castes and header-verified HE/competing
    ///   sources (diffing against <see cref="CompatEditSession.BaseGameData"/> when available to guard
    ///   against baseline drift, while scoping detection away from external Hive races so external mods with
    ///   omitted or <c>false</c> <c>no shoes</c> never false-trigger vanilla or unrelated Hives) and
    ///   propagates <c>no shoes = false</c> to matching active playable Hivers across built-in, Praetorian,
    ///   external, and synthesized castes — extending to all active Queens whenever a mod explicitly unlocks
    ///   a vanilla/native/present-competing Queen or unlocks all three base Hiver castes (Workers, Soldiers,
    ///   and Princes).</item>
    ///   <item><b>Additive <c>slot == 9</c> (<c>AttachSlot.Boots</c>) whitelist propagation &amp; base-boot
    ///   Queen symmetry:</b> extends any third-party Hiver boot <c>races</c> whitelist referencing
    ///   vanilla/native/HE castes onto matching active playable castes (including Queens for all-caste Hiver
    ///   boots), mirrors explicit all-Western-Hiver <c>races exclude</c> edits on vanilla base-game boots onto
    ///   Queens unlocked via all-base-caste Hiver boot mods when an author omitted <c>57335</c> (never
    ///   blocking Queen-only shoe mods or inventing <c>races exclude</c> blacklists against unrelated
    ///   third-party boots), and leaves external-Hive-exclusive boots untouched.</item>
    /// </list>
    /// </summary>
    public static int ReconcileHiverFootwearRules(CompatEditSession session)
    {
        bool hasHivesExpanded = HivesExpanded.IsPresent(session.Data);
        bool hasWorkerShoeUnlock = HasVanillaCasteShoeUnlock(session, VanillaWorkerIds);
        bool hasSoldierShoeUnlock = HasVanillaCasteShoeUnlock(session, VanillaSoldierIds);
        bool hasPraetorianShoeUnlock = hasSoldierShoeUnlock
            || (hasHivesExpanded && HasVanillaCasteShoeUnlock(session, HivesExpandedPraetorianIds));
        bool hasPrinceShoeUnlock = HasVanillaCasteShoeUnlock(session, VanillaPrinceIds);
        bool hasAllBaseCasteShoeUnlocks = hasWorkerShoeUnlock && hasSoldierShoeUnlock && hasPrinceShoeUnlock;
        bool hasQueenShoeUnlock = hasAllBaseCasteShoeUnlocks
            || HasVanillaCasteShoeUnlock(session, NativeQueenIds)
            || (QueenRetexture.IsPresent(session.Data) && HasVanillaCasteShoeUnlock(session, QueenRetextureQueenIds))
            || (UnlockedSubraces.IsPresent(session.Data) && HasVanillaCasteShoeUnlock(session, UnlockedSubracesQueenIds));

        var activeWorkerIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Worker)
            .Where(session.HasRace)
            .ToList();
        var activeSoldierIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Soldier)
            .Where(session.HasRace)
            .ToList();
        var activePraetorianIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Praetorian)
            .Where(session.HasRace)
            .ToList();
        var activePrinceIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Prince)
            .Where(session.HasRace)
            .ToList();
        var activeQueenIds = session.Lineages.GetPlayableIdsByCaste(HiveCaste.Queen)
            .Where(session.HasRace)
            .ToList();

        int shoeSlotEdits = 0;

        int UnlockCasteShoes(IReadOnlyList<string> raceIds)
        {
            int count = 0;
            foreach (string raceId in raceIds)
            {
                if (ReadEffectiveBool(session, raceId, "no shoes", false))
                {
                    session.GetOrEdit(raceId).Bools["no shoes"] = false;
                    count++;
                }
            }

            return count;
        }

        if (hasWorkerShoeUnlock)
            shoeSlotEdits += UnlockCasteShoes(activeWorkerIds);
        if (hasSoldierShoeUnlock)
            shoeSlotEdits += UnlockCasteShoes(activeSoldierIds);
        if (hasPraetorianShoeUnlock)
            shoeSlotEdits += UnlockCasteShoes(activePraetorianIds);
        if (hasPrinceShoeUnlock)
            shoeSlotEdits += UnlockCasteShoes(activePrinceIds);
        if (hasQueenShoeUnlock)
            shoeSlotEdits += UnlockCasteShoes(activeQueenIds);

        int bootWhitelistEdits = 0;
        int queenBaseBootExcludeEdits = 0;
        foreach (var armour in session.Data
                     .OfType(FcsRecordType.Armour)
                     .OrderBy(static r => r.StringId, StringComparer.Ordinal))
        {
            if (CompatEditSession.IsPhantomStub(armour) || armour.GetInt("slot", -1) != BootsArmourSlot)
                continue;

            var effectiveAllow = BuildEffectiveReferenceSet(session, armour, "races");
            if (effectiveAllow.Count == 0)
            {
                // When Queens are unlocked by an all-base-caste Hiver boot mod that explicitly excluded all 3 vanilla
                // Western Hivers from a vanilla base-game boot without listing 57335-Newwworld.mod, mirror that
                // explicit upstream base-file exclusion onto active Queens (never blocking Queen-only shoe mods or
                // touching third-party boots).
                if (hasAllBaseCasteShoeUnlocks && IsBaseFileDefined(armour))
                {
                    var effectiveExclude = BuildEffectiveReferenceSet(session, armour, "races exclude");
                    if (effectiveExclude.Count > 0 && VanillaWesternHiverIds.All(effectiveExclude.Contains))
                    {
                        foreach (string queenId in activeQueenIds)
                        {
                            if (!effectiveExclude.Contains(queenId)
                                && session.TryAppendReference(armour.StringId, "races exclude", queenId))
                            {
                                queenBaseBootExcludeEdits++;
                            }
                        }
                    }
                }

                continue;
            }

            bool allowsWorkers = VanillaWorkerIds.Any(effectiveAllow.Contains);
            bool allowsSoldiers = VanillaSoldierIds.Any(effectiveAllow.Contains);
            bool allowsPraetorians = allowsSoldiers || HivesExpandedPraetorianIds.Any(effectiveAllow.Contains);
            bool allowsPrinces = VanillaPrinceIds.Any(effectiveAllow.Contains);
            bool allowsQueens = (allowsWorkers && allowsSoldiers && allowsPrinces)
                || NativeAndCompetingQueenIds.Any(effectiveAllow.Contains);

            if (!allowsWorkers && !allowsSoldiers && !allowsPraetorians && !allowsPrinces && !allowsQueens)
                continue;

            int AppendCasteAllow(IReadOnlyList<string> targetIds)
            {
                int added = 0;
                foreach (string targetId in targetIds)
                {
                    if (!effectiveAllow.Contains(targetId)
                        && session.TryAppendReference(armour.StringId, "races", targetId))
                    {
                        effectiveAllow.Add(targetId);
                        added++;
                    }
                }

                return added;
            }

            if (allowsWorkers)
                bootWhitelistEdits += AppendCasteAllow(activeWorkerIds);
            if (allowsSoldiers)
                bootWhitelistEdits += AppendCasteAllow(activeSoldierIds);
            if (allowsPraetorians)
                bootWhitelistEdits += AppendCasteAllow(activePraetorianIds);
            if (allowsPrinces)
                bootWhitelistEdits += AppendCasteAllow(activePrinceIds);
            if (allowsQueens)
                bootWhitelistEdits += AppendCasteAllow(activeQueenIds);
        }

        if (shoeSlotEdits > 0 || bootWhitelistEdits > 0 || queenBaseBootExcludeEdits > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat HiverFootwearRules: shoeSlotEdits={shoeSlotEdits} (W={hasWorkerShoeUnlock}, S={hasSoldierShoeUnlock}, Prae={hasPraetorianShoeUnlock}, Pr={hasPrinceShoeUnlock}, Q={hasQueenShoeUnlock}), bootWhitelistEdits={bootWhitelistEdits}, queenBaseBootExcludeEdits={queenBaseBootExcludeEdits}"));
        }

        return shoeSlotEdits + bootWhitelistEdits + queenBaseBootExcludeEdits;
    }

    static bool IsBaseFileDefined(GameRecord record) =>
        !string.IsNullOrEmpty(record.DefinedBy)
        && LoadOrder.BaseFiles.Any(baseFile => string.Equals(baseFile, record.DefinedBy, StringComparison.OrdinalIgnoreCase));

    static bool HasVanillaCasteShoeUnlock(CompatEditSession session, IReadOnlyList<string> casteRaceIds)
    {
        foreach (string raceId in casteRaceIds)
        {
            if (session.Data.Find(raceId) is not { Type: FcsRecordType.Race } merged
                || !CompatEditSession.IsRealRecord(merged))
            {
                continue;
            }

            bool isBaselineNoShoes = session.BaseGameData?.Find(raceId) is { Type: FcsRecordType.Race } baseline
                ? baseline.GetBool("no shoes", true)
                : true;
            if (isBaselineNoShoes && !ReadEffectiveBool(session, raceId, "no shoes", true))
                return true;
        }

        return false;
    }

    static bool IsArmourDefinedByQueensSourceMod(CompatEditSession session, GameRecord armour, string queenRaceId)
    {
        string realMod = CompatEditSession.ResolveRealSourceModFile(armour, "");
        if (string.IsNullOrEmpty(realMod))
            return false;

        // Case-sensitive comparison so Ashen_HIve.mod (Ashen Hive) and Ashen_Hive.mod (Visceral Hive) never collide.
        return session.Lineages.TryGetSourceModForClone(queenRaceId, out string? sourceMod)
            && string.Equals(realMod, sourceMod, StringComparison.Ordinal);
    }

    static bool ShouldSkipExternalModExclusion(
        CompatEditSession session,
        GameRecord armour,
        HashSet<string> effectiveExclude,
        string candidateRaceId)
    {
        if (!session.Lineages.TryGetSourceModForClone(candidateRaceId, out string? sourceMod))
            return false;

        bool sourceModDefinedItem = string.Equals(armour.DefinedBy, sourceMod, StringComparison.Ordinal);
        bool sourceModTouchedItem = sourceModDefinedItem
            || armour.ModifiedBy.Any(m => string.Equals(m, sourceMod, StringComparison.Ordinal));
        if (!sourceModTouchedItem)
            return false;

        HiveCaste? casteFilter = sourceModDefinedItem
            ? null
            : session.Lineages.TryGetPlayableCaste(candidateRaceId, out var candidateCaste)
                ? candidateCaste
                : null;

        var sourceRacesFromMod = session.Lineages.GetSourceRacesForMod(sourceMod, casteFilter);
        if (sourceRacesFromMod.Count == 0)
            return false;

        foreach (string existingId in effectiveExclude)
        {
            if (sourceRacesFromMod.Contains(existingId))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="data"/> contains the <c>Hiver Exoskeleton</c> / <c>Hiver Shell</c>
    /// natural armour records attached to <c>57335-Newwworld.mod</c> (shared by <c>Just a Hiver Mod</c>
    /// and <c>Ultimate Hive Mod</c>).
    /// </summary>
    public static bool HasQueenNaturalArmourSource(GameDatabase data)
    {
        if (data.Find(HiverRaceRegistry.VanillaHiveQueenId) is not { Type: FcsRecordType.Race } queen)
            return false;

        return queen.GetReferences("natural armour").Any(r =>
            (string.Equals(r.TargetStringId, HiverExoskeletonId, StringComparison.Ordinal)
                || string.Equals(r.TargetStringId, HiverShellId, StringComparison.Ordinal))
            && data.Find(r.TargetStringId) is { Type: FcsRecordType.Armour } armour
            && CompatEditSession.IsRealRecord(armour));
    }

    /// <summary>
    /// Propagates <c>Hiver Exoskeleton</c> and <c>Hiver Shell</c> natural armour from <c>57335-Newwworld.mod</c>
    /// onto all active playable Queens (Western <c>33</c>, Southern <c>37</c>, Deadhive <c>41</c>, and all
    /// loaded &amp; enabled external Queens) when <see cref="HiveSettings.ApplyHiverQueenNaturalArmour"/> is On
    /// (default). Idempotent across JHM &amp; UHM.
    /// </summary>
    public static int ApplyQueenNaturalArmourIfEnabled(CompatEditSession session, bool? applyOverride = null)
    {
        if (!HasQueenNaturalArmourSource(session.Data))
            return 0;

        bool apply = applyOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyHiverQueenNaturalArmour),
            defaultValue: true);

        if (!apply)
            return 0;

        if (session.Data.Find(HiverRaceRegistry.VanillaHiveQueenId) is not { } queenSource)
            return 0;
        var sourceIds = queenSource.GetReferences("natural armour")
            .Select(static r => r.TargetStringId)
            .Where(id => (string.Equals(id, HiverExoskeletonId, StringComparison.Ordinal)
                    || string.Equals(id, HiverShellId, StringComparison.Ordinal))
                && session.Data.Find(id) is { Type: FcsRecordType.Armour } armour
                && CompatEditSession.IsRealRecord(armour))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToList();

        if (sourceIds.Count == 0)
            return 0;

        int updated = 0;
        foreach (string queenId in session.Lineages.GetPlayableIdsByCaste(HiveCaste.Queen))
        {
            if (!session.HasRace(queenId))
                continue;

            bool changed = false;
            foreach (string armourId in sourceIds)
            {
                if (session.TryAppendReference(queenId, "natural armour", armourId))
                    changed = true;
            }

            if (changed)
                updated++;
        }

        return updated;
    }

    /// <summary>
    /// Appends <paramref name="kind"/> to <c>weather immunity*</c> on <paramref name="raceId"/> at the
    /// first free contiguous slot without overwriting existing immunities. Idempotent.
    /// </summary>
    public static bool AppendWeatherImmunity(CompatEditSession session, string raceId, WeatherAffecting kind)
    {
        if (kind == WeatherAffecting.None || !session.HasRace(raceId))
            return false;

        var existing = ReadEffectiveWeatherImmunities(session, raceId, out int slotCount);
        if (existing.Contains(kind))
            return false;

        var edit = session.GetOrEdit(raceId);
        // Reuse the first zeroed slot if one exists; otherwise append at slotCount.
        int targetSlot = slotCount;
        for (int i = 0; i < slotCount; i++)
        {
            if (ReadEffectiveInt(session, raceId, FormattableString.Invariant($"weather immunity{i}"), 0) == 0)
            {
                targetSlot = i;
                break;
            }
        }

        edit.Ints[FormattableString.Invariant($"weather immunity{targetSlot}")] = (int)kind;
        return true;
    }

    /// <summary>
    /// Removes <paramref name="kind"/> from <c>weather immunity*</c> on <paramref name="raceId"/>,
    /// compacting remaining immunities into contiguous slots and zeroing trailing slots so
    /// <c>ArmourData.NumberedKinds</c> skips them cleanly.
    /// </summary>
    public static bool RemoveWeatherImmunity(CompatEditSession session, string raceId, WeatherAffecting kind)
    {
        if (kind == WeatherAffecting.None || !session.HasRace(raceId))
            return false;

        var existing = ReadEffectiveWeatherImmunities(session, raceId, out int slotCount);
        if (!existing.Remove(kind))
            return false;

        var edit = session.GetOrEdit(raceId);
        for (int i = 0; i < slotCount; i++)
            edit.Ints[FormattableString.Invariant($"weather immunity{i}")] = i < existing.Count ? (int)existing[i] : 0;

        return true;
    }

    internal static bool ReadEffectiveBool(CompatEditSession session, string raceId, string key, bool fallback)
    {
        if (session.AddedRecords.TryGetValue(raceId, out var added)
            && added.Bools.TryGetValue(key, out bool addedValue))
        {
            return addedValue;
        }

        if (session.PendingEdits.TryGetValue(raceId, out var pending)
            && pending.Bools.TryGetValue(key, out bool pendingValue))
        {
            return pendingValue;
        }

        return session.Data.Find(raceId)?.GetBool(key, fallback) ?? fallback;
    }

    /// <summary>Attaches <paramref name="weaponId"/> to both <c>fists lv1</c> and <c>fists lv100</c> on <paramref name="raceId"/>.</summary>
    public static bool SetFistsWeapon(CompatEditSession session, string raceId, string weaponId)
    {
        if (!session.HasRace(raceId))
            return false;

        bool changed = false;
        if (session.TryAppendReference(raceId, "fists lv1", weaponId))
            changed = true;
        if (session.TryAppendReference(raceId, "fists lv100", weaponId))
            changed = true;
        return changed;
    }

    /// <summary>Removes <paramref name="weaponId"/> from both <c>fists lv1</c> and <c>fists lv100</c> on <paramref name="raceId"/>.</summary>
    public static bool RemoveFistsWeapon(CompatEditSession session, string raceId, string weaponId)
    {
        if (!session.HasRace(raceId))
            return false;

        bool changed = false;
        if (session.TryRemoveReference(raceId, "fists lv1", weaponId))
            changed = true;
        if (session.TryRemoveReference(raceId, "fists lv100", weaponId))
            changed = true;
        return changed;
    }

    /// <summary>
    /// Merges <c>combat anatomy</c> entries (hit weight <c>Value0</c> and base HP <c>Value1</c>) from
    /// <paramref name="sourceRace"/> onto <paramref name="targetRaceId"/>, updating matching body parts
    /// while preserving any untouched body parts.
    /// </summary>
    public static bool MergeAnatomyFrom(CompatEditSession session, string targetRaceId, GameRecord sourceRace)
    {
        var sourceAnatomy = sourceRace.GetReferences("combat anatomy");
        if (sourceAnatomy.Count == 0 || !session.HasRace(targetRaceId))
            return false;

        // Read-only pre-check: avoid queuing an empty dirty GetOrEdit when anatomy already matches.
        if (!NeedsAnatomyMerge(session, targetRaceId, sourceAnatomy))
            return false;

        var edit = session.GetOrEdit(targetRaceId);
        if (!TryGetMutableAnatomy(session, targetRaceId, edit, out var targetAnatomy))
            return false;

        bool changed = false;
        foreach (var src in sourceAnatomy)
        {
            int idx = targetAnatomy.FindIndex(entry =>
                string.Equals(entry.TargetStringId, src.TargetStringId, StringComparison.Ordinal));
            if (idx >= 0)
            {
                var cur = targetAnatomy[idx];
                if (cur.Value0 != src.Values.Value0 || cur.Value1 != src.Values.Value1 || cur.Value2 != src.Values.Value2)
                {
                    targetAnatomy[idx] = new FcsReference(src.TargetStringId, src.Values.Value0, src.Values.Value1, src.Values.Value2);
                    changed = true;
                }
            }
            else
            {
                targetAnatomy.Add(new FcsReference(src.TargetStringId, src.Values.Value0, src.Values.Value1, src.Values.Value2));
                changed = true;
            }
        }

        return changed;
    }

    static bool NeedsAnatomyMerge(
        CompatEditSession session,
        string targetRaceId,
        IReadOnlyList<GameReference> sourceAnatomy)
    {
        if (session.PendingEdits.TryGetValue(targetRaceId, out var pending)
            && pending.References.TryGetValue("combat anatomy", out var pendingAnatomy))
        {
            foreach (var src in sourceAnatomy)
            {
                int idx = pendingAnatomy.FindIndex(e => string.Equals(e.TargetStringId, src.TargetStringId, StringComparison.Ordinal));
                if (idx < 0)
                    return true;
                var cur = pendingAnatomy[idx];
                if (cur.Value0 != src.Values.Value0 || cur.Value1 != src.Values.Value1 || cur.Value2 != src.Values.Value2)
                    return true;
            }

            return false;
        }

        if (session.Data.Find(targetRaceId) is not { Type: FcsRecordType.Race } existing)
            return false;

        var existingAnatomy = existing.GetReferences("combat anatomy");
        foreach (var src in sourceAnatomy)
        {
            bool found = false;
            foreach (var cur in existingAnatomy)
            {
                if (!string.Equals(cur.TargetStringId, src.TargetStringId, StringComparison.Ordinal))
                    continue;
                found = true;
                if (cur.Values.Value0 != src.Values.Value0
                    || cur.Values.Value1 != src.Values.Value1
                    || cur.Values.Value2 != src.Values.Value2)
                {
                    return true;
                }

                break;
            }

            if (!found)
                return true;
        }

        return false;
    }

    /// <summary>Reads effective non-zero <see cref="WeatherAffecting"/> entries on <paramref name="raceId"/>.</summary>
    public static List<WeatherAffecting> ReadEffectiveWeatherImmunities(CompatEditSession session, string raceId, out int slotCount)
    {
        var result = new List<WeatherAffecting>();
        slotCount = 0;
        for (int i = 0; i < 16; i++)
        {
            string key = FormattableString.Invariant($"weather immunity{i}");
            if (!TryReadEffectiveInt(session, raceId, key, out int value))
                break;

            slotCount = i + 1;
            var kind = (WeatherAffecting)value;
            if (kind != WeatherAffecting.None && !result.Contains(kind))
                result.Add(kind);
        }

        return result;
    }

    static bool TryReadEffectiveInt(CompatEditSession session, string raceId, string key, out int value)
    {
        if (session.AddedRecords.TryGetValue(raceId, out var added))
            return added.Ints.TryGetValue(key, out value);

        if (session.PendingEdits.TryGetValue(raceId, out var pending) && pending.Ints.TryGetValue(key, out value))
            return true;

        if (session.Data.Find(raceId) is { } merged && merged.Ints.TryGetValue(key, out value))
            return true;

        value = 0;
        return false;
    }

    internal static int ReadEffectiveInt(CompatEditSession session, string raceId, string key, int fallback) =>
        TryReadEffectiveInt(session, raceId, key, out int value) ? value : fallback;

    internal static bool TryGetMutableAnatomy(
        CompatEditSession session,
        string raceId,
        FcsRecord record,
        out List<FcsReference> anatomy)
    {
        if (record.References.TryGetValue("combat anatomy", out var existing))
        {
            anatomy = existing;
            return true;
        }

        if (session.Data.Find(raceId) is { Type: FcsRecordType.Race } merged)
        {
            var refs = merged.GetReferences("combat anatomy");
            if (refs.Count > 0)
            {
                anatomy = [.. refs.Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))];
                record.References["combat anatomy"] = anatomy;
                return true;
            }
        }

        anatomy = [];
        return false;
    }

    /// <summary>
    /// Restores a float attribute on <paramref name="raceId"/> back to its clean <see cref="CompatEditSession.BaseGameData"/>
    /// value when the merged record diverges from base game. Returns <c>true</c> if changed.
    /// </summary>
    public static bool RestoreFloatFromBase(CompatEditSession session, string raceId, string field)
    {
        if (session.BaseGameData?.Find(raceId) is not { Type: FcsRecordType.Race } baseRecord
            || !baseRecord.Floats.TryGetValue(field, out float baseValue)
            || !session.HasRace(raceId))
        {
            return false;
        }

        float currentValue = ReadEffectiveFloat(session, raceId, field, baseValue);
        if (MathF.Abs(currentValue - baseValue) <= 0.0001f)
            return false;

        session.GetOrEdit(raceId).Floats[field] = baseValue;
        return true;
    }

    /// <summary>
    /// Restores an integer attribute on <paramref name="raceId"/> back to its clean <see cref="CompatEditSession.BaseGameData"/>
    /// value when the merged record diverges from base game. Returns <c>true</c> if changed.
    /// </summary>
    public static bool RestoreIntFromBase(CompatEditSession session, string raceId, string field)
    {
        if (session.BaseGameData?.Find(raceId) is not { Type: FcsRecordType.Race } baseRecord
            || !baseRecord.Ints.TryGetValue(field, out int baseValue)
            || !session.HasRace(raceId))
        {
            return false;
        }

        int currentValue = ReadEffectiveInt(session, raceId, field, baseValue);
        if (currentValue == baseValue)
            return false;

        session.GetOrEdit(raceId).Ints[field] = baseValue;
        return true;
    }

    /// <summary>
    /// Restores <c>stats good0..9</c> and <c>stats bad0..9</c> on <paramref name="raceId"/> back to clean
    /// <see cref="CompatEditSession.BaseGameData"/> values.
    /// </summary>
    public static bool RestoreStatBonusListsFromBase(CompatEditSession session, string raceId)
    {
        if (session.BaseGameData?.Find(raceId) is not { Type: FcsRecordType.Race } baseRecord
            || !session.HasRace(raceId))
        {
            return false;
        }

        bool isChanged = false;
        foreach (string prefix in new[] { "stats good", "stats bad" })
        {
            for (int index = 0; index < 10; index++)
            {
                string key = FormattableString.Invariant($"{prefix}{index}");
                bool hasBase = baseRecord.Ints.TryGetValue(key, out int baseValue);
                int targetValue = hasBase ? baseValue : 0;
                if (!TryReadEffectiveInt(session, raceId, key, out int currentValue))
                {
                    if (!hasBase)
                        continue;
                    currentValue = int.MinValue;
                }

                if (currentValue != targetValue)
                {
                    session.GetOrEdit(raceId).Ints[key] = targetValue;
                    isChanged = true;
                }
            }
        }

        return isChanged;
    }

    /// <summary>
    /// Restores <c>combat anatomy</c> hitpoint/weight values on <paramref name="raceId"/> back to clean
    /// <see cref="CompatEditSession.BaseGameData"/> entries when any body part diverges.
    /// </summary>
    public static bool RestoreAnatomyFromBase(CompatEditSession session, string raceId)
    {
        if (session.BaseGameData?.Find(raceId) is not { Type: FcsRecordType.Race } baseRecord
            || !session.HasRace(raceId))
        {
            return false;
        }

        var baseParts = baseRecord.GetReferences("combat anatomy");
        if (baseParts.Count == 0)
            return false;

        var baseByPart = baseParts.ToDictionary(static reference => reference.TargetStringId, StringComparer.Ordinal);
        if (!NeedsAnatomyRestore(session, raceId, baseByPart))
            return false;

        var edit = session.GetOrEdit(raceId);
        if (!TryGetMutableAnatomy(session, raceId, edit, out var anatomy) || anatomy.Count == 0)
            return false;

        bool isChanged = false;
        for (int index = 0; index < anatomy.Count; index++)
        {
            var entry = anatomy[index];
            if (!baseByPart.TryGetValue(entry.TargetStringId, out var baseEntry))
                continue;

            if (entry.Value0 == baseEntry.Values.Value0
                && entry.Value1 == baseEntry.Values.Value1
                && entry.Value2 == baseEntry.Values.Value2)
            {
                continue;
            }

            anatomy[index] = new FcsReference(
                entry.TargetStringId,
                baseEntry.Values.Value0,
                baseEntry.Values.Value1,
                baseEntry.Values.Value2);
            isChanged = true;
        }

        return isChanged;
    }

    static bool NeedsAnatomyRestore(
        CompatEditSession session,
        string raceId,
        Dictionary<string, GameReference> baseByPart)
    {
        if (session.PendingEdits.TryGetValue(raceId, out var pending)
            && pending.References.TryGetValue("combat anatomy", out var pendingAnatomy))
        {
            foreach (var entry in pendingAnatomy)
            {
                if (baseByPart.TryGetValue(entry.TargetStringId, out var baseEntry)
                    && (entry.Value0 != baseEntry.Values.Value0
                        || entry.Value1 != baseEntry.Values.Value1
                        || entry.Value2 != baseEntry.Values.Value2))
                {
                    return true;
                }
            }

            return false;
        }

        if (session.Data.Find(raceId) is not { Type: FcsRecordType.Race } existing)
            return false;

        foreach (var entry in existing.GetReferences("combat anatomy"))
        {
            if (baseByPart.TryGetValue(entry.TargetStringId, out var baseEntry)
                && (entry.Values.Value0 != baseEntry.Values.Value0
                    || entry.Values.Value1 != baseEntry.Values.Value1
                    || entry.Values.Value2 != baseEntry.Values.Value2))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Restores <c>body mask male</c> and <c>body mask female</c> on <paramref name="raceId"/> back to clean
    /// <see cref="CompatEditSession.BaseGameData"/> paths when they diverge.
    /// </summary>
    public static bool RestoreBodyMasksFromBase(CompatEditSession session, string raceId)
    {
        if (session.BaseGameData?.Find(raceId) is not { Type: FcsRecordType.Race } baseRecord
            || !session.HasRace(raceId))
        {
            return false;
        }

        bool isChanged = false;
        foreach (string field in new[] { "body mask male", "body mask female" })
        {
            string basePath = baseRecord.GetPath(field);
            string currentPath = ReadEffectiveFilename(session, raceId, field);
            if (!string.Equals(currentPath, basePath, StringComparison.Ordinal))
            {
                session.GetOrEdit(raceId).Filenames[field] = basePath;
                isChanged = true;
            }
        }

        return isChanged;
    }

    static HashSet<string> BuildEffectiveReferenceSet(CompatEditSession session, GameRecord record, string category)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var existing in record.GetReferences(category))
            set.Add(existing.TargetStringId);

        if (session.PendingEdits.TryGetValue(record.StringId, out var pending)
            && pending.References.TryGetValue(category, out var queued))
        {
            foreach (var entry in queued)
            {
                if (entry.IsRemoved)
                    set.Remove(entry.TargetStringId);
                else
                    set.Add(entry.TargetStringId);
            }
        }

        return set;
    }

    /// <summary>
    /// Surgically removes heads from <c>heads male</c> and <c>heads female</c> on <paramref name="raceId"/> whose
    /// <c>HEAD</c> record is defined by <paramref name="modFileName"/> and absent from <see cref="CompatEditSession.BaseGameData"/>,
    /// leaving vanilla heads and unrelated third-party cosmetic mods' heads intact.
    /// </summary>
    public static bool RemoveHeadsDefinedByMod(CompatEditSession session, string raceId, string modFileName)
    {
        if (!session.HasRace(raceId) || session.Data.Find(raceId) is not { Type: FcsRecordType.Race } merged)
            return false;

        var baseRecord = session.BaseGameData?.Find(raceId);
        bool isChanged = false;
        foreach (string category in HeadCategories)
        {
            var baseHeadIds = baseRecord is null
                ? new HashSet<string>(StringComparer.Ordinal)
                : baseRecord.GetReferences(category).Select(static r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);

            var effectiveHeads = BuildEffectiveReferenceSet(session, merged, category);
            foreach (string headId in effectiveHeads.OrderBy(static id => id, StringComparer.Ordinal))
            {
                if (baseHeadIds.Contains(headId))
                    continue;

                if (session.Data.Find(headId) is { } headRecord
                    && string.Equals(CompatEditSession.ResolveRealSourceModFile(headRecord, ""), modFileName, StringComparison.OrdinalIgnoreCase)
                    && session.TryRemoveReference(raceId, category, headId))
                {
                    isChanged = true;
                }
            }
        }

        return isChanged;
    }

    /// <summary>
    /// Removes <paramref name="kind"/> from <paramref name="raceId"/>'s weather immunities only when clean
    /// <see cref="CompatEditSession.BaseGameData"/> did not already grant <paramref name="kind"/>.
    /// </summary>
    public static bool RestoreWeatherImmunityFromBase(CompatEditSession session, string raceId, WeatherAffecting kind)
    {
        if (session.BaseGameData?.Find(raceId) is { Type: FcsRecordType.Race } baseRecord)
        {
            for (int index = 0; baseRecord.Ints.TryGetValue(FormattableString.Invariant($"weather immunity{index}"), out int value); index++)
            {
                if ((WeatherAffecting)value == kind)
                    return false;
            }
        }

        return RemoveWeatherImmunity(session, raceId, kind);
    }

    static float ReadEffectiveFloat(CompatEditSession session, string raceId, string key, float fallback)
    {
        if (session.AddedRecords.TryGetValue(raceId, out var added) && added.Floats.TryGetValue(key, out float addedValue))
            return addedValue;

        if (session.PendingEdits.TryGetValue(raceId, out var pending) && pending.Floats.TryGetValue(key, out float pendingValue))
            return pendingValue;

        if (session.Data.Find(raceId) is { } merged && merged.Floats.TryGetValue(key, out float mergedValue))
            return mergedValue;

        return fallback;
    }

    static string ReadEffectiveFilename(CompatEditSession session, string raceId, string key)
    {
        if (session.AddedRecords.TryGetValue(raceId, out var added) && added.Filenames.TryGetValue(key, out string? addedValue))
            return addedValue ?? "";

        if (session.PendingEdits.TryGetValue(raceId, out var pending) && pending.Filenames.TryGetValue(key, out string? pendingValue))
            return pendingValue ?? "";

        return session.Data.Find(raceId)?.GetPath(key) ?? "";
    }
}
