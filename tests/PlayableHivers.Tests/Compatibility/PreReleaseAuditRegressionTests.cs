using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using Meitou.Game.Ui;
using Meitou.Simulation;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD regressions for the pre-release adversarial audit findings
/// (B-1, B-2, H-1, H-2, H-4, H-5, M-1, M-4, M-5, M-6, M-7).
/// </summary>
[Collection("HarmonyTests")]
public sealed class PreReleaseAuditRegressionTests
{
    const string UnitedCitiesFactionId = "29109-rebirth.mod";
    const string DustBanditsFactionId = "100-rebirth.mod";
    const string SavageHiveFactionId = "2759716-Hiver Expansion.mod";
    const string WesternHiveFactionId = HiveLineageRegistry.WesternHiveFactionId;
    const string GenericHiveRecruitDialogueId = "79-PlayableHivers.mod";
    const string PearlHiveWorkerId = "5007282-Pearl Hive.mod";
    const string PearlHiveSoldierId = "5007286-Pearl Hive.mod";
    const string PearlHivePrinceId = "5007287-Pearl Hive.mod";
    const string DarkHiveQueenSourceId = "5007287-Dark Hive.mod";
    const string NorthernHiveWorkerId = "11-Northern Hive Race.mod";
    const string NorthernHiveSoldierId = "12-Northern Hive Race.mod";
    const string NorthernHivePrinceId = "14-Northern Hive Race.mod";
    const string NorthernHiveQueenId = "13-Northern Hive Race.mod";
    const string NorthernHivePraetorianId = "10-Northern Hive Race Praetorian.mod";

    [Fact]
    public void TryGetNpcHiveDoesNotMisclassifyNonHiveFactionVanillaHivers()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        vanilla.Records.Add(new FcsRecord { StringId = WesternHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Western Hive" });
        vanilla.Records.Add(new FcsRecord { StringId = UnitedCitiesFactionId, RecordType = FcsRecordType.Faction, Name = "United Cities" });
        vanilla.Records.Add(new FcsRecord { StringId = DustBanditsFactionId, RecordType = FcsRecordType.Faction, Name = "Dust Bandits" });
        vanilla.Records.Add(new FcsRecord { StringId = SavageHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Savage Hive" });
        var db = harness.Load(("vanilla.mod", vanilla));

        HiveLineageRegistry.BindRuntime(new HiveLineageData());
        try
        {
            var relations = FactionRelations.Build(db);
            int westernIndex = relations.IndexOf(WesternHiveFactionId);
            int ucIndex = relations.IndexOf(UnitedCitiesFactionId);
            int dustIndex = relations.IndexOf(DustBanditsFactionId);
            int savageIndex = relations.IndexOf(SavageHiveFactionId);

            // Actual Western Hive faction member is recognized.
            Assert.True(HiveLineageRegistry.TryGetNpcHive(relations, westernIndex, HiveLineageRegistry.VanillaHiveWorkerId, out var hive));
            Assert.Equal(HiveId.Western, hive);

            // Non-Hive factions using vanilla Hiver races MUST NOT be misclassified as Western Hive NPCs.
            Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, ucIndex, HiveLineageRegistry.VanillaHiveWorkerId, out _));
            Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, dustIndex, HiveLineageRegistry.VanillaHiveSoldierId, out _));
            Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, ucIndex, HiveLineageRegistry.VanillaHivePrinceId, out _));
            Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, savageIndex, HiveLineageRegistry.VanillaHiveWorkerId, out _));

            // Synthetic callers passing relations == null still resolve via race fallback.
            Assert.True(HiveLineageRegistry.TryGetNpcHive(relations: null, -1, HiveLineageRegistry.VanillaHiveWorkerId, out var fallbackHive));
            Assert.Equal(HiveId.Western, fallbackHive);
        }
        finally
        {
            HiveLineageRegistry.BindRuntime(new HiveLineageData());
        }
    }

    [Fact]
    public void DialogueCompatDoesNotAttachGenericRecruitmentToNonHiveFactionOrExcludedSharedPackages()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();

        vanilla.Records.Add(new FcsRecord { StringId = WesternHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Western Hive" });
        vanilla.Records.Add(new FcsRecord { StringId = UnitedCitiesFactionId, RecordType = FcsRecordType.Faction, Name = "United Cities" });

        const string PureHivePkg = "80001-test.mod";
        const string UcSharedPkg = "80002-test.mod";
        const string UniqueSharedPkg = "80003-test.mod";

        vanilla.Records.Add(new FcsRecord { StringId = PureHivePkg, RecordType = FcsRecordType.DialoguePackage, Name = "Pure Hive Drone Pkg" });
        vanilla.Records.Add(new FcsRecord { StringId = UcSharedPkg, RecordType = FcsRecordType.DialoguePackage, Name = "UC Guard Shared Pkg" });
        vanilla.Records.Add(new FcsRecord { StringId = UniqueSharedPkg, RecordType = FcsRecordType.DialoguePackage, Name = "Unique Non-Hiver Shared Pkg" });

        // Character 1: Western Hive faction drone with PureHivePkg
        var whDrone = new FcsRecord { StringId = "80010-test.mod", RecordType = FcsRecordType.Character, Name = "Western Drone" };
        whDrone.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        whDrone.References["faction"] = [new FcsReference(WesternHiveFactionId, 0, 0, 0)];
        whDrone.References["dialogue package"] = [new FcsReference(PureHivePkg, 0, 0, 0)];
        vanilla.Records.Add(whDrone);

        // Character 2: United Cities Hiver guard sharing UcSharedPkg
        var ucGuard = new FcsRecord { StringId = "80011-test.mod", RecordType = FcsRecordType.Character, Name = "UC Samurai Hiver" };
        ucGuard.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 100, 0, 0)];
        ucGuard.References["faction"] = [new FcsReference(UnitedCitiesFactionId, 0, 0, 0)];
        ucGuard.References["dialogue package"] = [new FcsReference(UcSharedPkg, 0, 0, 0)];
        vanilla.Records.Add(ucGuard);

        // Character 3: Western Hive drone + non-Hiver unique boss sharing UniqueSharedPkg
        var whDroneShared = new FcsRecord { StringId = "80012-test.mod", RecordType = FcsRecordType.Character, Name = "Western Drone Shared" };
        whDroneShared.References["race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 100, 0, 0)];
        whDroneShared.References["faction"] = [new FcsReference(WesternHiveFactionId, 0, 0, 0)];
        whDroneShared.References["dialogue package"] = [new FcsReference(UniqueSharedPkg, 0, 0, 0)];
        vanilla.Records.Add(whDroneShared);

        var uniqueGreenlander = new FcsRecord { StringId = "80013-test.mod", RecordType = FcsRecordType.Character, Name = "Boss Greenlander" };
        uniqueGreenlander.Bools["unique"] = true;
        uniqueGreenlander.References["race"] = [new FcsReference("10-gamedata.base", 100, 0, 0)];
        uniqueGreenlander.References["dialogue package"] = [new FcsReference(UniqueSharedPkg, 0, 0, 0)];
        vanilla.Records.Add(uniqueGreenlander);

        var ph = CompatTestHarness.BuildPlayableHiversStub();
        ph.Records.Add(new FcsRecord { StringId = GenericHiveRecruitDialogueId, RecordType = FcsRecordType.Dialogue, Name = "Generic Hive Recruit" });

        var db = harness.Load(("vanilla.mod", vanilla), ("PlayableHivers.mod", ph));
        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        Assert.Contains(db.Find(PureHivePkg)!.GetReferences("dialogs"),
            r => r.TargetStringId == GenericHiveRecruitDialogueId);
        Assert.DoesNotContain(db.Find(UcSharedPkg)!.GetReferences("dialogs"),
            r => r.TargetStringId == GenericHiveRecruitDialogueId);
        Assert.DoesNotContain(db.Find(UniqueSharedPkg)!.GetReferences("dialogs"),
            r => r.TargetStringId == GenericHiveRecruitDialogueId);
    }

    [Fact]
    public void DisabledExternalHiveAndUnclonedPearlExecutorNeverMutateExternalSourceRaces()
    {
        using var harness = new CompatTestHarness();
        var pearlMod = BuildPearlHiveMod();
        var jhmMod = BuildJustAHiverMod();
        var uweMod = BuildMinimalUweMod();

        // Case 1: EnablePearlCompat = false -> zero edits to ANY Pearl Hive source race.
        var dbDisabled = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearlMod),
            ("Just a Hiver Mod.mod", jhmMod),
            ("Universal Wasteland Expansion.mod", uweMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var runDisabled = CompatTestHarness.RunDataPhase(
            dbDisabled,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.EnablePearlCompat)] = false,
                [nameof(HiveSettings.ExtendUweMechanicsToExternalHives)] = true,
            });
        Assert.Empty(runDisabled.Errors);
        Assert.False(HiveLineageRegistry.ForDatabase(dbDisabled).IsHiveEnabled(HiveId.Pearl));

        foreach (string sourceId in new[] { PearlHiveWorkerId, PearlHiveSoldierId, PearlHivePrinceId, HiveLineageRegistry.PearlExecutorRaceId })
        {
            Assert.False(runDisabled.Edits.ContainsKey(sourceId),
                $"Disabled external mod source race {sourceId} was mutated by Playable Hivers!");
        }

        // Case 2: EnablePearlCompat = true WITHOUT Pearl Hive Praetorian.mod:
        // - Unplayable NPC PearlExecutorRaceId (standalone Pearl Hive without UHM) stays unmutated.
        // - Playable PearlExecutorRaceId (unlocked by UHM) is included in playable Soldier lists so equipment slots reconcile cleanly.
        var pearlModNpcExec = BuildPearlHiveMod();
        pearlModNpcExec.Records.Single(r => r.StringId == HiveLineageRegistry.PearlExecutorRaceId).Bools["playable"] = false;
        var dbEnabledNpc = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearlModNpcExec),
            ("Just a Hiver Mod.mod", jhmMod),
            ("Universal Wasteland Expansion.mod", uweMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var runEnabledNpc = CompatTestHarness.RunDataPhase(
            dbEnabledNpc,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.EnablePearlCompat)] = true,
                [nameof(HiveSettings.ExtendUweMechanicsToExternalHives)] = true,
            });
        Assert.Empty(runEnabledNpc.Errors);
        Assert.True(HiveLineageRegistry.ForDatabase(dbEnabledNpc).TryGetPlayableHive(HiveLineageRegistry.PearlExecutorRaceId, out var pearlHive));
        Assert.Equal(HiveId.Pearl, pearlHive);
        Assert.False(runEnabledNpc.Edits.ContainsKey(HiveLineageRegistry.PearlExecutorRaceId),
            "Unplayable NPC PearlExecutorRaceId source RACE record was mutated by Playable Hivers!");
    }

    [Fact]
    public void HiverShellAllowsSoldiersAndCustomSoldierHelmetsWhileExcludingMixedHelmets()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        var jhm = BuildJustAHiverMod();

        // Add a custom Soldier/Praetorian-only helmet referencing Southern Soldier & Southern Praetorian.
        const string CustomSoldierHelmId = "90001-custom.mod";
        var soldierHelm = new FcsRecord { StringId = CustomSoldierHelmId, RecordType = FcsRecordType.Armour, Name = "Custom Soldier Plate Helm" };
        soldierHelm.Ints["slot"] = 3;
        soldierHelm.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, 0, 0, 0),
        ];
        he.Records.Add(soldierHelm);

        // Also add a normal mixed helmet allowing Greenlander + Soldier (must exclude Soldiers/Praetorians).
        const string MixedHelmId = "90002-custom.mod";
        var mixedHelm = new FcsRecord { StringId = MixedHelmId, RecordType = FcsRecordType.Armour, Name = "Mixed Helmet" };
        mixedHelm.Ints["slot"] = 3;
        mixedHelm.References["races"] =
        [
            new FcsReference("10-gamedata.base", 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
        ];
        he.Records.Add(mixedHelm);

        var db = harness.Load(
            ("vanilla.mod", vanilla),
            (HivesExpanded.ModFileName, he),
            ("Just a Hiver Mod.mod", jhm),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // Soldiers & Praetorians unlock no hats = false for Hiver Shell.
        Assert.False(db.Find(HiveLineageRegistry.VanillaHiveSoldierId)!.GetBool("no hats", false));
        Assert.False(db.Find(HiverRaceRegistry.SouthernSoldierId)!.GetBool("no hats", false));
        Assert.False(db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("no hats", false));

        // Custom Soldier/Praetorian-only helmet stays preserved!
        var soldierHelmRaces = db.Find(CustomSoldierHelmId)!.GetReferences("races").Select(r => r.TargetStringId).ToList();
        Assert.Contains(HiverRaceRegistry.SouthernSoldierId, soldierHelmRaces);
        Assert.Contains(HiverRaceRegistry.SouthernPraetorianId, soldierHelmRaces);

        // Mixed helmet excludes Soldiers under Hiver Shell rules.
        var mixedHelmRaces = db.Find(MixedHelmId)!.GetReferences("races").Select(r => r.TargetStringId).ToList();
        Assert.DoesNotContain(HiverRaceRegistry.SouthernSoldierId, mixedHelmRaces);
    }

    [Fact]
    public void DarkHiveBirthingCorruptedQueenNameNormalizedDirectlyInPlace()
    {
        using var harness = new CompatTestHarness();
        var darkMod = new FcsFile { Author = "test", NextId = 1 };
        darkMod.Records.Add(MakeRace(DarkHiveQueenSourceId, "Dark Hive DQuen", playable: false, hungerRate: 0f, minSpeed: 20, maxSpeed: 30));

        var badMod = new FcsFile { Author = "test", NextId = 1 };
        badMod.Records.Add(new FcsRecord { StringId = "5009999-DarkHiveBirthing.mod", RecordType = FcsRecordType.Dialogue, Name = "DarkHiveBirthing" });

        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("Dark Hive.mod", darkMod),
            ("DarkHiveBirthing.mod", badMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Contains(run.Errors, e => e.Contains("DarkHiveBirthing.mod", StringComparison.Ordinal));

        var darkQueen = db.Find(DarkHiveQueenSourceId);
        Assert.NotNull(darkQueen);
        Assert.Equal("Dark Hive Queen", darkQueen!.Name);
    }

    [Fact]
    public void HiverRaceDataPopulateEnsuresPositiveQueenHungerRateWhenBaseSourceIsZero()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var baseQueen = vanilla.Records.First(r => r.StringId == "57335-Newwworld.mod");
        baseQueen.Floats["hunger rate"] = 0f;

        var db = harness.Load(
            ("vanilla.mod", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var queen = db.Find(queenId)!;
            Assert.True(queen.GetBool("is robot", false));
            Assert.Equal(3.0f, queen.GetFloat("hunger rate", 0f), precision: 2);
        }
    }

    [Fact]
    public void QueenRetextureMeshAndHeadBorrowRespectsToggleAndPreservesHeadsWhenDonorListEmpty()
    {
        using var harness = new CompatTestHarness();
        var qr = new FcsFile { Author = "test", NextId = 1 };

        // Donor Southern Queen has meshes + male head, but EMPTY heads female (M-4 empty-donor guard).
        var southDonor = MakeRace(QueenRetexture.SouthernQueenId, "Southern Queen Donor", playable: false, hungerRate: 3f, minSpeed: 60, maxSpeed: 90);
        southDonor.Filenames["male mesh"] = "data/character/meshes/qr_south_queen.mesh";
        southDonor.References["heads male"] = [new FcsReference("91001-qr.mod", 0, 0, 0)];
        qr.Records.Add(southDonor);
        var deadDonor = MakeRace(QueenRetexture.DeadhiveQueenId, "Fog Queen Donor", playable: false, hungerRate: 3f, minSpeed: 60, maxSpeed: 90);
        qr.Records.Add(deadDonor);

        var vanilla = CompatTestHarness.BuildVanillaBase();
        var baseQueen = vanilla.Records.First(r => r.StringId == "57335-Newwworld.mod");
        baseQueen.References["heads female"] = [new FcsReference("91002-base.mod", 0, 0, 0)];

        // Case 1: UseAlternateQueenMeshes = true -> copies male mesh + male head, preserves existing female head!
        var dbOn = harness.Load(
            ("vanilla.mod", vanilla),
            ("QueenRetexture.mod", qr),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runOn = CompatTestHarness.RunDataPhase(
            dbOn,
            userSettings: new Dictionary<string, bool> { [nameof(HiveSettings.UseAlternateQueenMeshes)] = true });
        Assert.Empty(runOn.Errors);

        var southQueenOn = dbOn.Find(HiverRaceRegistry.SouthernQueenId)!;
        Assert.Equal("data/character/meshes/qr_south_queen.mesh", southQueenOn.GetPath("male mesh"));
        Assert.Contains(southQueenOn.GetReferences("heads male"), r => r.TargetStringId == "91001-qr.mod");
        Assert.Contains(southQueenOn.GetReferences("heads female"), r => r.TargetStringId == "57337-Newwworld.mod");

        // Case 2: UseAlternateQueenMeshes = false -> keeps vanilla mesh, does not borrow QR mesh/head.
        var dbOff = harness.Load(
            ("vanilla.mod", vanilla),
            ("QueenRetexture.mod", qr),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runOff = CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { [nameof(HiveSettings.UseAlternateQueenMeshes)] = false });
        Assert.Empty(runOff.Errors);

        var southQueenOff = dbOff.Find(HiverRaceRegistry.SouthernQueenId)!;
        Assert.NotEqual("data/character/meshes/qr_south_queen.mesh", southQueenOff.GetPath("male mesh"));
        Assert.DoesNotContain(southQueenOff.GetReferences("heads male"), r => r.TargetStringId == "91001-qr.mod");
    }

    [Fact]
    public void OffspringHubResolvesDeterministicallyByModIdAndDependentFailedUnregisters()
    {
        var mod = new PlayableHiversMod();
        var observerOrder = new List<string>();

        mod.Offspring.Register(
            "z-bridge",
            new TestOffspringProvider("z-char", suppressKo: false),
            new TestOffspringObserver(() => observerOrder.Add("z-bridge")));
        mod.Offspring.Register(
            "a-bridge",
            new TestOffspringProvider("a-char", suppressKo: true),
            new TestOffspringObserver(() => observerOrder.Add("a-bridge")));

        var first = mod.Offspring.ResolveSpawn(HiverRaceRegistry.WesternQueenId, BirthKind.Worker);
        Assert.Equal("a-char", first.CharacterId);
        Assert.True(first.SuppressTimedNewbornKnockOut);

        using var testWorld = new MeitouTestWorld();
        mod.Offspring.NotifySpawned(testWorld.World, new CharacterId(1, 0), HiverRaceRegistry.WesternQueenId, BirthKind.Worker);
        Assert.Equal(["a-bridge", "z-bridge"], observerOrder);

        mod.DependentFailed("a-bridge");
        var afterFail = mod.Offspring.ResolveSpawn(HiverRaceRegistry.WesternQueenId, BirthKind.Worker);
        Assert.Equal("z-char", afterFail.CharacterId);
        Assert.False(afterFail.SuppressTimedNewbornKnockOut);
    }

    [Fact]
    public void CompatEditSessionTryRunPassIsolatesThrowingPass()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(("vanilla.mod", CompatTestHarness.BuildVanillaBase()));
        var logs = new List<string>();
        var errors = new List<string>();
        var session = new CompatEditSession(
            "playable-hivers",
            db,
            id => new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Flags = 1 },
            (id, type, name) => new FcsRecord { StringId = id, RecordType = type, Name = name },
            logs.Add,
            errors.Add,
            userSettings: UserSettingsSnapshot.FromDictionary(null));

        bool secondPassRan = false;
        session.TryRunPass("BrokenPass", static () => throw new InvalidOperationException("boom"));
        session.TryRunPass("HealthyPass", () => secondPassRan = true);

        Assert.True(secondPassRan);
        Assert.Single(errors);
        Assert.Contains("BrokenPass", errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void UweOptOutPreservesStandaloneNorthernHiveGasAndCosmetics()
    {
        using var harness = new CompatTestHarness();
        var northernMod = new FcsFile { Author = "test", NextId = 1 };
        var northernSoldier = MakeRace(NorthernHiveSoldierId, "Northern Hive Soldier", playable: false, hungerRate: 0.6f, minSpeed: 60, maxSpeed: 100);
        northernSoldier.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        northernSoldier.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        northernSoldier.References["AI Goals"] = [new FcsReference("12607-gamedata.base", 1, 100, 0)];
        northernSoldier.References["animation files"] = [new FcsReference(UniversalWastelandExpansionCompat.LeisureAnimationFileId, 0, 0, 0)];
        northernMod.Records.Add(northernSoldier);
        northernMod.Records.Add(MakeRace(NorthernHiveWorkerId, "Northern Hive Worker", playable: false, hungerRate: 0.6f, minSpeed: 60, maxSpeed: 100));
        northernMod.Records.Add(MakeRace(NorthernHivePrinceId, "Northern Hive Prince", playable: false, hungerRate: 0.6f, minSpeed: 60, maxSpeed: 100));
        northernMod.Records.Add(MakeRace(NorthernHiveQueenId, "Northern Hive Queen", playable: false, hungerRate: 3f, minSpeed: 60, maxSpeed: 90));
        northernMod.Records.Add(MakeRace(NorthernHivePraetorianId, "Northern Hive Praetorian", playable: false, hungerRate: 1.5f, minSpeed: 60, maxSpeed: 90));

        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("Northern Hive Race.mod", northernMod),
            ("Universal Wasteland Expansion.mod", BuildMinimalUweMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUweGasImmunity)] = false,
                [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
            });
        Assert.Empty(run.Errors);

        var soldier = db.Find(NorthernHiveSoldierId)!;
        var raceData = RaceData.From(soldier, db);
        Assert.True(raceData.ImmuneTo(WeatherAffecting.Gas),
            "Disabling UWE Gas immunity stripped standalone Northern Hive Race.mod's authored Gas immunity!");
        Assert.Contains(soldier.GetReferences("AI Goals"), r => r.TargetStringId == "12607-gamedata.base");
    }

    [Fact]
    public void PlayableHiversStandardizeHealCrippledLegsAiGoal()
    {
        using var harness = new CompatTestHarness();
        var northernMod = new FcsFile { Author = "test", NextId = 1 };
        northernMod.Records.Add(MakeRace(NorthernHiveWorkerId, "Northern Hive Worker", playable: false, hungerRate: 0.6f, minSpeed: 60, maxSpeed: 100));
        northernMod.Records.Add(MakeRace(NorthernHiveSoldierId, "Northern Hive Soldier", playable: false, hungerRate: 0.6f, minSpeed: 60, maxSpeed: 100));
        northernMod.Records.Add(MakeRace(NorthernHivePrinceId, "Northern Hive Prince", playable: false, hungerRate: 0.6f, minSpeed: 60, maxSpeed: 100));

        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("Northern Hive Race.mod", northernMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        foreach (string raceId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            NorthernHiveWorkerId,
            NorthernHiveSoldierId,
            NorthernHivePrinceId,
        })
        {
            var goals = db.Find(raceId)!.GetReferences("AI Goals");
            Assert.Contains(goals, r => r.TargetStringId == CompatTestHarness.HealLegsGoalId);
        }
    }

    [Fact]
    public void AllHiversTestStartAssignsDeterministicCharacterIdsAcrossModChanges()
    {
        using var harness = new CompatTestHarness();
        var dbBase = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runBase = CompatTestHarness.RunDataPhase(dbBase);
        Assert.Empty(runBase.Errors);

        var dbWithExtras = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            ("Pearl Hive.mod", BuildPearlHiveMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runWithExtras = CompatTestHarness.RunDataPhase(dbWithExtras);
        Assert.Empty(runWithExtras.Errors);

        static string FindTestCharIdForRace(GameDatabase db, string raceId) =>
            db.OfType(FcsRecordType.Character)
                .Single(c => c.StringId.EndsWith("-PlayableHivers.mod", StringComparison.Ordinal)
                    && int.TryParse(c.StringId.Split('-')[0], out int num) && num >= 260
                    && c.GetReferences("race").Any(r => r.TargetStringId == raceId))
                .StringId;

        Assert.Equal(
            FindTestCharIdForRace(dbBase, HiverRaceRegistry.SouthernWorkerId),
            FindTestCharIdForRace(dbWithExtras, HiverRaceRegistry.SouthernWorkerId));
        Assert.Equal(
            FindTestCharIdForRace(dbBase, HiverRaceRegistry.DeadhiveQueenId),
            FindTestCharIdForRace(dbWithExtras, HiverRaceRegistry.DeadhiveQueenId));
    }

    [Fact]
    public void QueenBirthUiHidesGiveBirthVerbForDeadPlayerQueen()
    {
        var settings = new HiveSettings();
        var bridge = new SettingsBridge(settings);
        var birthUi = new QueenBirthUi(bridge, PlayableHiversTranslator.English, new OffspringHub());
        var uiHost = new UiHost();
        using var registration = uiHost.Register(birthUi);

        var db = new GameDatabase();
        db.Change(new FcsRecord { RecordType = FcsRecordType.Race, StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" }, "PlayableHivers.mod");
        var appearance = new CharacterAppearance { Race = db.Find(HiverRaceRegistry.WesternQueenId)! };

        using var testWorld = new MeitouTestWorld(publishSnapshots: true);
        var queen = testWorld.SpawnPlayer(
            "Dead Western Queen",
            new Vector3(10f, 0f, 10f),
            race: new RaceData { StringId = HiverRaceRegistry.WesternQueenId, Name = "Hive Queen" },
            appearance: appearance,
            isDead: true);

        testWorld.RunTicks(1);
        var queenSnapshot = testWorld.World.Snapshot!.Characters.Single(c => c.Id == queen.Id);

        var menuContext = new UiMenuContext(
            queenSnapshot,
            [queen.Id],
            Vector2.Zero,
            static () => false,
            () => testWorld.World.Tick,
            static _ => { });

        Assert.Empty(uiHost.CharacterMenuVerbs(menuContext));
    }

    static FcsFile BuildPearlHiveMod()
    {
        var mod = new FcsFile { Author = "test", NextId = 1 };
        mod.Records.Add(MakeRace(PearlHiveWorkerId, "Pearl Hive Worker", playable: true, hungerRate: 0.5f, minSpeed: 60, maxSpeed: 100));
        mod.Records.Add(MakeRace(PearlHiveSoldierId, "Pearl Hive Soldier", playable: true, hungerRate: 0.5f, minSpeed: 60, maxSpeed: 100));
        mod.Records.Add(MakeRace(PearlHivePrinceId, "Pearl Hive Prince", playable: true, hungerRate: 0.5f, minSpeed: 60, maxSpeed: 100));
        mod.Records.Add(MakeRace(HiveLineageRegistry.PearlExecutorRaceId, "Pearl Hive Executor", playable: true, hungerRate: 1.0f, minSpeed: 60, maxSpeed: 110));
        return mod;
    }

    static FcsFile BuildJustAHiverMod()
    {
        var mod = new FcsFile { Author = "test", NextId = 1 };
        var shell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = 3;
        shell.References["races"] = [new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0)];
        mod.Records.Add(shell);

        var queen = new FcsRecord { StringId = "57335-Newwworld.mod", RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        queen.References["natural armour"] = [new FcsReference(CompatRaceMechanics.HiverShellId, 0, 0, 0)];
        mod.Records.Add(queen);
        return mod;
    }

    static FcsFile BuildMinimalUweMod()
    {
        var mod = new FcsFile { Author = "test", NextId = 1 };
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.LeisureAnimationFileId, RecordType = FcsRecordType.AnimationFile, Name = "UWE Leisure" });
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.GetOutOfBedGoalId, RecordType = FcsRecordType.AiTask, Name = "GetOutOfBed" });
        return mod;
    }

    static FcsRecord MakeRace(string id, string name, bool playable, float hungerRate, int minSpeed, int maxSpeed)
    {
        var race = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        race.Bools["playable"] = playable;
        race.Floats["hunger rate"] = hungerRate;
        race.Ints["speed min skill"] = minSpeed;
        race.Ints["speed max skill"] = maxSpeed;
        race.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        return race;
    }

    sealed class TestOffspringProvider(string id, bool suppressKo) : IOffspringProvider
    {
        public string? TryOverrideCharacterId(string queenRaceId, BirthKind kind) => id;
        public bool SuppressTimedNewbornKnockOut => suppressKo;
    }

    sealed class TestOffspringObserver(Action onSpawned) : INewbornBirthObserver
    {
        public void OnNewbornSpawned(World world, CharacterId newborn, string queenRaceId, BirthKind kind) => onSpawned();
    }
}
