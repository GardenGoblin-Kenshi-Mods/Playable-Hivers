using System.Reflection;
using System.Reflection.Emit;
using System.Text.Json.Nodes;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.World;
using Meitou.Modding;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility.Workshop;

/// <summary>
/// Data-driven real-Workshop compatibility matrix keyed off <c>Compatibility/workshop-compat-manifest.json</c>.
/// Automatically executes against locally downloaded Steam Workshop <c>.mod</c> binaries via Meitou's
/// <see cref="GameInstall.Locate"/> and <see cref="ModList.Discover(GameInstall)"/>, proving:
/// <list type="bullet">
///   <item>Exact enabled Hive detection (no phantom false positives), zero errors, zero new <see cref="GameDatabase.Issues"/>, and zero <see cref="DuplicateRaceChecker"/> warnings.</item>
///   <item>Universal standardized Hiver invariants (decoded <see cref="RaceData"/>, Acid immunity, raw foods, equipment, organic Queens, birth templates, dialogue race-group parity, forward + backward editor reachability).</item>
///   <item>Deep field-level zero-diff <c>secondRun</c> idempotency and Pass A vs Pass B load-order parity via <see cref="DatabaseParitySnapshot"/>.</item>
///   <item>Per-mod documented behavioral contracts across all 27 supported and 5 incompatible/redundant Workshop mods, plus real <see cref="ModHost.EditData"/> execution.</item>
/// </list>
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "WorkshopCompat")]
public sealed class RealWorkshopModMatrixTests
{
    public static TheoryData<string> SupportedModKeys()
    {
        var data = new TheoryData<string>();
        foreach (var mod in WorkshopTestEnvironment.Manifest.Mods)
        {
            if (string.Equals(mod.LoadOrderRule, "incompatible", StringComparison.Ordinal)
                || string.Equals(mod.LoadOrderRule, "redundant", StringComparison.Ordinal))
            {
                continue;
            }

            data.Add(mod.Key);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(SupportedModKeys))]
    public void SupportedWorkshopModReconcilesIdempotentlyAndConsistentlyAcrossLoadOrders(string modKey)
    {
        var spec = WorkshopTestEnvironment.GetSpec(modKey);
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(modKey);

        var orderedThirdParty = BuildOrderedThirdPartyEntries(modKey, resolved);
        bool testBothOrders = !string.Equals(spec.LoadOrderRule, "before-race-mods", StringComparison.Ordinal);

        // Pass A: Third-party mod(s) -> PlayableHivers.mod
        var thirdPartyFirst = RunAndValidateSingleOrder(
            env,
            spec,
            [.. orderedThirdParty, env.FreshPlayableHiversEntry],
            "thirdPartyFirst");

        if (!testBothOrders)
            return;

        // Pass B: PlayableHivers.mod -> Third-party mod(s)
        var playableHiversFirst = RunAndValidateSingleOrder(
            env,
            spec,
            [env.FreshPlayableHiversEntry, .. orderedThirdParty],
            "playableHiversFirst");

        // Deep field-level load-order invariance across all active Hiver races, birth templates,
        // RaceGroups, Hive Buildings tech, equipment matrix, dialogue race groups, and creation reachability.
        WorkshopParityAssertions.AssertSnapshotsEqual(
            thirdPartyFirst.Snapshot,
            playableHiversFirst.Snapshot,
            $"{spec.Key} (Pass A vs Pass B)");
        Assert.Equal(thirdPartyFirst.ReachableCreationRaces, playableHiversFirst.ReachableCreationRaces);
    }

    [Fact]
    public void RealProductionModHostEditDataPassesValidationDeterministicallyOnRealWorkshopStack()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "HivesExpanded",
            "JustAHiverMod",
            "PraetorianFix",
            "QueenRetexture",
            "PearlHive",
            "UniversalWastelandExpansion",
            "UltimateHiveMod");

        using var tempDir = new TempDirectoryScope("ph-workshop-real-modhost-");
        var playableHiversInfo = StageRealCompiledPlayableHiversMod(tempDir.Path, env.FreshPlayableHiversEntry.Path);

        LoadOrderEntry[] thirdParty =
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["JustAHiverMod"].ToLoadOrderEntry(),
            resolved["PraetorianFix"].ToLoadOrderEntry(),
            resolved["QueenRetexture"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
            resolved["UltimateHiveMod"].ToLoadOrderEntry(),
        ];

        string[] RunRealModHostOnce(bool phFirst)
        {
            string previousCwd = Directory.GetCurrentDirectory();
            var originalErr = Console.Error;
            using var errBuffer = new StringWriter();
            try
            {
                // Isolate CWD so developer-local meitou.user.json cannot leak into PlayableHiversMod.
                Directory.SetCurrentDirectory(tempDir.Path);
                Console.SetError(errBuffer);

                var host = ModHost.Prepare([playableHiversInfo]);
                Assert.Empty(host.Refused);

                LoadOrderEntry[] entries = phFirst
                    ? [env.FreshPlayableHiversEntry, .. thirdParty]
                    : [.. thirdParty, env.FreshPlayableHiversEntry];

                // Execute inside GameDatabase.Load(..., edit) so ModHost.EditData runs BEFORE AddWallMasters
                // and AddGearBlueprints — matching production Meitou startup order.
                var db = env.LoadWithBaseGame(entries, loadedDb =>
                    host.EditData(loadedDb, new HashSet<string>(["PlayableHivers"], StringComparer.Ordinal)));

                Assert.Empty(host.Refused);
                Assert.DoesNotContain(db.Issues, issue =>
                    string.Equals(issue.File, "PlayableHivers.mod", StringComparison.OrdinalIgnoreCase));
                Assert.Equal(2, db.CodeEdits.Count);
                Assert.All(db.CodeEdits, fp => Assert.StartsWith("data phase playable-hivers ", fp, StringComparison.Ordinal));

                var southQueen = RaceData.From(db.Find(HiverRaceRegistry.SouthernQueenId)!, db);
                Assert.True(southQueen.IsRobot);
                Assert.True(southQueen.HungerRate > 0f);
                Assert.True(southQueen.ImmuneTo(WeatherAffecting.Acid));

                var pearlWorker = db.Find("5007282-Pearl Hive.mod");
                Assert.NotNull(pearlWorker);
                Assert.True(RaceLimiter.Allows(db.Find(WorkshopParityAssertions.RealHiveShirtId)!, pearlWorker));
                Assert.False(RaceLimiter.Allows(db.Find(WorkshopParityAssertions.RealHumanShirtId)!, pearlWorker));

                var praeSpawn = db.Find(HivesExpanded.WesternPraetorianSpawnCharId);
                Assert.NotNull(praeSpawn);
                Assert.Contains("fixed_prae.bod2", praeSpawn.GetPath("body"), StringComparison.OrdinalIgnoreCase);

                string stderr = errBuffer.ToString();
                Assert.True(
                    !stderr.Contains("playable-hivers", StringComparison.OrdinalIgnoreCase),
                    $"Unexpected PlayableHiversMod Console.Error output during real ModHost.EditData (phFirst={phFirst}): {stderr}");

                return db.CodeEdits.ToArray();
            }
            finally
            {
                Console.SetError(originalErr);
                Directory.SetCurrentDirectory(previousCwd);
            }
        }

        // Verify SHA-256 CodeEdits determinism on BOTH load orders (third-party first AND PlayableHivers first).
        Assert.Equal(RunRealModHostOnce(phFirst: false), RunRealModHostOnce(phFirst: false));
        Assert.Equal(RunRealModHostOnce(phFirst: true), RunRealModHostOnce(phFirst: true));
    }

    [Fact]
    public void IncompatibleAndRedundantWorkshopModsBehaveConsistentlyAcrossBothLoadOrders()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "QueenBirthingPort",
            "QueenBirthOriginal",
            "DarkHiveBirthing",
            "PlayablePraetorianUnlocker",
            "DarkHiveHeCompatPatch");

        // 1. Real 3844431111 ([Meitou Client] Queen Birthing Port): manifest + ModHost.Prepare refusal in both orders.
        var qbMod = resolved["QueenBirthingPort"];
        string qbManifestPath = Path.Combine(qbMod.ItemDirectory, ModList.CodeManifestFile);
        Assert.True(File.Exists(qbManifestPath), $"Expected real meitou.json at '{qbManifestPath}'.");
        var realPortManifest = CodeModManifest.Read(qbManifestPath);
        Assert.Equal("dxseba.queenbirthing", realPortManifest.Id);

        using (var tempDir = new TempDirectoryScope("ph-workshop-modhost-"))
        {
            var playableHiversInfo = StageProbePlayableHiversMod(tempDir.Path);
            var realQueenBirthingInfo = new ModInfo("QueenBirthing", qbMod.ModFilePath, ModSource.Workshop);

            var hostPhFirst = ModHost.Prepare([playableHiversInfo, realQueenBirthingInfo]);
            Assert.False(hostPhFirst.Refused.ContainsKey("PlayableHivers"));
            Assert.True(hostPhFirst.Refused.TryGetValue("QueenBirthing", out string? qbRefusal));
            Assert.Contains("incompatible", qbRefusal, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("playable-hivers", qbRefusal, StringComparison.Ordinal);

            var hostQbFirst = ModHost.Prepare([realQueenBirthingInfo, playableHiversInfo]);
            Assert.False(hostQbFirst.Refused.ContainsKey("QueenBirthing"));
            Assert.True(hostQbFirst.Refused.TryGetValue("PlayableHivers", out string? phRefusal));
            Assert.Contains("incompatible", phRefusal, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("dxseba.queenbirthing", phRefusal, StringComparison.Ordinal);
        }

        // 2. Each hard-incompatible binary .mod tested INDIVIDUALLY in both load orders (no cross-mod masking),
        //    including reversed DarkHiveBirthing -> DarkHive order.
        foreach (bool phFirst in new[] { true, false })
        {
            // 2a. QueenBirthingPort alone
            using (var patches = new HarmonyTestScope($"ph-workshop-qb-solo-{phFirst}"))
            {
                LoadOrderEntry[] order = phFirst
                    ? [env.FreshPlayableHiversEntry, resolved["QueenBirthingPort"].ToLoadOrderEntry()]
                    : [resolved["QueenBirthingPort"].ToLoadOrderEntry(), env.FreshPlayableHiversEntry];
                var db = env.LoadWithBaseGame(order);
                var result = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
                Assert.Contains(result.Errors, e => e.Contains("QueenBirthing.mod", StringComparison.Ordinal) && e.Contains("3844431111", StringComparison.Ordinal));
                Assert.Contains(HiveLineageRegistry.ForDatabase(db).GetIncompatibleWarnings(), w => string.Equals(w, IncompatibleModDetector.QueenBirthingPortWarningMessage, StringComparison.Ordinal));
            }

            // 2b. QueenBirthOriginal alone
            using (var patches = new HarmonyTestScope($"ph-workshop-qbo-solo-{phFirst}"))
            {
                LoadOrderEntry[] order = phFirst
                    ? [env.FreshPlayableHiversEntry, resolved["QueenBirthOriginal"].ToLoadOrderEntry()]
                    : [resolved["QueenBirthOriginal"].ToLoadOrderEntry(), env.FreshPlayableHiversEntry];
                var db = env.LoadWithBaseGame(order);
                var result = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
                Assert.Contains(result.Errors, e => e.Contains("QueenBirth.mod", StringComparison.Ordinal) && e.Contains("3777203526", StringComparison.Ordinal));
                Assert.Contains(HiveLineageRegistry.ForDatabase(db).GetIncompatibleWarnings(), w => w.Contains("QueenBirth.mod", StringComparison.Ordinal));
            }

            // 2c. DarkHiveBirthing + DarkHive (both DarkHive -> DarkHiveBirthing and reversed DarkHiveBirthing -> DarkHive)
            foreach (bool birthingBeforeDark in new[] { false, true })
            {
                using var patches = new HarmonyTestScope($"ph-workshop-dhb-{phFirst}-{birthingBeforeDark}");
                LoadOrderEntry[] dhPair = birthingBeforeDark
                    ? [resolved["DarkHiveBirthing"].ToLoadOrderEntry(), resolved["DarkHive"].ToLoadOrderEntry()]
                    : [resolved["DarkHive"].ToLoadOrderEntry(), resolved["DarkHiveBirthing"].ToLoadOrderEntry()];
                LoadOrderEntry[] order = phFirst
                    ? [env.FreshPlayableHiversEntry, .. dhPair]
                    : [.. dhPair, env.FreshPlayableHiversEntry];

                var db = env.LoadWithBaseGame(order);
                var result = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
                Assert.Contains(result.Errors, e => e.Contains("DarkHiveBirthing.mod", StringComparison.Ordinal) && e.Contains("3786129514", StringComparison.Ordinal));
                Assert.Contains(HiveLineageRegistry.ForDatabase(db).GetIncompatibleWarnings(), w => w.Contains("DarkHiveBirthing.mod", StringComparison.Ordinal));

                var darkQueen = db.Find(IncompatibleModDetector.DarkHiveQueenSourceId);
                Assert.NotNull(darkQueen);
                Assert.Equal("Dark Hive Queen", darkQueen.Name);
            }
        }

        // 3. Redundant collection patches (1850402269 & 1910886039) stay clean, duplicate-free, and error-free in both orders.
        var redundantEntries = new[]
        {
            resolved["DarkHive"].ToLoadOrderEntry(),
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["PlayablePraetorianUnlocker"].ToLoadOrderEntry(),
            resolved["DarkHiveHeCompatPatch"].ToLoadOrderEntry(),
        };

        foreach (bool phFirst in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-redundant-{phFirst}");
            LoadOrderEntry[] order = phFirst
                ? [env.FreshPlayableHiversEntry, .. redundantEntries]
                : [.. redundantEntries, env.FreshPlayableHiversEntry];

            var db = env.LoadWithBaseGame(order);
            var result = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(result, $"redundant-phFirst={phFirst}");

            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"redundant-phFirst={phFirst}");

            var filtered = PlayableRaces.Of(db);
            Assert.DoesNotContain(filtered, g => string.Equals(
                g.Group.StringId,
                HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId,
                StringComparison.Ordinal));

            var creationRaceIds = filtered.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
            Assert.Equal(creationRaceIds.Count, creationRaceIds.Distinct(StringComparer.Ordinal).Count());
        }
    }

    static OrderValidationResult RunAndValidateSingleOrder(
        WorkshopTestEnvironment env,
        WorkshopModSpec spec,
        IReadOnlyList<LoadOrderEntry> entries,
        string orderLabel)
    {
        string contextLabel = $"{spec.Key}:{orderLabel}";
        using var patches = new HarmonyTestScope($"ph-workshop-{spec.Key}-{orderLabel}");
        var db = env.LoadWithBaseGame(entries);

        var firstRun = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(firstRun, $"{contextLabel}:firstRun");

        var lineagesAfterFirst = HiveLineageRegistry.ForDatabase(db);
        var snapshotAfterFirst = WorkshopParityAssertions.CaptureSnapshot(db, lineagesAfterFirst);

        // True zero-diff idempotency: second data phase must produce zero errors, zero new issues,
        // and an exact deep field-level snapshot identical to firstRun.
        var secondRun = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(secondRun, $"{contextLabel}:secondRun");

        var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
        var snapshotAfterSecond = WorkshopParityAssertions.CaptureSnapshot(db, lineages);
        WorkshopParityAssertions.AssertSnapshotsEqual(snapshotAfterFirst, snapshotAfterSecond, $"{contextLabel}:idempotency");

        // Exact enabled Hive set: {Western, Southern, Deadhive} U spec.ExpectedEnabledHives (catches any false positive!).
        var expectedHives = new HashSet<HiveId> { HiveId.Western, HiveId.Southern, HiveId.Deadhive };
        foreach (string expectedHiveName in spec.ExpectedEnabledHives ?? [])
            expectedHives.Add(Enum.Parse<HiveId>(expectedHiveName, ignoreCase: false));

        var actualEnabledHives = HiveLineageRegistry.AllHives.Where(lineages.IsHiveEnabled).ToHashSet();
        Assert.Equal(expectedHives, actualEnabledHives);

        // Universal standardized Hiver invariants across every active race, Queen, birth template, equipment, and dialogue group.
        WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, contextLabel);

        // Real Harmony-patched PlayableRaces.Of(db): zero duplicates, forward AND backward editor reachability.
        var filtered = PlayableRaces.Of(db);
        var creationRaceList = filtered.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
        Assert.Equal(creationRaceList.Count, creationRaceList.Distinct(StringComparer.Ordinal).Count());

        var creationGroupIds = filtered.Select(g => g.Group.StringId).ToHashSet(StringComparer.Ordinal);
        var reachableForward = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(filtered);
        var reachableBackward = WorkshopTestEnvironment.SimulateEditorReachableRaceIdsBackward(filtered);
        Assert.Equal(reachableForward, reachableBackward);

        // Every active playable Hiver race must be reachable in the character editor.
        foreach (string activeRaceId in lineages.GetAllActivePlayableRaceIds())
        {
            Assert.True(
                reachableForward.Contains(activeRaceId),
                $"Active playable race '{activeRaceId}' unreachable in character creation for {contextLabel}.");
        }

        foreach (string expectedRaceId in spec.ExpectedPlayableRaceIds ?? [])
        {
            Assert.True(
                reachableForward.Contains(expectedRaceId),
                $"Manifest expected race '{expectedRaceId}' unreachable in character creation for {contextLabel}.");
        }

        foreach (string preservedNonHiverId in spec.PreservedNonHiverRaceIds ?? [])
        {
            Assert.True(
                reachableForward.Contains(preservedNonHiverId),
                $"Preserved non-Hiver race '{preservedNonHiverId}' lost from character creation for {contextLabel}.");
        }

        foreach (string forbiddenRaceId in spec.ForbiddenCreationRaceIds ?? [])
            Assert.DoesNotContain(forbiddenRaceId, reachableForward);

        foreach (string forbiddenGroupId in spec.ForbiddenCreationGroupIds ?? [])
            Assert.DoesNotContain(forbiddenGroupId, creationGroupIds);

        // Expected Hive Buildings tech unlocks from manifest.
        var hiveTechBuildings = db.Find(HiveBlueprintIds.ResearchId)!
            .GetReferences("enable buildings")
            .Select(r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        foreach (string expectedBuildingId in spec.ExpectedHiveTechBuildingIds ?? [])
        {
            Assert.True(
                hiveTechBuildings.Contains(expectedBuildingId),
                $"Expected building '{expectedBuildingId}' missing from Hive Buildings tech for {contextLabel}.");
        }

        // Real Harmony-patched NewGameStart.LoadAll(db): loads cleanly and exposes Exiled Queen & The Hive Exile.
        var starts = NewGameStart.LoadAll(db);
        Assert.Contains(starts, s => string.Equals(s.Id, CompatTestHarness.HiveExileStartId, StringComparison.Ordinal));
        Assert.Contains(starts, s => string.Equals(s.Id, HiveCreationAndStartsRuntime.ExiledQueenStartId, StringComparison.Ordinal));
        Assert.DoesNotContain(starts, s => string.Equals(s.Id, AllHiversTestStart.StartId, StringComparison.Ordinal));

        // Mod-specific documented behavioral contracts verified against the real Workshop binary.
        AssertPerModBehavioralContract(spec.Key, db, lineages);

        return new OrderValidationResult(snapshotAfterSecond, reachableForward);
    }

    static void AssertPerModBehavioralContract(
        string modKey,
        GameDatabase db,
        HiveLineageData lineages)
    {
        switch (modKey)
        {
            case "QueenRetexture":
            {
                // Alternate Queen meshes/textures & stats propagated onto Southern & Deadhive Queens + "QUEENIE!" dialogue line.
                var southQueen = db.Find(HiverRaceRegistry.SouthernQueenId)!;
                var deadQueen = db.Find(HiverRaceRegistry.DeadhiveQueenId)!;
                var qrSouth = db.Find(HiverRaceRegistry.QueenRetextureSouthernQueenId)!;
                var qrDead = db.Find(HiverRaceRegistry.QueenRetextureDeadhiveQueenId)!;
                Assert.Equal(qrSouth.GetPath("body texture male"), southQueen.GetPath("body texture male"));
                Assert.Equal(qrDead.GetPath("body texture male"), deadQueen.GetPath("body texture male"));
                Assert.False(string.IsNullOrWhiteSpace(southQueen.GetPath("body texture male")));
                Assert.False(string.IsNullOrWhiteSpace(deadQueen.GetPath("body texture male")));
                Assert.Equal(1.5f, southQueen.GetFloat("hunger rate"), precision: 2);
                Assert.Equal(75f, southQueen.GetFloat("max blood"), precision: 2);
                var queenieLine = db.Find("4999116-QueenRetexture.mod");
                Assert.NotNull(queenieLine);
                Assert.Contains(queenieLine.GetReferences("target race"), r => r.TargetStringId == HiverRaceRegistry.SouthernQueenId);
                Assert.Contains(queenieLine.GetReferences("target race"), r => r.TargetStringId == HiverRaceRegistry.DeadhiveQueenId);
                break;
            }

            case "HivesExpanded":
            {
                // 3 birth spawn chars (71-73) + Soldier Plate allows Soldiers/Praetorians & excludes Workers + Hive Plate excludes Queens.
                foreach (string charId in new[]
                {
                    HivesExpanded.WesternPraetorianSpawnCharId,
                    HivesExpanded.SouthernPraetorianSpawnCharId,
                    HivesExpanded.DeadhivePraetorianSpawnCharId,
                })
                {
                    Assert.NotNull(db.Find(charId));
                }

                var soldierPlate = db.Find(CompatTestHarness.SoldierPlateArmorId)!;
                Assert.True(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.SouthernSoldierId)!));
                Assert.True(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.WesternPraetorianId)!));
                Assert.False(RaceLimiter.Allows(soldierPlate, db.Find(HiverRaceRegistry.SouthernWorkerId)!));

                var hiveHeavyPlate = db.Find("1535110-Hiver_Expansion.mod")!;
                Assert.False(RaceLimiter.Allows(hiveHeavyPlate, db.Find(HiverRaceRegistry.WesternQueenId)!));
                Assert.True(RaceLimiter.Allows(hiveHeavyPlate, db.Find(HiverRaceRegistry.WesternPraetorianId)!));
                break;
            }

            case "PraetorianFix":
            {
                // fixed_prae.bod2 propagated to all 3 birth-spawn Praetorian characters (71-73).
                foreach (string charId in new[]
                {
                    HivesExpanded.WesternPraetorianSpawnCharId,
                    HivesExpanded.SouthernPraetorianSpawnCharId,
                    HivesExpanded.DeadhivePraetorianSpawnCharId,
                })
                {
                    var spawnChar = db.Find(charId)!;
                    Assert.Contains("fixed_prae.bod2", spawnChar.GetPath("body"), StringComparison.OrdinalIgnoreCase);
                }

                break;
            }

            case "HiveProsthetics":
            {
                // All 22 Hive Prosthetics LimbReplacement records exist and allow Southern, Deadhive, and Queens.
                var hiveLimbs = db.OfType(FcsRecordType.LimbReplacement)
                    .Where(r => string.Equals(r.DefinedBy, "Hive Prosthetics.mod", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                Assert.Equal(22, hiveLimbs.Count);

                var southWorker = db.Find(HiverRaceRegistry.SouthernWorkerId)!;
                var deadWorker = db.Find(HiverRaceRegistry.DeadhiveWorkerId)!;
                var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
                foreach (var limb in hiveLimbs)
                {
                    if (RaceLimiter.Allows(limb, db.Find(CompatTestHarness.VanillaHiveWorkerId)!))
                    {
                        Assert.True(RaceLimiter.Allows(limb, southWorker), $"Limb '{limb.Name}' ({limb.StringId}) should allow Southern Worker.");
                        Assert.True(RaceLimiter.Allows(limb, deadWorker), $"Limb '{limb.Name}' ({limb.StringId}) should allow Deadhive Worker.");
                    }

                    if (RaceLimiter.Allows(limb, db.Find(HiverRaceRegistry.VanillaHiveQueenId)!))
                        Assert.True(RaceLimiter.Allows(limb, westQueen), $"Limb '{limb.Name}' ({limb.StringId}) should allow Western Queen.");
                }

                break;
            }

            case "JustAHiverMod":
            {
                // All 57 JHM-defined/modified armors propagate + Hiver Exoskeleton allowed on non-Queen Hivers + Queen natural armour propagated.
                var jhmArmors = db.OfType(FcsRecordType.Armour)
                    .Where(r => string.Equals(r.DefinedBy, JustAHiverModCompat.ModFileName, StringComparison.OrdinalIgnoreCase)
                        || r.ModifiedBy.Any(m => string.Equals(m, JustAHiverModCompat.ModFileName, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                Assert.True(jhmArmors.Count >= 57, $"Expected >=57 JHM-touched Armour records, found {jhmArmors.Count}.");

                var exo = db.Find(CompatRaceMechanics.HiverExoskeletonId)!;
                Assert.True(RaceLimiter.Allows(exo, db.Find(HiverRaceRegistry.SouthernWorkerId)!));
                Assert.True(RaceLimiter.Allows(exo, db.Find(HiverRaceRegistry.DeadhiveSoldierId)!));

                var hiveVest = db.Find(WorkshopParityAssertions.RealHiveShirtId)!;
                foreach (string queenId in new[]
                {
                    HiverRaceRegistry.WesternQueenId,
                    HiverRaceRegistry.SouthernQueenId,
                    HiverRaceRegistry.DeadhiveQueenId,
                })
                {
                    var queen = db.Find(queenId)!;
                    var queenArmourRefs = queen.GetReferences("natural armour").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
                    Assert.Contains(CompatRaceMechanics.HiverExoskeletonId, queenArmourRefs);
                    Assert.Contains(CompatRaceMechanics.HiverShellId, queenArmourRefs);
                    Assert.False(queen.GetBool("no shirts", true));
                    Assert.True(RaceLimiter.Allows(exo, queen));
                    Assert.True(RaceLimiter.Allows(hiveVest, queen));
                }

                break;
            }

            case "UnlockedSubraces":
            {
                // Default preserves Playable Hivers' hunger-enabled robotic birthing Queens (UseUnlockedSubracesRoboticQueen = false, OrganicQueens = false).
                foreach (string queenId in new[]
                {
                    HiverRaceRegistry.WesternQueenId,
                    HiverRaceRegistry.SouthernQueenId,
                    HiverRaceRegistry.DeadhiveQueenId,
                })
                {
                    var q = RaceData.From(db.Find(queenId)!, db);
                    Assert.True(q.IsRobot);
                    Assert.Equal(3.0f, q.HungerRate, precision: 2);
                }

                break;
            }

            case "AnimationCollectionPack":
            {
                // Explicit Queens inherit real ACP animations from 57335-Newwworld.mod; zero false-positive external Hives.
                var vanillaQueenAnims = db.Find(HiverRaceRegistry.VanillaHiveQueenId)!
                    .GetReferences("animation files")
                    .Select(r => r.TargetStringId)
                    .ToHashSet(StringComparer.Ordinal);
                Assert.NotEmpty(vanillaQueenAnims);
                foreach (string queenId in new[]
                {
                    HiverRaceRegistry.WesternQueenId,
                    HiverRaceRegistry.SouthernQueenId,
                    HiverRaceRegistry.DeadhiveQueenId,
                })
                {
                    var anims = db.Find(queenId)!.GetReferences("animation files").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
                    Assert.True(vanillaQueenAnims.IsSubsetOf(anims));
                }

                break;
            }

            case "DarkHive":
            {
                // Queen's Puppy (5131069) is NOT classified as a playable Hiver, Dark Hive main faction IS recognized,
                // and the 3 real rogue factions (Dark Reavers 5131014, Steel Raiders 5131935, Traitors 5132544) are
                // rejected by HiveLineageRegistry.TryGetNpcHive even when an NPC uses a Dark Hive race.
                Assert.False(lineages.TryGetPlayableHive(HiveLineageRegistry.DarkHiveQueensPuppyId, out _));
                var relations = FactionRelations.Build(db);
                int darkIdx = FindFactionIndex(relations, "5007286-Dark Hive.mod");
                Assert.True(darkIdx >= 0, "Expected main Dark Hive faction (5007286-Dark Hive.mod) in FactionRelations.");
                Assert.True(HiveLineageRegistry.TryGetNpcHive(relations, darkIdx, "5007275-Dark Hive.mod", out var darkHive) && darkHive == HiveId.Dark);

                foreach (string rogueFactionId in new[] { "5131014-Dark Hive.mod", "5131935-Dark Hive.mod", "5132544-Dark Hive.mod" })
                {
                    int idx = FindFactionIndex(relations, rogueFactionId);
                    Assert.True(idx >= 0, $"Expected real rogue Dark Hive faction '{rogueFactionId}' in FactionRelations.");
                    Assert.False(
                        HiveLineageRegistry.TryGetNpcHive(relations, idx, "5007275-Dark Hive.mod", out _),
                        $"Rogue Dark Hive faction '{rogueFactionId}' must be rejected by TryGetNpcHive.");
                }

                break;
            }

            case "RadiantPrimordialHive":
            {
                // Primordial Queen preserves organic hunger=2.0, 3.0x swim speed, and 3 DC 400000 Western shop reject lines.
                var queen = RaceData.From(db.Find("5011714-Radiant Ancient Hive.mod")!, db);
                Assert.Equal(2.0f, queen.HungerRate, precision: 2);
                Assert.Equal(3.0f, queen.SwimSpeedMult, precision: 2);

                foreach (string lineId in new[]
                {
                    "5011818-Radiant Ancient Hive.mod",
                    "5011824-Radiant Ancient Hive.mod",
                    "5011835-Radiant Ancient Hive.mod",
                })
                {
                    var line = db.Find(lineId)!;
                    Assert.Contains(line.GetReferences("conditions"), c => c.TargetStringId == "50-PlayableHivers.mod");
                }

                break;
            }

            case "RadiantPrimordialPraetorian":
            {
                // PropagatePrimordialSwimToPraetorian default On propagates 3.0x swim to Primordial Praetorian.
                var prae = RaceData.From(db.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!, db);
                Assert.Equal(3.0f, prae.SwimSpeedMult, precision: 2);
                break;
            }

            case "PearlQueenPatch":
            {
                // PropagatePearlTraitsToCompanions default On propagates DustStorm + heal=4.0 + bleed=0.15 onto Pearl Queen.
                var pearlQueen = RaceData.From(db.Find("10-Pearl queen patch.mod")!, db);
                Assert.True(pearlQueen.ImmuneTo(WeatherAffecting.DustStorm));
                Assert.Equal(4.0f, pearlQueen.HealRate, precision: 2);
                Assert.Equal(0.15f, pearlQueen.BleedRate, precision: 2);
                break;
            }

            case "PearlPraetorian":
            {
                var pearlPrae = RaceData.From(db.Find("10-Pearl Hive Praetorian.mod")!, db);
                Assert.True(pearlPrae.ImmuneTo(WeatherAffecting.DustStorm));
                Assert.Equal(4.0f, pearlPrae.HealRate, precision: 2);
                Assert.Equal(0.15f, pearlPrae.BleedRate, precision: 2);
                break;
            }

            case "AshenHive":
            {
                // Ashen Prince (10-Ashen_HIve.mod) has Acid immunity fixed.
                var prince = RaceData.From(db.Find("10-Ashen_HIve.mod")!, db);
                Assert.True(prince.ImmuneTo(WeatherAffecting.Acid));
                break;
            }

            case "VisceralHive":
            {
                // Visceral Apex Soldier Drone (13-Ashen_Hive.mod) preserves its authored extra attack slots = 3.
                var apex = RaceData.From(db.Find("13-Ashen_Hive.mod")!, db);
                Assert.Equal(3, apex.ExtraAttackSlots);
                Assert.True(CompatRaceMechanics.HasQueenShirtUnlockMod(db, lineages));
                break;
            }

            case "UniversalWastelandExpansion":
            {
                // Mechanical Hive untouched in creation; Savage Hive (2759716) rejected by TryGetNpcHive;
                // 6 UWE shop reject lines gated by DC 400000; Southern Exile start registered; Wrath of the Fog DC 65 parity.
                var creationGroups = PlayableRaces.Of(db);
                Assert.Contains(creationGroups, g => string.Equals(g.Group.StringId, "5007297-Mechanical_Hive.mod", StringComparison.Ordinal));
                var relations = FactionRelations.Build(db);
                int savageIdx = FindFactionIndex(relations, "2759716-Hiver Expansion.mod");
                Assert.True(savageIdx >= 0, "Expected UWE Savage Hive faction (2759716-Hiver Expansion.mod) in FactionRelations.");
                Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, savageIdx, "1533845-Midland Hivers.mod", out _));
                Assert.True(lineages.IsHiveStart(UniversalWastelandExpansionCompat.UweSouthernExileStartId));

                foreach (string shopLineId in UniversalWastelandExpansionCompat.UweHiveShopRejectLineIds)
                {
                    var line = db.Find(shopLineId);
                    Assert.NotNull(line);
                    Assert.Contains(line.GetReferences("conditions"), c => c.TargetStringId == "50-PlayableHivers.mod");
                }

                var dialogueDb = new DialogueDatabase(db);
                Assert.Equal(
                    dialogueDb.RaceGroupOf(HiverRaceRegistry.DeadhiveWorkerId)?.Group,
                    dialogueDb.RaceGroupOf(HiverRaceRegistry.DeadhiveQueenId)?.Group);
                Assert.True(CompatRaceMechanics.HasQueenShirtUnlockMod(db, lineages));
                break;
            }

            case "UltimateHiveMod":
            {
                // Eastern Hive has no Queen/Praetorian; UHM Queen self-healing & Gas/Burning/DustStorm weather active.
                Assert.False(lineages.HasQueen(HiveId.Eastern));
                Assert.False(lineages.HasPraetorian(HiveId.Eastern));

                var westQueen = RaceData.From(db.Find(HiverRaceRegistry.WesternQueenId)!, db);
                Assert.True(westQueen.SelfHealing);
                Assert.True(westQueen.ImmuneTo(WeatherAffecting.Gas));
                Assert.True(westQueen.ImmuneTo(WeatherAffecting.Burning));
                Assert.True(westQueen.ImmuneTo(WeatherAffecting.DustStorm));
                Assert.True(CompatRaceMechanics.HasQueenShirtUnlockMod(db, lineages));
                break;
            }

            case "HiveLife":
            {
                // All 16 HiveLife races active; Sandstorm Queen typo fixed; Ashland Hive Soldier preserves its albino head (18920).
                Assert.Equal("Sandstorm Hive Queen", db.Find("5007289-only races.mod")!.Name);
                Assert.Equal(4, lineages.GetPlayableRaceIdsForHive(HiveId.Ashland).Count);
                Assert.Equal(4, lineages.GetPlayableRaceIdsForHive(HiveId.Feral).Count);
                Assert.Equal(4, lineages.GetPlayableRaceIdsForHive(HiveId.Sandstorm).Count);
                Assert.Equal(4, lineages.GetPlayableRaceIdsForHive(HiveId.Swampland).Count);
                var ashlandSoldierHeads = db.Find("5007311-only races.mod")!
                    .GetReferences("heads male")
                    .Select(r => r.TargetStringId)
                    .ToHashSet(StringComparer.Ordinal);
                Assert.Contains("18920-small_changes_otto.mod", ashlandSoldierHeads);
                Assert.DoesNotContain("5007397-hivelife.mod", ashlandSoldierHeads);
                break;
            }

            case "HiveBuildings":
            {
                var buildingRefs = db.Find(HiveBlueprintIds.ResearchId)!
                    .GetReferences("enable buildings")
                    .Select(r => r.TargetStringId)
                    .ToHashSet(StringComparer.Ordinal);
                Assert.DoesNotContain("4999118-HiveBuildings.mod", buildingRefs);
                break;
            }

            case "StandaloneHiverBoots":
            {
                // All active playable Hivers (including native Queens) receive no shoes = false.
                foreach (string activeId in lineages.GetAllActivePlayableRaceIds())
                    Assert.False(RaceData.From(db.Find(activeId)!, db).NoShoes, $"Expected NoShoes=false on {activeId}");

                var greenlander = db.Find(CompatTestHarness.VanillaGreenlanderId)!;
                var southWorker = db.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!;
                var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
                for (int bootNum = 10; bootNum <= 15; bootNum++)
                {
                    var boot = db.Find($"{bootNum}-[standalone] Hiver boots.mod");
                    Assert.NotNull(boot);
                    Assert.True(RaceLimiter.Allows(boot, southWorker), $"Expected {boot.StringId} to allow Southern Worker");
                    Assert.True(RaceLimiter.Allows(boot, westQueen), $"Expected {boot.StringId} to allow Western Queen");
                    Assert.False(RaceLimiter.Allows(boot, greenlander), $"Expected {boot.StringId} to exclude Greenlander");
                }

                // Explicit vanilla-boot exclusions authored by 3776863139 remain intact & mirror onto native Queens
                // while non-Hivers (Greenlander) stay allowed.
                var samuraiBoots = db.Find("549-gamedata.base")!;
                var woodenSandals = db.Find("557-gamedata.base")!;
                Assert.True(RaceLimiter.Allows(samuraiBoots, greenlander));
                Assert.True(RaceLimiter.Allows(woodenSandals, greenlander));
                Assert.False(RaceLimiter.Allows(samuraiBoots, southWorker));
                Assert.False(RaceLimiter.Allows(samuraiBoots, westQueen));
                Assert.False(RaceLimiter.Allows(woodenSandals, southWorker));
                Assert.False(RaceLimiter.Allows(woodenSandals, westQueen));
                break;
            }
        }
    }

    static int FindFactionIndex(FactionRelations relations, string factionId)
    {
        for (int i = 0; i < relations.Factions.Count; i++)
        {
            if (string.Equals(relations.Factions[i].Id, factionId, StringComparison.Ordinal))
                return i;
        }

        return -1;
    }

    static List<LoadOrderEntry> BuildOrderedThirdPartyEntries(
        string rootModKey,
        IReadOnlyDictionary<string, ResolvedWorkshopMod> resolved)
    {
        var ordered = new List<LoadOrderEntry>();
        var visited = new HashSet<string>(StringComparer.Ordinal);

        void Visit(string key)
        {
            if (!visited.Add(key))
                return;

            var mod = resolved[key];
            if (mod.Spec.Prerequisites is not null)
            {
                foreach (string prereq in mod.Spec.Prerequisites)
                    Visit(prereq);
            }

            ordered.Add(mod.ToLoadOrderEntry());
        }

        Visit(rootModKey);
        return ordered;
    }

    static ModInfo StageRealCompiledPlayableHiversMod(string root, string generatedModPath)
    {
        string modRoot = TestFixtures.LocateModRoot();
        string folder = Directory.CreateDirectory(Path.Combine(root, "PlayableHivers")).FullName;

        // Emit a thin proxy assembly implementing IMod + IModDataPhase that delegates directly to
        // PlayableHiversMod so ModHost.Prepare does not refuse PlayableHivers.dll for colliding with
        // the testhost's already-loaded default-ALC assembly name.
        var manifestNode = JsonNode.Parse(File.ReadAllText(Path.Combine(modRoot, ModList.CodeManifestFile)))!.AsObject();
        string suffix = Guid.NewGuid().ToString("N");
        string proxyAssemblyName = $"PlayableHiversModHostProxy_{suffix}";
        string proxyTypeName = $"PlayableHivers.ModHostProxy_{suffix}";
        manifestNode["assemblies"] = new JsonArray($"{proxyAssemblyName}.dll");
        manifestNode["entry"] = proxyTypeName;
        File.WriteAllText(Path.Combine(folder, ModList.CodeManifestFile), manifestNode.ToJsonString());
        File.Copy(generatedModPath, Path.Combine(folder, "PlayableHivers.mod"), overwrite: true);

        EmitDelegatingPlayableHiversProxy(Path.Combine(folder, $"{proxyAssemblyName}.dll"), proxyAssemblyName, proxyTypeName);
        return new ModInfo("PlayableHivers", Path.Combine(folder, "PlayableHivers.mod"), ModSource.Local);
    }

    static void EmitDelegatingPlayableHiversProxy(string destinationPath, string assemblyName, string typeName)
    {
        var assemblyBuilder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
        var moduleBuilder = assemblyBuilder.DefineDynamicModule(assemblyName);
        var typeBuilder = moduleBuilder.DefineType(
            typeName,
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class,
            typeof(object),
            [typeof(IMod), typeof(IModDataPhase)]);

        var innerField = typeBuilder.DefineField("_inner", typeof(PlayableHiversMod), FieldAttributes.Private | FieldAttributes.InitOnly);

        var ctor = typeBuilder.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, Type.EmptyTypes);
        var ctorIl = ctor.GetILGenerator();
        ctorIl.Emit(OpCodes.Ldarg_0);
        ctorIl.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        ctorIl.Emit(OpCodes.Ldarg_0);
        ctorIl.Emit(OpCodes.Newobj, typeof(PlayableHiversMod).GetConstructor(Type.EmptyTypes)!);
        ctorIl.Emit(OpCodes.Stfld, innerField);
        ctorIl.Emit(OpCodes.Ret);

        void EmitForward(string methodName, Type paramType)
        {
            var m = typeBuilder.DefineMethod(
                methodName,
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
                typeof(void),
                [paramType]);
            var il = m.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Ldfld, innerField);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Callvirt, typeof(PlayableHiversMod).GetMethod(methodName, [paramType])!);
            il.Emit(OpCodes.Ret);
        }

        EmitForward(nameof(IMod.Initialize), typeof(ModContext));
        EmitForward(nameof(IModDataPhase.EditData), typeof(ModDataContext));
        EmitForward(nameof(IModDataPhase.EditLateData), typeof(ModDataContext));

        typeBuilder.CreateType();
        assemblyBuilder.Save(destinationPath);
    }

    static ModInfo StageProbePlayableHiversMod(string root)
    {
        string modRoot = TestFixtures.LocateModRoot();
        string folder = Directory.CreateDirectory(Path.Combine(root, "PlayableHivers")).FullName;

        var manifestNode = JsonNode.Parse(File.ReadAllText(Path.Combine(modRoot, ModList.CodeManifestFile)))!.AsObject();
        string suffix = Guid.NewGuid().ToString("N");
        string probeAssemblyName = $"PlayableHiversWorkshopProbe_{suffix}";
        string probeTypeName = $"PlayableHivers.WorkshopProbeEntry_{suffix}";
        manifestNode["assemblies"] = new JsonArray($"{probeAssemblyName}.dll");
        manifestNode["entry"] = probeTypeName;
        File.WriteAllText(Path.Combine(folder, ModList.CodeManifestFile), manifestNode.ToJsonString());

        var assemblyBuilder = new PersistedAssemblyBuilder(new AssemblyName(probeAssemblyName), typeof(object).Assembly);
        var moduleBuilder = assemblyBuilder.DefineDynamicModule(probeAssemblyName);
        var typeBuilder = moduleBuilder.DefineType(
            probeTypeName,
            TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class,
            typeof(object),
            [typeof(IMod)]);
        typeBuilder.DefineDefaultConstructor(MethodAttributes.Public);
        var initMethod = typeBuilder.DefineMethod(
            nameof(IMod.Initialize),
            MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
            typeof(void),
            [typeof(ModContext)]);
        initMethod.GetILGenerator().Emit(OpCodes.Ret);
        typeBuilder.CreateType();
        assemblyBuilder.Save(Path.Combine(folder, $"{probeAssemblyName}.dll"));

        string modFilePath = Path.Combine(folder, "PlayableHivers.mod");
        FcsWriter.WriteFile(new FcsFile { Author = "PlayableHivers", Description = "Real Workshop ModHost probe", NextId = 10 }, modFilePath);
        return new ModInfo("PlayableHivers", modFilePath, ModSource.Local);
    }

    sealed record OrderValidationResult(
        DatabaseParitySnapshot Snapshot,
        HashSet<string> ReachableCreationRaces);
}
