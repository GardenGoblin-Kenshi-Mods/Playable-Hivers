using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Exercises Playable Hivers' dynamic deduplication and bidirectional fallback across every pair/group of
/// overlapping or redundant compatibility mods (Hives Expanded &lt;-&gt; UWE Praetorians, Northern Hive 3-way
/// Standalone / UWE / UHM &amp; Praetorian patch chain, Pearl Hive Praetorian &lt;-&gt; UHM Executor, Hive Queen
/// natural armour JHM &lt;-&gt; UHM, Deadhive/Praetorian shirt unlocks, Human Teeth diet Unlocked Subraces &lt;-&gt; UWE,
/// 5-way race unlockers, and Dark Hive Hives Expanded armor compatibility).
/// </summary>
[Collection("HarmonyTests")]
public sealed class DuplicateAndFallbackProviderTests
{
    const string NorthernStandaloneGroupId = "10-Northern Hive Race.mod";
    const string NorthernStandaloneWorkerId = "11-Northern Hive Race.mod";
    const string NorthernStandaloneSoldierId = "12-Northern Hive Race.mod";
    const string NorthernStandaloneQueenId = "13-Northern Hive Race.mod";
    const string NorthernStandalonePrinceId = "14-Northern Hive Race.mod";
    const string NorthernPraetorianPatchRaceId = "10-Northern Hive Race Praetorian.mod";

    const string NorthernUweGroupId = "5007825-Universal Wasteland Expansion.mod";
    const string NorthernUweWorkerId = "1531909-Northern Hivers.mod";
    const string NorthernUweSoldierId = "1531906-Northern Hivers.mod";
    const string NorthernUwePrinceId = "1531900-Northern Hivers.mod";
    const string NorthernUweQueenId = "2759081-Hiver Expansion.mod";
    const string NorthernUwePraetorianId = "5032401-Universal Wasteland Expansion.mod";

    const string NorthernUhmGroupId = "23-Ultimate Hive Mod.mod";
    const string NorthernUhmWorkerId = "13-Ultimate Hive Mod.mod";
    const string NorthernUhmSoldierId = "20-Ultimate Hive Mod.mod";
    const string NorthernUhmPrinceId = "21-Ultimate Hive Mod.mod";
    const string NorthernUhmTitanId = "22-Ultimate Hive Mod.mod";

    const string PearlGroupId = "5007288-Pearl Hive.mod";
    const string PearlWorkerId = "5007282-Pearl Hive.mod";
    const string PearlSoldierId = "5007286-Pearl Hive.mod";
    const string PearlPrinceId = "5007287-Pearl Hive.mod";
    const string PearlPraetorianSourceId = "10-Pearl Hive Praetorian.mod";

    const string DarkGroupId = "5007277-Dark Hive.mod";
    const string DarkWorkerId = "5007275-Dark Hive.mod";
    const string DarkSoldierId = "5007284-Dark Hive.mod";
    const string DarkPrinceId = "5007271-Dark Hive.mod";
    const string DarkQueenId = "5007287-Dark Hive.mod";
    const string DarkPraetorianId = "5007285-Dark Hive.mod";

    // ==================== 1. Hives Expanded <-> UWE Praetorians ====================

    [Theory]
    [InlineData("Both_HeFirst", true, true, false)]
    [InlineData("Both_UweFirst", true, true, true)]
    [InlineData("HivesExpandedOnly_Fallback", true, false, false)]
    [InlineData("UweOnly_Fallback", false, true, false)]
    public void HivesExpandedAndUwePraetoriansDeduplicateWhenBothPresentAndFallbackToEitherWhenOtherAbsent(
        string scenario,
        bool includeHivesExpanded,
        bool includeUwe,
        bool uweBeforeHe)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
        };

        if (includeHivesExpanded && includeUwe)
        {
            if (uweBeforeHe)
            {
                mods.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians()));
                mods.Add((HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()));
            }
            else
            {
                mods.Add((HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()));
                mods.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians()));
            }
        }
        else if (includeHivesExpanded)
        {
            mods.Add((HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()));
        }
        else if (includeUwe)
        {
            mods.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians()));
        }

        var db = harness.Load([.. mods]);
        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(result.Errors);
        Assert.True(HivesExpanded.IsPresent(db));
        Assert.DoesNotContain(result.Logs, l => l.Contains("duplicate creation race name", StringComparison.Ordinal));

        // All 3 direct Hives Expanded Praetorians and birth-spawn characters (71-73) exist in every configuration.
        foreach (string praeId in new[]
        {
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
        })
        {
            var prae = db.Find(praeId);
            Assert.NotNull(prae);
            Assert.True(prae.GetBool("playable"));
            if (includeUwe)
                Assert.Equal(2, prae.GetInt("extra attack slots"));
        }

        Assert.NotNull(db.Find(HivesExpanded.WesternPraetorianSpawnCharId));
        Assert.NotNull(db.Find(HivesExpanded.SouthernPraetorianSpawnCharId));
        Assert.NotNull(db.Find(HivesExpanded.DeadhivePraetorianSpawnCharId));

        // Exactly one Western, one Southern, and one Deadhive group with zero duplicate Praetorians.
        var groups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        AssertSingleCreationRace(groups, CompatTestHarness.WesternHiveGroupId, HiverRaceRegistry.WesternPraetorianId);
        AssertSingleCreationRace(groups, CompatTestHarness.SouthernHiveGroupId, HiverRaceRegistry.SouthernPraetorianId);
        AssertSingleCreationRace(groups, CompatTestHarness.DeadhiveGroupId, HiverRaceRegistry.DeadhivePraetorianId);

        // Zero duplicate force-race entries on Hive Exile starts.
        var exileStart = db.Find(CompatTestHarness.HiveExileStartId)!;
        Assert.Equal(1, CountReferences(exileStart, "force race", HiverRaceRegistry.WesternPraetorianId));
        Assert.Equal(1, CountReferences(exileStart, "force race", HiverRaceRegistry.SouthernPraetorianId));
        Assert.Equal(1, CountReferences(exileStart, "force race", HiverRaceRegistry.DeadhivePraetorianId));

        // Availability flags report Praetorians cleanly regardless of which provider supplied them.
        var settings = new HiveSettings();
        settings.ApplyAvailability(HiveLineageRegistry.ForDatabase(db), false, false, HivesExpanded.IsPresent(db));
        Assert.True(settings.AnyPraetorianAvailable);
        Assert.True(settings.WesternPraetorianAvailable);
        Assert.True(settings.SouthernPraetorianAvailable);
        Assert.True(settings.DeadhivePraetorianAvailable);
    }

    [Theory]
    [InlineData("WithHivesExpanded", true)]
    [InlineData("WithUweFallback", false)]
    public void PlayablePraetorianUnlockerDeduplicatesAgainstEitherProviderAndPearlAloneDoesNotTriggerPraetorians(
        string scenario,
        bool useHivesExpanded)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var unlocker = new FcsFile { Author = "Unlocker", Description = "1850402269", NextId = 1535120 };
        foreach (string id in new[]
        {
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            unlocker.Records.Add(r);
        }

        var dupDeadGroup = new FcsRecord
        {
            StringId = HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId,
            RecordType = FcsRecordType.RaceGroup,
            Name = "Deadhive",
        };
        dupDeadGroup.References["races"] = [new FcsReference(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, 0, 0, 0)];
        unlocker.Records.Add(dupDeadGroup);

        var provider = useHivesExpanded
            ? (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod())
            : (UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians());

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            provider,
            (IncompatibleModDetector.PlayableHivePraetorianUnlockerModFile, unlocker));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);
        Assert.DoesNotContain(result.Logs, l => l.Contains("duplicate creation race name", StringComparison.Ordinal));

        var groups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        Assert.DoesNotContain(groups, g => g.Group.StringId == HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId);
        AssertSingleCreationRace(groups, CompatTestHarness.WesternHiveGroupId, HiverRaceRegistry.WesternPraetorianId);
        AssertSingleCreationRace(groups, CompatTestHarness.SouthernHiveGroupId, HiverRaceRegistry.SouthernPraetorianId);
        AssertSingleCreationRace(groups, CompatTestHarness.DeadhiveGroupId, HiverRaceRegistry.DeadhivePraetorianId);

        // Negative guard: Pearl Hive.mod alone carrying an embedded 1535109 record without HE/UWE header must NOT activate Praetorians.
        using var pearlHarness = new CompatTestHarness();
        var pearl = BuildPearlHiveMod();
        var stalePrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Stale Embedded Praetorian", playable: false, hungerRate: 3f, speedMin: 60, speedMax: 100);
        pearl.Records.Add(stalePrae);

        var pearlDb = pearlHarness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearl));
        CompatTestHarness.RunDataPhase(pearlDb);

        Assert.False(HivesExpanded.IsPresent(pearlDb));
        var pearlLineages = HiveLineageRegistry.ForDatabase(pearlDb);
        Assert.False(pearlLineages.HasPraetorian(HiveId.Western));
        Assert.False(pearlLineages.HasPraetorian(HiveId.Southern));
        Assert.False(pearlLineages.HasPraetorian(HiveId.Deadhive));
        Assert.Null(pearlDb.Find(HivesExpanded.WesternPraetorianSpawnCharId));
        Assert.False(pearlDb.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("playable"));
    }

    // ==================== 2. Northern Hive 3-Way Provider & Praetorian Patch Fallback ====================

    [Theory]
    [InlineData("AllThree_StandaloneFirst", true, true, true, true, false, NorthernStandaloneGroupId, "Standalone", true, "StandalonePatch")]
    [InlineData("AllThree_ReverseLoadOrder", true, true, true, true, true, NorthernStandaloneGroupId, "Standalone", true, "StandalonePatch")]
    [InlineData("StandaloneWithPraetorianPatchOnly", true, true, false, false, false, NorthernStandaloneGroupId, "Standalone", true, "StandalonePatch")]
    [InlineData("UweOnly_FullFallback", false, false, true, false, false, NorthernUweGroupId, "UWE", true, "UWE")]
    [InlineData("UhmOnly_FullFallback", false, false, false, true, false, NorthernUhmGroupId, "UHM", false, "UHM")]
    [InlineData("UweAndUhm_NoStandalone_UweWins", false, false, true, true, false, NorthernUweGroupId, "UWE", true, "UWE")]
    [InlineData("StandaloneWithoutPatch_PlusUwe_PraetorianFallsBackToUwe", true, false, true, false, false, NorthernStandaloneGroupId, "Standalone", true, "UWE")]
    [InlineData("StandaloneWithoutPatch_PlusUhm_PraetorianFallsBackToUhmTitan", true, false, false, true, false, NorthernStandaloneGroupId, "Standalone", true, "UHM")]
    [InlineData("UwePlusStandalonePraetorianPatch_NoStandaloneBase_PatchOverridesUwePrae", false, true, true, false, false, NorthernUweGroupId, "UWE", true, "StandalonePatch")]
    public void NorthernHiveThreeWayProvidersDeduplicateAllThreeAndFallbackDynamicallyAcrossEveryCombination(
        string scenario,
        bool includeStandaloneBase,
        bool includeStandalonePraetorianPatch,
        bool includeUwe,
        bool includeUhm,
        bool reverseOrder,
        string expectedGroupId,
        string expectedWorkerOrigin,
        bool expectQueen,
        string expectedPraetorianOrigin)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
        };

        var externalMods = new List<(string, FcsFile)>();
        if (includeStandaloneBase)
            externalMods.Add(("Northern Hive Race.mod", BuildNorthernStandaloneMod()));
        if (includeStandalonePraetorianPatch)
            externalMods.Add(("Northern Hive Race Praetorian.mod", BuildNorthernPraetorianPatchMod()));
        if (includeUwe)
            externalMods.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithNorthernHive()));
        if (includeUhm)
            externalMods.Add((UltimateHiveModCompat.ModFileName, BuildUhmWithNorthernHive()));

        if (reverseOrder)
            externalMods.Reverse();

        mods.AddRange(externalMods);

        var db = harness.Load([.. mods]);
        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(result.Errors);
        Assert.DoesNotContain(result.Logs, l => l.Contains("duplicate creation race name", StringComparison.Ordinal));

        string expectedWorkerId = expectedWorkerOrigin switch
        {
            "Standalone" => NorthernStandaloneWorkerId,
            "UWE" => NorthernUweWorkerId,
            "UHM" => NorthernUhmWorkerId,
            _ => throw new InvalidOperationException(expectedWorkerOrigin),
        };
        string expectedSoldierId = expectedWorkerOrigin switch
        {
            "Standalone" => NorthernStandaloneSoldierId,
            "UWE" => NorthernUweSoldierId,
            "UHM" => NorthernUhmSoldierId,
            _ => throw new InvalidOperationException(expectedWorkerOrigin),
        };
        string expectedPrinceId = expectedWorkerOrigin switch
        {
            "Standalone" => NorthernStandalonePrinceId,
            "UWE" => NorthernUwePrinceId,
            "UHM" => NorthernUhmPrinceId,
            _ => throw new InvalidOperationException(expectedWorkerOrigin),
        };
        string? expectedQueenId = expectQueen
            ? (expectedWorkerOrigin == "Standalone" ? NorthernStandaloneQueenId : NorthernUweQueenId)
            : null;
        string expectedPraetorianId = expectedPraetorianOrigin switch
        {
            "StandalonePatch" => NorthernPraetorianPatchRaceId,
            "UWE" => NorthernUwePraetorianId,
            "UHM" => NorthernUhmTitanId,
            _ => throw new InvalidOperationException(expectedPraetorianOrigin),
        };

        // Verify exact winning provider records directly via lineage snapshot & distinct marker mesh paths.
        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.True(lineages.IsHiveLoaded(HiveId.Northern));
        Assert.True(lineages.HasPraetorian(HiveId.Northern));
        Assert.Equal(expectQueen, lineages.HasQueen(HiveId.Northern));
        Assert.True(lineages.TryGetPlayableCaste(expectedWorkerId, out var workerCaste) && workerCaste == HiveCaste.Worker);
        Assert.True(lineages.TryGetPlayableCaste(expectedSoldierId, out var soldierCaste) && soldierCaste == HiveCaste.Soldier);
        Assert.True(lineages.TryGetPlayableCaste(expectedPrinceId, out var princeCaste) && princeCaste == HiveCaste.Prince);
        if (expectedQueenId is not null)
            Assert.True(lineages.TryGetPlayableCaste(expectedQueenId, out var queenCaste) && queenCaste == HiveCaste.Queen);
        Assert.True(lineages.TryGetPlayableCaste(expectedPraetorianId, out var praeCaste) && praeCaste == HiveCaste.Praetorian);

        var worker = db.Find(expectedWorkerId);
        Assert.NotNull(worker);
        Assert.Contains(expectedWorkerOrigin, worker.GetPath("male mesh"), StringComparison.Ordinal);

        var praetorian = db.Find(expectedPraetorianId);
        Assert.NotNull(praetorian);
        Assert.Contains(expectedPraetorianOrigin, praetorian.GetPath("male mesh"), StringComparison.Ordinal);
        Assert.NotNull(db.Find("129-PlayableHivers.mod")); // Birth spawn char for Northern Praetorian

        // Exactly ONE Northern Hive creation group exists with zero duplicate Northern castes!
        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        var northernGroups = creationGroups
            .Where(g => g.Group.StringId is NorthernStandaloneGroupId or NorthernUweGroupId or NorthernUhmGroupId)
            .ToList();

        var activeGroup = Assert.Single(northernGroups);
        Assert.Equal(expectedGroupId, activeGroup.Group.StringId);

        var raceIds = activeGroup.Races.Select(r => r.StringId).ToList();
        Assert.Equal(raceIds.Count, raceIds.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(expectedWorkerId, raceIds);
        Assert.Contains(expectedSoldierId, raceIds);
        Assert.Contains(expectedPrinceId, raceIds);
        Assert.Contains(expectedPraetorianId, raceIds);
        if (expectedQueenId is not null)
            Assert.Contains(expectedQueenId, raceIds);

        // No losing alternate Northern provider race leaks into character creation.
        var expectedSet = new HashSet<string>(StringComparer.Ordinal) { expectedWorkerId, expectedSoldierId, expectedPrinceId, expectedPraetorianId };
        if (expectedQueenId is not null)
            expectedSet.Add(expectedQueenId);

        foreach (string candidateId in new[]
        {
            NorthernStandaloneWorkerId, NorthernStandaloneSoldierId, NorthernStandalonePrinceId, NorthernStandaloneQueenId, NorthernPraetorianPatchRaceId,
            NorthernUweWorkerId, NorthernUweSoldierId, NorthernUwePrinceId, NorthernUweQueenId, NorthernUwePraetorianId,
            NorthernUhmWorkerId, NorthernUhmSoldierId, NorthernUhmPrinceId, NorthernUhmTitanId,
        })
        {
            if (!expectedSet.Contains(candidateId))
                Assert.DoesNotContain(candidateId, raceIds);
        }
    }

    // ==================== 3. Pearl Hive Praetorian <-> UHM Pearl Hive Executor Fallback ====================

    [Theory]
    [InlineData("Both_PatchFirst", true, true, false)]
    [InlineData("Both_UhmFirst", true, true, true)]
    [InlineData("PraetorianPatchOnly", true, false, false)]
    [InlineData("UhmOnly_ExecutorFallback", false, true, false)]
    public void PearlHiveHeavyCasteDeduplicatesPraetorianOverUhmExecutorAndFallsBackToEitherWhenOtherAbsent(
        string scenario,
        bool includePearlPraetorianPatch,
        bool includeUhm,
        bool uhmBeforePatch)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", BuildPearlHiveMod()),
        };

        var heavyProviders = new List<(string, FcsFile)>();
        if (includePearlPraetorianPatch)
            heavyProviders.Add(("Pearl Hive Praetorian.mod", BuildPearlPraetorianPatchMod()));
        if (includeUhm)
            heavyProviders.Add((UltimateHiveModCompat.ModFileName, BuildUhmWithPearlExecutorUnlock()));
        if (uhmBeforePatch)
            heavyProviders.Reverse();
        mods.AddRange(heavyProviders);

        var db = harness.Load([.. mods]);
        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(result.Errors);
        Assert.DoesNotContain(result.Logs, l => l.Contains("duplicate creation race name", StringComparison.Ordinal));

        var lineages = HiveLineageRegistry.ForDatabase(db);
        var groups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        var pearlGroup = Assert.Single(groups, g => g.Group.StringId == PearlGroupId);
        var pearlRaceIds = pearlGroup.Races.Select(r => r.StringId).ToList();

        if (includePearlPraetorianPatch)
        {
            // Companion Praetorian patch wins directly; UHM's Pearl Hive Executor (5007342) suppressed!
            var prae = db.Find(PearlPraetorianSourceId);
            Assert.NotNull(prae);
            Assert.Contains(PearlPraetorianSourceId, pearlRaceIds);
            Assert.DoesNotContain(HiveLineageRegistry.PearlExecutorRaceId, pearlRaceIds);
            Assert.True(lineages.HasPraetorian(HiveId.Pearl));
            Assert.True(lineages.IsSuppressedRace(HiveLineageRegistry.PearlExecutorRaceId));
            Assert.Equal(4.0f, prae.GetFloat("heal rate"), precision: 2);
            Assert.Equal(0.15f, prae.GetFloat("bleed rate"), precision: 2);
        }
        else
        {
            // Without Pearl Hive Praetorian.mod -> UHM's Pearl Hive Executor (5007342) serves as fallback heavy caste!
            Assert.Null(db.Find(PearlPraetorianSourceId));
            Assert.Contains(HiveLineageRegistry.PearlExecutorRaceId, pearlRaceIds);
            Assert.False(lineages.IsSuppressedRace(HiveLineageRegistry.PearlExecutorRaceId));
            Assert.True(lineages.TryGetPlayableHive(HiveLineageRegistry.PearlExecutorRaceId, out var hive));
            Assert.Equal(HiveId.Pearl, hive);
        }
    }

    // ==================== 4. Hive Queen Natural Armour: JHM <-> UHM Fallback ====================

    [Theory]
    [InlineData("Both_JhmFirst", true, true, false)]
    [InlineData("Both_UhmFirst", true, true, true)]
    [InlineData("JhmOnly_Fallback", true, false, false)]
    [InlineData("UhmOnly_Fallback", false, true, false)]
    public void QueenNaturalArmourDeduplicatesAcrossJhmAndUhmAndFallsBackToEitherProvider(
        string scenario,
        bool includeJhm,
        bool includeUhm,
        bool uhmBeforeJhm)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
        };

        var providers = new List<(string, FcsFile)>();
        if (includeJhm)
            providers.Add((JustAHiverModCompat.ModFileName, BuildJustAHiverMod()));
        if (includeUhm)
            providers.Add((UltimateHiveModCompat.ModFileName, BuildUhmWithQueenNaturalArmourAndSlots()));
        if (uhmBeforeJhm)
            providers.Reverse();
        mods.AddRange(providers);

        var db = harness.Load([.. mods]);
        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(result.Errors);

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var queen = db.Find(queenId)!;
            Assert.Equal(1, CountReferences(queen, "natural armour", CompatRaceMechanics.HiverExoskeletonId));
            Assert.Equal(1, CountReferences(queen, "natural armour", CompatRaceMechanics.HiverShellId));
        }

        var settings = new HiveSettings();
        settings.ApplyAvailability(HiveLineageRegistry.ForDatabase(db), false, false, false);
        Assert.True(settings.ShowQueenNaturalArmour);
    }

    // ==================== 5. Raw Foods (Human Teeth + Fish): Unlocked Subraces <-> UWE <-> Base PH Deduplication ====================

    [Theory]
    [InlineData("BasePhOnly_DefaultOn", false, false, false, true, true)]
    [InlineData("UnlockedSubracesOnly_DefaultOn", true, false, false, true, true)]
    [InlineData("UweOnly_DefaultOn", false, true, false, true, true)]
    [InlineData("Both_UnlockedFirst_DefaultOn", true, true, false, true, true)]
    [InlineData("Both_UweFirst_DefaultOn", true, true, true, true, true)]
    [InlineData("Both_SouthernRawFoodsOff_DeadhiveStaysOn", true, true, false, false, true)]
    [InlineData("Both_DeadhiveRawFoodsOff_SouthernStaysOn", true, true, false, true, false)]
    public void RawFoodsDietDeduplicatesAcrossBasePhUnlockedSubracesAndUweWithPerHiveControl(
        string scenario,
        bool includeUnlocked,
        bool includeUwe,
        bool uweBeforeUnlocked,
        bool southernRawFoods,
        bool deadhiveRawFoods)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
        };

        var providers = new List<(string, FcsFile)>();
        if (includeUnlocked)
            providers.Add(("UnlockedSubraces.mod", CompatTestHarness.BuildUnlockedSubracesMod()));
        if (includeUwe)
            providers.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians()));
        if (uweBeforeUnlocked)
            providers.Reverse();
        mods.AddRange(providers);

        var db = harness.Load([.. mods]);
        using var cleanHarness = new CompatTestHarness();
        var cleanBase = cleanHarness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var result = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(result.Errors);

        // Live per-Hive ConsumeRawFoods via HiverModifierSystem:
        // When On, player Hivers of that Hive get Human Teeth + Grand Fish (when UWE loaded).
        // When Off, Playable Hivers removes only its additive key, preserving pure FCS special food defaults
        // according to load order (Queens have no Human Teeth / Grand Fish in FCS).
        var liveSettings = new HiveSettings
        {
            SouthernConsumeRawFoods = southernRawFoods,
            DeadhiveConsumeRawFoods = deadhiveRawFoods,
        };
        var modifierSystem = new HiverModifierSystem(db, new SettingsBridge(liveSettings));
        using var testWorld = new Harness.MeitouTestWorld(modSystems: [modifierSystem]);

        string[] checkIds =
        [
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
        ];
        var actors = new Dictionary<string, Harness.SpawnedCharacter>(StringComparer.Ordinal);
        for (int i = 0; i < checkIds.Length; i++)
        {
            var actor = testWorld.SpawnPlayer(checkIds[i], new System.Numerics.Vector3(i * 2f, 0f, 0f), race: RaceData.From(db.Find(checkIds[i])!, db));
            actor.Cold.Stats = new Meitou.Simulation.Bodies.CharacterStats();
            actors[checkIds[i]] = actor;
        }

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        Assert.Equal(southernRawFoods, actors[HiverRaceRegistry.SouthernQueenId].Cold.Race!.SpecialFood.Contains(CompatTestHarness.HumanTeethId));
        if (includeUwe)
            Assert.Equal(southernRawFoods, actors[HiverRaceRegistry.SouthernQueenId].Cold.Race!.SpecialFood.Contains(CompatRaceMechanics.GrandFishId));

        Assert.Equal(deadhiveRawFoods, actors[HiverRaceRegistry.DeadhiveQueenId].Cold.Race!.SpecialFood.Contains(CompatTestHarness.HumanTeethId));
        if (includeUwe)
            Assert.Equal(deadhiveRawFoods, actors[HiverRaceRegistry.DeadhiveQueenId].Cold.Race!.SpecialFood.Contains(CompatRaceMechanics.GrandFishId));

        if (southernRawFoods)
        {
            foreach (string southId in new[] { HiverRaceRegistry.SouthernWorkerId, HiverRaceRegistry.SouthernSoldierId, HiverRaceRegistry.SouthernPrinceId })
            {
                Assert.Contains(CompatTestHarness.HumanTeethId, actors[southId].Cold.Race!.SpecialFood);
                if (includeUwe)
                    Assert.Contains(CompatRaceMechanics.GrandFishId, actors[southId].Cold.Race!.SpecialFood);
            }
        }

        if (deadhiveRawFoods)
        {
            foreach (string deadId in new[] { HiverRaceRegistry.DeadhiveWorkerId, HiverRaceRegistry.DeadhiveSoldierId, HiverRaceRegistry.DeadhivePrinceId })
            {
                Assert.Contains(CompatTestHarness.HumanTeethId, actors[deadId].Cold.Race!.SpecialFood);
                if (includeUwe)
                    Assert.Contains(CompatRaceMechanics.GrandFishId, actors[deadId].Cold.Race!.SpecialFood);
            }
        }
    }

    // ==================== 7. 5-Way Overlapping Race Unlockers ====================

    [Theory]
    [InlineData("AllFiveUnlockersLoadedTogether", true, true, true, true, true)]
    [InlineData("PruOnly", true, false, false, false, false)]
    [InlineData("UnlockedSubracesOnly", false, true, false, false, false)]
    [InlineData("PraetorianFixOnly", false, false, true, false, false)]
    [InlineData("UweAndUhmOnly", false, false, false, true, true)]
    public void OverlappingRaceUnlockersDeduplicateToSingleCanonicalRosterAndPreserveNonHiverUnlocks(
        string scenario,
        bool includePru,
        bool includeUnlockedSubraces,
        bool includePraetorianFix,
        bool includeUwe,
        bool includeUhm)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
        };

        if (includePru)
            mods.Add(("pru.mod", CompatTestHarness.BuildPruMod()));
        if (includeUnlockedSubraces)
            mods.Add(("UnlockedSubraces.mod", CompatTestHarness.BuildUnlockedSubracesMod()));
        if (includePraetorianFix)
            mods.Add((PraetorianFixCompat.ModFileName, BuildPraetorianFixMod()));
        if (includeUwe)
            mods.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians()));
        if (includeUhm)
            mods.Add((UltimateHiveModCompat.ModFileName, BuildUhmWithQueenNaturalArmourAndSlots()));

        var db = harness.Load([.. mods]);
        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(result.Errors);
        Assert.DoesNotContain(result.Logs, l => l.Contains("duplicate creation race name", StringComparison.Ordinal));

        var groups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);

        // Exactly one canonical group per built-in Hive; all duplicate Deadhive groups suppressed.
        var western = Assert.Single(groups, g => g.Group.StringId == CompatTestHarness.WesternHiveGroupId);
        var southern = Assert.Single(groups, g => g.Group.StringId == CompatTestHarness.SouthernHiveGroupId);
        var deadhive = Assert.Single(groups, g => g.Group.StringId == CompatTestHarness.DeadhiveGroupId);

        Assert.DoesNotContain(groups, g => g.Group.StringId == PlayableRacesUnlocked.DeadhiveGroupId);
        Assert.DoesNotContain(groups, g => g.Group.StringId == UnlockedSubraces.DeadhiveGroupId);
        Assert.DoesNotContain(groups, g => g.Group.StringId == HiveLineageRegistry.UweDeadhiveGroupId);
        Assert.DoesNotContain(groups, g => g.Group.StringId == HiveLineageRegistry.UhmDeadhiveGroupId);

        // Exact 5 castes per built-in Hive (Worker, Soldier, Prince, Queen, Praetorian) with zero duplicates.
        Assert.Equal(5, western.Races.Count);
        Assert.Equal(5, southern.Races.Count);
        Assert.Equal(5, deadhive.Races.Count);

        // Non-Hiver unlocks remain untouched.
        if (includePru)
        {
            Assert.Contains(groups, g => g.Races.Any(r => r.StringId == CompatTestHarness.VanillaCannibalId));
            Assert.Contains(groups, g => g.Races.Any(r => r.StringId == CompatTestHarness.VanillaFishmanId));
        }

        if (includeUnlockedSubraces)
            Assert.Contains(groups, g => g.Races.Any(r => r.StringId == CompatTestHarness.VanillaSkeletonMk2Id));
    }

    // ==================== 8. Dark Hive + Hives Expanded Armor Compat Patch Redundancy & Fallback ====================

    [Theory]
    [InlineData("HivesExpanded_WithoutCollectionPatch", true, false, false)]
    [InlineData("HivesExpanded_WithRedundantPatch1910886039", true, true, false)]
    [InlineData("UweFallback_WithoutHivesExpandedOrPatch", false, false, true)]
    public void DarkHiveArmorCompatWorksNativelyWithoutCollectionPatchAndDeduplicatesWhenPatchIsPresent(
        string scenario,
        bool includeHivesExpanded,
        bool includeRedundantPatch,
        bool includeUwe)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Dark Hive.mod", BuildDarkHiveMod()),
        };

        if (includeHivesExpanded)
            mods.Add((HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()));
        if (includeUwe)
            mods.Add((UniversalWastelandExpansionCompat.ModFileName, BuildUweWithBundledPraetorians()));
        if (includeRedundantPatch)
            mods.Add((IncompatibleModDetector.DarkHiveHeCompatPatchModFile, BuildDarkHiveRedundantHePatch()));

        var db = harness.Load([.. mods]);
        var result = CompatTestHarness.RunDataPhase(db);

        Assert.Empty(result.Errors);
        if (includeRedundantPatch)
            Assert.Contains(result.Logs, l => l.Contains("1910886039", StringComparison.Ordinal));

        // Hive Plate Chest excludes Queens (Dark Queen excluded once; Dark Worker/Soldier/Prince/Praetorian allowed).
        var hivePlate = db.Find(CompatTestHarness.HivePlateChestId)!;
        Assert.Equal(1, CountReferences(hivePlate, "races exclude", DarkQueenId));
        Assert.Equal(0, CountReferences(hivePlate, "races exclude", DarkWorkerId));
        Assert.Equal(0, CountReferences(hivePlate, "races exclude", DarkSoldierId));
        Assert.Equal(0, CountReferences(hivePlate, "races exclude", DarkPrinceId));
        Assert.Equal(0, CountReferences(hivePlate, "races exclude", DarkPraetorianId));

        // Soldier Plate excludes Worker/Prince/Queen (each once), allowing Dark Soldier & Dark Praetorian.
        var soldierPlate = db.Find(CompatTestHarness.SoldierPlateArmorId)!;
        Assert.Equal(1, CountReferences(soldierPlate, "races exclude", DarkWorkerId));
        Assert.Equal(0, CountReferences(soldierPlate, "races exclude", DarkSoldierId));
        Assert.Equal(1, CountReferences(soldierPlate, "races exclude", DarkPrinceId));
        Assert.Equal(1, CountReferences(soldierPlate, "races exclude", DarkQueenId));
        Assert.Equal(0, CountReferences(soldierPlate, "races exclude", DarkPraetorianId));
    }

    // ==================== Synthetic Mod Builders ====================

    static FcsFile BuildUweWithBundledPraetorians()
    {
        var mod = new FcsFile { Author = "TreadLightly77", Description = "Synthetic UWE with bundled HE Praetorians", NextId = 5070000 };

        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        mod.Records.Add(new FcsRecord { StringId = CompatRaceMechanics.GrandFishId, RecordType = FcsRecordType.Item, Name = "Grand Fish" });
        mod.Records.Add(new FcsRecord { StringId = CompatRaceMechanics.ThinfishId, RecordType = FcsRecordType.Item, Name = "Thinfish" });

        // Vanilla overrides (Southern Soldier/Prince Human Teeth, Deadhive/Queen shirt unlocks)
        foreach (string id in new[] { HiverRaceRegistry.VanillaSouthernSoldierId, HiverRaceRegistry.VanillaSouthernPrinceId })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            r.References["special food"] =
            [
                new FcsReference(CompatRaceMechanics.GrandFishId, 0, 0, 0),
                new FcsReference(CompatRaceMechanics.ThinfishId, 0, 0, 0),
                new FcsReference(CompatTestHarness.HumanTeethId, 0, 0, 0),
            ];
            mod.Records.Add(r);
        }

        foreach (string id in new[]
        {
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            HiverRaceRegistry.VanillaHiveQueenId,
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            r.Bools["no shirts"] = false;
            mod.Records.Add(r);
        }

        // Bundled Hives Expanded Praetorians (same IDs as Hiver_Expansion.mod)
        foreach (var (id, name, weather) in new[]
        {
            (HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", 2),
            (HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South", 2),
            (HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Fog Praetorian", 0),
        })
        {
            var prae = MakeRace(id, name, playable: false, hungerRate: 3f, speedMin: 60, speedMax: 100, weatherImmunity: weather);
            prae.Filenames["male mesh"] = "data/character/meshes/uwe_praetorian.mesh";
            prae.Filenames["editor limits"] = "data/character/praetorian.limits";
            prae.Bools["no hats"] = true;
            prae.Bools["no shirts"] = true;
            prae.Ints["extra attack slots"] = 2;
            mod.Records.Add(prae);
        }

        // Bundled Hives Expanded armors (DefinedBy = Universal Wasteland Expansion.mod)
        var soldierPlate = new FcsRecord { StringId = CompatTestHarness.SoldierPlateArmorId, RecordType = FcsRecordType.Armour, Name = "Hive Soldier Plate" };
        soldierPlate.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(soldierPlate);

        var hivePlate = new FcsRecord { StringId = CompatTestHarness.HivePlateChestId, RecordType = FcsRecordType.Armour, Name = "Hive Plate Chest" };
        hivePlate.References["races exclude"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
        mod.Records.Add(hivePlate);

        // Duplicate UWE Deadhive race group (5022194)
        var uweDeadGroup = new FcsRecord { StringId = HiveLineageRegistry.UweDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" };
        uweDeadGroup.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        mod.Records.Add(uweDeadGroup);

        return mod;
    }

    static FcsFile BuildNorthernStandaloneMod()
    {
        var mod = new FcsFile { Author = "Trinity", Description = "Synthetic Northern Hive Race.mod", NextId = 500 };
        mod.Records.Add(MakeRace(NorthernStandaloneWorkerId, "Northern Hive Worker Drone", true, 0.5f, 80, 140, meshPath: "data/meshes/Standalone_worker.mesh"));
        mod.Records.Add(MakeRace(NorthernStandaloneSoldierId, "Northern Hive Soldier Drone", true, 0.6f, 70, 130, meshPath: "data/meshes/Standalone_soldier.mesh"));
        mod.Records.Add(MakeRace(NorthernStandalonePrinceId, "Northern Hive Prince", true, 0.5f, 70, 140, meshPath: "data/meshes/Standalone_prince.mesh"));
        mod.Records.Add(MakeRace(NorthernStandaloneQueenId, "Northern Hive Queen", false, 3.0f, 20, 30, isRobot: true, meshPath: "data/meshes/Standalone_queen.mesh"));

        var group = new FcsRecord { StringId = NorthernStandaloneGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        group.References["races"] =
        [
            new FcsReference(NorthernStandaloneWorkerId, 0, 0, 0),
            new FcsReference(NorthernStandaloneSoldierId, 0, 0, 0),
            new FcsReference(NorthernStandalonePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildNorthernPraetorianPatchMod()
    {
        var mod = new FcsFile { Author = "PatchAuthor", Description = "Synthetic Northern Hive Race Praetorian.mod", NextId = 50 };
        mod.Records.Add(MakeRace(NorthernPraetorianPatchRaceId, "Northern Hive Praetorian", true, 2.5f, 60, 100, meshPath: "data/meshes/StandalonePatch_prae.mesh"));
        return mod;
    }

    static FcsFile BuildUweWithNorthernHive()
    {
        var mod = BuildUweWithBundledPraetorians();
        mod.Records.Add(MakeRace(NorthernUweWorkerId, "Northern Hive Worker Drone", true, 0.5f, 80, 140, meshPath: "data/meshes/UWE_worker.mesh"));
        mod.Records.Add(MakeRace(NorthernUweSoldierId, "Northern Hive Soldier Drone", true, 0.6f, 70, 130, meshPath: "data/meshes/UWE_soldier.mesh"));
        mod.Records.Add(MakeRace(NorthernUwePrinceId, "Northern Hive Prince", true, 0.5f, 70, 140, meshPath: "data/meshes/UWE_prince.mesh"));
        mod.Records.Add(MakeRace(NorthernUweQueenId, "Northern Hive Queen", false, 0f, 20, 30, isRobot: true, meshPath: "data/meshes/UWE_queen.mesh"));
        mod.Records.Add(MakeRace(NorthernUwePraetorianId, "Northern Hive Praetorian", true, 2.5f, 60, 100, meshPath: "data/meshes/UWE_prae.mesh"));

        var group = new FcsRecord { StringId = NorthernUweGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        group.References["races"] =
        [
            new FcsReference(NorthernUweWorkerId, 0, 0, 0),
            new FcsReference(NorthernUweSoldierId, 0, 0, 0),
            new FcsReference(NorthernUwePrinceId, 0, 0, 0),
            new FcsReference(NorthernUwePraetorianId, 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildUhmWithNorthernHive()
    {
        var mod = new FcsFile { Author = "Chunky", Description = "Synthetic UHM Northern", NextId = 900 };
        mod.Records.Add(MakeRace(NorthernUhmWorkerId, "Northern Hive Worker Drone", true, 0.5f, 80, 140, meshPath: "data/meshes/UHM_worker.mesh"));
        mod.Records.Add(MakeRace(NorthernUhmSoldierId, "Northern Hive Soldier Drone", true, 0.6f, 70, 130, meshPath: "data/meshes/UHM_soldier.mesh"));
        mod.Records.Add(MakeRace(NorthernUhmPrinceId, "Northern Hive Prince", true, 0.5f, 70, 140, meshPath: "data/meshes/UHM_prince.mesh"));
        mod.Records.Add(MakeRace(NorthernUhmTitanId, "Northern Hive Titan", true, 2.5f, 60, 100, meshPath: "data/meshes/UHM_titan.mesh"));

        var group = new FcsRecord { StringId = NorthernUhmGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        group.References["races"] =
        [
            new FcsReference(NorthernUhmWorkerId, 0, 0, 0),
            new FcsReference(NorthernUhmSoldierId, 0, 0, 0),
            new FcsReference(NorthernUhmPrinceId, 0, 0, 0),
            new FcsReference(NorthernUhmTitanId, 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildPearlHiveMod()
    {
        var mod = new FcsFile { Author = "PearlAuthor", Description = "Synthetic Pearl Hive.mod", NextId = 5007400 };
        mod.Records.Add(MakeRace(PearlWorkerId, "Pearl Hive Worker Drone", true, 0.6f, 80, 140));
        mod.Records.Add(MakeRace(PearlSoldierId, "Pearl Hive Soldier Drone", true, 0.7f, 70, 130));
        mod.Records.Add(MakeRace(PearlPrinceId, "Pearl Hive Prince", true, 0.6f, 70, 140));
        // Non-playable Pearl Hive Executor shipped inside Pearl Hive.mod (unlocked by UHM)
        mod.Records.Add(MakeRace(HiveLineageRegistry.PearlExecutorRaceId, "Pearl Hive Executor", false, 1.5f, 60, 110));

        var group = new FcsRecord { StringId = PearlGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        group.References["races"] =
        [
            new FcsReference(PearlWorkerId, 0, 0, 0),
            new FcsReference(PearlSoldierId, 0, 0, 0),
            new FcsReference(PearlPrinceId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.PearlExecutorRaceId, 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildPearlPraetorianPatchMod()
    {
        var mod = new FcsFile { Author = "PearlPatch", Description = "Synthetic Pearl Hive Praetorian.mod", NextId = 50 };
        mod.Records.Add(MakeRace(PearlPraetorianSourceId, "Pearl Hive Praetorian", true, 2.5f, 60, 100));
        return mod;
    }

    static FcsFile BuildUhmWithPearlExecutorUnlock()
    {
        var mod = new FcsFile { Author = "Chunky", Description = "Synthetic UHM unlocking Pearl Executor", NextId = 900 };
        var execUnlock = new FcsRecord { StringId = HiveLineageRegistry.PearlExecutorRaceId, RecordType = FcsRecordType.Race, Name = "Pearl Hive Executor", Flags = 1 };
        execUnlock.Bools["playable"] = true;
        mod.Records.Add(execUnlock);
        return mod;
    }

    static FcsFile BuildJustAHiverMod()
    {
        var mod = new FcsFile { Author = "JHM", Description = "Synthetic Just a Hiver Mod.mod", NextId = 1532600 };

        mod.Records.Add(new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" });
        mod.Records.Add(new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" });

        var queen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        queen.Bools["no shirts"] = false;
        queen.References["natural armour"] =
        [
            new FcsReference(CompatRaceMechanics.HiverExoskeletonId, 0, 0, 0),
            new FcsReference(CompatRaceMechanics.HiverShellId, 0, 0, 0),
        ];
        mod.Records.Add(queen);

        var southSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "Hive Soldier Drone South", Flags = 1 };
        southSoldier.Bools["no hats"] = false;
        mod.Records.Add(southSoldier);

        foreach (string deadId in new[]
        {
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
        })
        {
            var r = new FcsRecord { StringId = deadId, RecordType = FcsRecordType.Race, Name = deadId, Flags = 1 };
            r.Bools["no shirts"] = false;
            if (deadId == HiverRaceRegistry.VanillaDeadhiveSoldierId)
                r.Bools["no hats"] = false;
            mod.Records.Add(r);
        }

        return mod;
    }

    static FcsFile BuildUhmWithQueenNaturalArmourAndSlots()
    {
        var mod = new FcsFile { Author = "Chunky", Description = "Synthetic UHM with Queen natural armour + slots + Deadhive group", NextId = 900 };

        mod.Records.Add(new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" });
        mod.Records.Add(new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" });

        var queen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        queen.Bools["self healing"] = true;
        queen.Bools["no shirts"] = false;
        queen.References["natural armour"] =
        [
            new FcsReference(CompatRaceMechanics.HiverExoskeletonId, 0, 0, 0),
            new FcsReference(CompatRaceMechanics.HiverShellId, 0, 0, 0),
        ];
        mod.Records.Add(queen);

        foreach (string id in new[]
        {
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            r.Bools["no shirts"] = false;
            r.Bools["no hats"] = false;
            mod.Records.Add(r);
        }

        var uhmDeadGroup = new FcsRecord { StringId = HiveLineageRegistry.UhmDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" };
        uhmDeadGroup.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        mod.Records.Add(uhmDeadGroup);

        return mod;
    }

    static FcsFile BuildPraetorianFixMod()
    {
        var mod = new FcsFile { Author = "Pfix", Description = "Synthetic Praetorian fix.mod", NextId = 100 };

        foreach (string id in new[]
        {
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            r.Bools["no shirts"] = false;
            mod.Records.Add(r);
        }

        return mod;
    }

    static FcsFile BuildDarkHiveMod()
    {
        var mod = new FcsFile { Author = "Johnson", Description = "Synthetic Dark Hive.mod", NextId = 5132400 };
        mod.Records.Add(MakeRace(DarkWorkerId, "Hive Worker Drone Dark Hive", true, 0.75f, 80, 140));
        mod.Records.Add(MakeRace(DarkSoldierId, "Hive Soldier Drone Dark Hive", true, 0.85f, 70, 130));
        mod.Records.Add(MakeRace(DarkPrinceId, "Hive Prince Dark Hive", true, 0.75f, 70, 140));
        mod.Records.Add(MakeRace(DarkQueenId, "Dark Hive Queen", false, 0f, 80, 135, isRobot: true));
        mod.Records.Add(MakeRace(DarkPraetorianId, "Dark Hive Praetorian", true, 2.5f, 60, 100));

        var group = new FcsRecord { StringId = DarkGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        group.References["races"] =
        [
            new FcsReference(DarkWorkerId, 0, 0, 0),
            new FcsReference(DarkSoldierId, 0, 0, 0),
            new FcsReference(DarkPrinceId, 0, 0, 0),
            new FcsReference(DarkPraetorianId, 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildDarkHiveRedundantHePatch()
    {
        var mod = new FcsFile { Author = "CollectionPatch", Description = "Synthetic 1910886039", NextId = 50 };

        // Mimics 1910886039 adding Dark Hive source excludes onto HE armor records.
        var soldierPlate = new FcsRecord { StringId = CompatTestHarness.SoldierPlateArmorId, RecordType = FcsRecordType.Armour, Name = "Hive Soldier Plate", Flags = 1 };
        soldierPlate.References["races exclude"] =
        [
            new FcsReference(DarkWorkerId, 0, 0, 0),
            new FcsReference(DarkPrinceId, 0, 0, 0),
            new FcsReference(DarkQueenId, 0, 0, 0),
        ];
        mod.Records.Add(soldierPlate);

        var hivePlate = new FcsRecord { StringId = CompatTestHarness.HivePlateChestId, RecordType = FcsRecordType.Armour, Name = "Hive Plate Chest", Flags = 1 };
        hivePlate.References["races exclude"] = [new FcsReference(DarkQueenId, 0, 0, 0)];
        mod.Records.Add(hivePlate);

        return mod;
    }

    static FcsRecord MakeRace(
        string id,
        string name,
        bool playable,
        float hungerRate,
        int speedMin,
        int speedMax,
        bool isRobot = false,
        int weatherImmunity = (int)WeatherAffecting.Acid,
        string meshPath = "data/character/meshes/hiver.mesh")
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = playable;
        r.Bools["is robot"] = isRobot;
        r.Floats["hunger rate"] = hungerRate;
        r.Ints["speed min skill"] = speedMin;
        r.Ints["speed max skill"] = speedMax;
        r.Ints["weather immunity0"] = weatherImmunity;
        r.Filenames["male mesh"] = meshPath;
        r.Filenames["editor limits"] = "data/character/hive.limits";
        return r;
    }

    static void AssertSingleCreationRace(
        IReadOnlyList<EditorRaceGroup> groups,
        string expectedGroupId,
        string expectedRaceId)
    {
        var group = Assert.Single(groups, g => g.Group.StringId == expectedGroupId);
        Assert.Equal(1, group.Races.Count(r => r.StringId == expectedRaceId));
    }

    static int CountReferences(GameRecord record, string category, string targetId) =>
        record.GetReferences(category).Count(r => string.Equals(r.TargetStringId, targetId, StringComparison.Ordinal));
}
