using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD regression suite covering the 16-Hive compatibility sweep fixes:
/// standalone UHM HE Praetorians (#1), ACP armour override toggle (#2/#11), per-caste/owning-mod
/// exclusion propagation (#3), Pearl Hive Executor playable inclusion (#4), Dark Queen heal stat (#5),
/// QueenRetexture QUEENIE dialogue gating (#6), Hive Life faction/squad recruitment (#7),
/// UWE shopkeeper reject/welcome external parity (#8), Pearl Hive caste-template allowlist (#10),
/// UHM Praetorian HP preservation for Northern Titan &amp; UWE Southern (#12), external/UWE Hive starts (#13),
/// correlated lineage RaceGroup unification + missing-caste dynamic creation + non-Hive faction guard +
/// phantom-stub HasRace + PraetorianFix scope + newborn dialogue/personality + AI goal 96153 + stat sanitization (#15),
/// and low-severity hardening (L-1..L-6).
/// </summary>
[Collection("HiveLineageRuntime")]
public sealed class SweepFixesRegressionTests
{
    static FcsRecord MakeRace(
        string id,
        string name,
        bool playable = true,
        bool noHats = false,
        bool noShirts = false,
        bool noShoes = true,
        bool isRobot = false,
        string mesh = @".\data\character\meshes\stick_person\Stick_person2.mesh",
        string editorLimits = @".\data\editor\editor_data_stick_people.xml")
    {
        var rec = new FcsRecord { RecordType = FcsRecordType.Race, StringId = id, Name = name };
        rec.Bools["playable"] = playable;
        rec.Bools["no hats"] = noHats;
        rec.Bools["no shirts"] = noShirts;
        rec.Bools["no shoes"] = noShoes;
        rec.Bools["is robot"] = isRobot;
        rec.Floats["hunger rate"] = isRobot ? 0f : 1.0f;
        rec.Floats["heal rate"] = 1.0f;
        rec.Floats["bleed rate"] = 0.3f;
        rec.Floats["max blood"] = 75f;
        rec.Floats["min blood"] = 50f;
        rec.Ints["speed min skill"] = 60;
        rec.Ints["speed max skill"] = 90;
        rec.Ints["heal stat"] = (int)StatsEnumerated.HiveMedic;
        rec.Filenames["male mesh"] = mesh;
        rec.Filenames["editor limits"] = editorLimits;
        rec.References["combat anatomy"] =
        [
            new FcsReference("32-gamedata.quack", 80, 100, 0),
            new FcsReference("101-gamedata.quack", 140, 100, 0),
            new FcsReference("100-gamedata.quack", 60, 100, 0),
            new FcsReference("28-gamedata.quack", 80, 100, 0),
            new FcsReference("29-gamedata.quack", 40, 100, 0),
            new FcsReference("30-gamedata.quack", 80, 100, 0),
            new FcsReference("31-gamedata.quack", 80, 100, 0),
        ];
        return rec;
    }

    static FcsRecord MakePraetorianAnatomy(FcsRecord race, int head, int chest, int stomach, int arms, int legs)
    {
        race.References["combat anatomy"] =
        [
            new FcsReference("32-gamedata.quack", 80, head, 0),
            new FcsReference("101-gamedata.quack", 140, chest, 0),
            new FcsReference("100-gamedata.quack", 60, stomach, 0),
            new FcsReference("28-gamedata.quack", 80, arms, 0),
            new FcsReference("29-gamedata.quack", 40, arms, 0),
            new FcsReference("30-gamedata.quack", 80, legs, 0),
            new FcsReference("31-gamedata.quack", 80, legs, 0),
        ];
        return race;
    }

    static FcsRecord MakeArmour(string id, string name, int slot, string mesh = "")
    {
        var rec = new FcsRecord { RecordType = FcsRecordType.Armour, StringId = id, Name = name };
        rec.Ints["slot"] = slot;
        if (mesh.Length > 0)
            rec.Filenames["mesh"] = mesh;
        return rec;
    }

    [Fact]
    public void StandaloneUhmRegistersBuiltInPraetoriansTrimsNameAndPreservesSaves()
    {
        using var harness = new CompatTestHarness();
        var uhm = new FcsFile { Author = "UHM", NextId = 400 };
        var westPrae = MakePraetorianAnatomy(
            MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Hive Praetorian", noHats: false,
                editorLimits: "./mods/Ultimate Hive Mod/Character/editor/editor_data_stick_praetorian.xml"),
            300, 250, 250, 250, 250);
        var southPrae = MakePraetorianAnatomy(
            MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Southern Hive Praetorian", noHats: false,
                editorLimits: "./mods/Ultimate Hive Mod/Character/editor/editor_data_stick_praetorian.xml"),
            300, 250, 250, 250, 250);
        var deadPrae = MakePraetorianAnatomy(
            MakeRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Dead Hive Praetorian ", noHats: false,
                editorLimits: "./mods/Ultimate Hive Mod/Character/editor/editor_data_stick_praetorian.xml"),
            250, 200, 200, 200, 200);
        uhm.Records.Add(westPrae);
        uhm.Records.Add(southPrae);
        uhm.Records.Add(deadPrae);

        var uhmDeadGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = HiveLineageRegistry.UhmDeadhiveGroupId, Name = "Deadhive" };
        uhmDeadGroup.References["races"] = [new FcsReference(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, 0, 0, 0)];
        uhm.Records.Add(uhmDeadGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        Assert.True(HivesExpanded.IsPresent(db));
        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.True(lineages.HasPraetorian(HiveId.Western));
        Assert.True(lineages.HasPraetorian(HiveId.Southern));
        Assert.True(lineages.HasPraetorian(HiveId.Deadhive));

        Assert.NotNull(db.Find(HivesExpanded.WesternPraetorianSpawnCharId));
        Assert.NotNull(db.Find(HivesExpanded.SouthernPraetorianSpawnCharId));
        Assert.NotNull(db.Find(HivesExpanded.DeadhivePraetorianSpawnCharId));

        // Deadhive Praetorian added to canonical 44-PlayableHivers.mod, trailing space trimmed (L-1),
        // and external FCS no hats = false preserved when no Hiver headgear override is active.
        var deadGroup = db.Find(HiveLineageRegistry.DeadhiveGroupId)!;
        Assert.Contains(deadGroup.GetReferences("races"), r => r.TargetStringId == HiverRaceRegistry.HivesExpandedDeadhivePraetorianId);
        Assert.Equal("Dead Hive Praetorian", db.Find(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId)!.Name);
        Assert.False(db.Find(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId)!.GetBool("no hats", true));

        // SavedHiverRecoveryRuntime must NOT demote saved Praetorians when standalone UHM is loaded.
        var saved = TestFixtures.CreateSavedCharacter("Big Guy", "71-PlayableHivers.mod", HiverRaceRegistry.HivesExpandedWesternPraetorianId);
        Assert.False(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(saved, db));
        Assert.Equal(HiverRaceRegistry.HivesExpandedWesternPraetorianId, saved.Appearance!.References["race"][0].TargetStringId);
    }

    [Fact]
    public void AcpArmourOverridesAreUndoneByDefaultAndPreservedWhenToggleIsOn()
    {
        using var harness = new CompatTestHarness();
        var baseFile = CompatTestHarness.BuildVanillaBase();
        var karuta = MakeArmour("2228-chris_r.mod", "Karuta Zukin", CompatRaceMechanics.HeadArmourSlot);
        karuta.References["races exclude"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0)];
        var kusari = MakeArmour("2229-chris_r.mod", "Kusari Zukin", CompatRaceMechanics.HeadArmourSlot);
        kusari.References["races exclude"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0)];
        baseFile.Records.Add(karuta);
        baseFile.Records.Add(kusari);

        var acp = new FcsFile { Author = "Anrhaa", NextId = 100 };
        var acpKaruta = MakeArmour("2228-chris_r.mod", "Karuta Zukin", CompatRaceMechanics.HeadArmourSlot);
        acpKaruta.Flags = 1;
        acpKaruta.References["races exclude"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
            new FcsReference("12-Ashen_Hive.mod", 0, 0, 0),
        ];
        acp.Records.Add(acpKaruta);

        var acpHePlate = MakeArmour("1535110-Hiver_Expansion.mod", "Hive Heavy Plate", 5, "HivePlateChest.mesh");
        acpHePlate.Flags = 0xC040;
        acpHePlate.References["races"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        acp.Records.Add(acpHePlate);

        var acpBoneArmour = MakeArmour("1535112-Hiver_Expansion.mod", "Bone Armor", 5);
        acpBoneArmour.Flags = 0xC040;
        acpBoneArmour.References["races"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        acp.Records.Add(acpBoneArmour);

        var acpBerserker = MakeArmour("88-Ultimate Hive Mod.mod", "Northern Hive Berserker Plate Armor", 5, "./mods/Ultimate Hive Mod/Items/Armour/Meshes/NorthernHiveBerserkerArmour.mesh");
        acpBerserker.Flags = 0xC040;
        acpBerserker.References["races"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        acp.Records.Add(acpBerserker);

        var uhm = new FcsFile { Author = "UHM", NextId = 100 };
        var uhmHePlate = MakeArmour("1535110-Hiver_Expansion.mod", "Hive Heavy Plate", 5, "HivePlateChest.mesh");
        uhmHePlate.References["races"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 0, 0, 0),
        ];
        uhm.Records.Add(uhmHePlate);

        var uhmBone = MakeArmour("1535112-Hiver_Expansion.mod", "Bone Armor", 5);
        uhmBone.References["races"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0)];
        uhm.Records.Add(uhmBone);

        var uhmBerserker = MakeArmour("88-Ultimate Hive Mod.mod", "Northern Hive Berserker Plate Armor", 5, "./mods/Ultimate Hive Mod/Items/Armour/Meshes/NorthernHiveBerserkerArmour.mesh");
        uhmBerserker.References["races"] = [new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0)];
        uhm.Records.Add(uhmBerserker);

        var visceral = new FcsFile { Author = "Visceral", NextId = 120 };
        visceral.Records.Add(MakeRace("12-Ashen_Hive.mod", "Visceral Hive Worker Drone"));
        visceral.Records.Add(MakeRace("11-Ashen_Hive.mod", "Visceral Hive Soldier Drone", noHats: true));
        visceral.Records.Add(MakeRace("10-Ashen_Hive.mod", "Visceral Hive Prince"));
        visceral.Records.Add(MakeRace("99-Ashen_Hive.mod", "Visceral Hive Queen", noShirts: false));
        var viscGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "28-Ashen_Hive.mod", Name = "Visceral Hive" };
        viscGroup.References["races"] =
        [
            new FcsReference("12-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("11-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("10-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("99-Ashen_Hive.mod", 0, 0, 0),
        ];
        visceral.Records.Add(viscGroup);

        // Default Off: ACP overrides undone
        var dbOff = harness.Load(
            ("gamedata.base", baseFile),
            (AnimationCollectionPackCompat.ModFileName, acp),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("Ashen_Hive.mod", visceral),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runOff = CompatTestHarness.RunDataPhase(dbOff);
        Assert.Empty(runOff.Errors);

        var settings = new HiveSettings();
        settings.ApplyAvailability(HiveLineageRegistry.ForDatabase(dbOff), false, false, false);
        Assert.True(settings.AnimationCollectionPackAvailable);
        Assert.False(settings.UseAcpArmourOverrides);

        Assert.False(RaceLimiter.Allows(dbOff.Find("1535110-Hiver_Expansion.mod")!, dbOff.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(dbOff.Find("1535110-Hiver_Expansion.mod")!, dbOff.Find("99-Ashen_Hive.mod")!));
        Assert.False(RaceLimiter.Allows(dbOff.Find("1535112-Hiver_Expansion.mod")!, dbOff.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(dbOff.Find("88-Ultimate Hive Mod.mod")!, dbOff.Find(HiveLineageRegistry.VanillaHivePrinceId)!));
        Assert.False(RaceLimiter.Allows(dbOff.Find("88-Ultimate Hive Mod.mod")!, dbOff.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.True(RaceLimiter.Allows(dbOff.Find("88-Ultimate Hive Mod.mod")!, dbOff.Find("11-Ashen_Hive.mod")!));
        // Queens only wear explicit Queen/AllHiver headgear (Hiver Shell unlocks Queens here) and stay excluded from human Zukin.
        Assert.False(RaceLimiter.Allows(dbOff.Find("2228-chris_r.mod")!, dbOff.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(dbOff.Find("2228-chris_r.mod")!, dbOff.Find("99-Ashen_Hive.mod")!));

        // Explicit On: ACP overrides preserved and propagated uniformly to Visceral Queen (99) too
        var dbOn = harness.Load(
            ("gamedata.base", baseFile),
            (AnimationCollectionPackCompat.ModFileName, acp),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("Ashen_Hive.mod", visceral),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var onSettings = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.UseAcpArmourOverrides)] = true,
        };
        var runOn = CompatTestHarness.RunDataPhase(dbOn, userSettings: onSettings);
        Assert.Empty(runOn.Errors);

        Assert.True(RaceLimiter.Allows(dbOn.Find("1535110-Hiver_Expansion.mod")!, dbOn.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.True(RaceLimiter.Allows(dbOn.Find("1535110-Hiver_Expansion.mod")!, dbOn.Find("99-Ashen_Hive.mod")!));
        Assert.True(RaceLimiter.Allows(dbOn.Find("1535112-Hiver_Expansion.mod")!, dbOn.Find("99-Ashen_Hive.mod")!));
        Assert.True(RaceLimiter.Allows(dbOn.Find("88-Ultimate Hive Mod.mod")!, dbOn.Find(HiveLineageRegistry.VanillaHivePrinceId)!));
        Assert.True(RaceLimiter.Allows(dbOn.Find("88-Ultimate Hive Mod.mod")!, dbOn.Find("99-Ashen_Hive.mod")!));
        Assert.False(RaceLimiter.Allows(dbOn.Find("2228-chris_r.mod")!, dbOn.Find(HiverRaceRegistry.WesternQueenId)!));
        Assert.False(RaceLimiter.Allows(dbOn.Find("2228-chris_r.mod")!, dbOn.Find("99-Ashen_Hive.mod")!));
    }

    [Fact]
    public void PartialSameModExclusionOnDifferentCasteDoesNotLeakSoldiersOrPraetorians()
    {
        using var harness = new CompatTestHarness();
        var baseFile = CompatTestHarness.BuildVanillaBase();
        var crabHelm = MakeArmour("64888-Newwworld.mod", "Crab Helmet", CompatRaceMechanics.HeadArmourSlot);
        crabHelm.References["races exclude"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0),
        ];
        baseFile.Records.Add(crabHelm);

        var dark = new FcsFile { Author = "Dark", NextId = 100 };
        dark.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker Drone"));
        dark.Records.Add(MakeRace("5007284-Dark Hive.mod", "Dark Hive Soldier Drone", noHats: true));
        dark.Records.Add(MakeRace("5007271-Dark Hive.mod", "Dark Hive Prince"));
        dark.Records.Add(MakeRace("5007285-Dark Hive.mod", "Dark Hive Praetorian", noHats: true));
        var darkCrab = MakeArmour("64888-Newwworld.mod", "Crab Helmet", CompatRaceMechanics.HeadArmourSlot);
        darkCrab.Flags = 1;
        darkCrab.References["races exclude"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        dark.Records.Add(darkCrab);

        var db = harness.Load(
            ("gamedata.base", baseFile),
            ("Dark Hive.mod", dark),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var mergedCrab = db.Find("64888-Newwworld.mod")!;
        Assert.False(RaceLimiter.Allows(mergedCrab, db.Find("5007284-Dark Hive.mod")!));
        Assert.False(RaceLimiter.Allows(mergedCrab, db.Find("5007285-Dark Hive.mod")!));
    }

    [Fact]
    public void PearlExecutorUnlockedByUhmIsFirstClassPlayableSoldierAndDarkQueenGetsHiveMedicHealStat()
    {
        using var harness = new CompatTestHarness();
        var pearl = new FcsFile { Author = "Pearl", NextId = 100 };
        pearl.Records.Add(MakeRace("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone"));
        pearl.Records.Add(MakeRace("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone", noHats: true));
        pearl.Records.Add(MakeRace("5007287-Pearl Hive.mod", "Pearl Hive Prince"));
        pearl.Records.Add(MakeRace(HiveLineageRegistry.PearlExecutorRaceId, "Pearl Hive Executor", playable: false, noHats: true, noShirts: true, isRobot: true));

        var uhm = new FcsFile { Author = "UHM", NextId = 100 };
        var uhmExec = MakeRace(HiveLineageRegistry.PearlExecutorRaceId, "Pearl Hive Executor", playable: true, noHats: false, noShirts: false, isRobot: true);
        uhmExec.Flags = 1;
        uhm.Records.Add(uhmExec);

        var dark = new FcsFile { Author = "Dark", NextId = 100 };
        dark.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker Drone"));
        dark.Records.Add(MakeRace("5007284-Dark Hive.mod", "Dark Hive Soldier Drone", noHats: true));
        dark.Records.Add(MakeRace("5007271-Dark Hive.mod", "Dark Hive Prince"));
        var darkQueen = MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", playable: false, isRobot: true);
        darkQueen.Ints["heal stat"] = (int)StatsEnumerated.SmithingWeapon; // 7 (upstream typo)
        dark.Records.Add(darkQueen);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearl),
            ("Dark Hive.mod", dark),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.Contains(HiveLineageRegistry.PearlExecutorRaceId, lineages.GetAllActivePlayableRaceIds());
        Assert.Contains(HiveLineageRegistry.PearlExecutorRaceId, lineages.GetAllPlayableSoldierAndPraetorianIds());
        Assert.False(db.Find(HiveLineageRegistry.PearlExecutorRaceId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiveLineageRegistry.PearlExecutorRaceId)!.GetBool("no shirts", true));

        // Dark Hive Queen preserves its authored robotic physiology by default (OrganicQueens = Off) and repairs
        // its invalid SmithingWeapon (7) heal stat typo to Robotics (6).
        var mergedDarkQueen = db.Find("5007287-Dark Hive.mod")!;
        Assert.True(mergedDarkQueen.GetBool("is robot", false));
        Assert.Equal((int)StatsEnumerated.Robotics, mergedDarkQueen.GetInt("heal stat", -1));
    }

    [Fact]
    public void QueenRetextureQueenieDialogueGatedToQueensAndTradeAndUweShopLinesStandardized()
    {
        using var harness = new CompatTestHarness();
        var qr = new FcsFile { Author = "QR", NextId = 5000000 };
        qr.Records.Add(MakeRace(HiverRaceRegistry.QueenRetextureSouthernQueenId, "Southern Hive Queen"));
        qr.Records.Add(MakeRace(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, "Dead Hive Queen"));
        var queenie = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "4999116-QueenRetexture.mod", Name = "DIALOGUE_LINE" };
        queenie.Strings["text0"] = "QUEENIE!";
        queenie.References["target race"] =
        [
            new FcsReference(HiverRaceRegistry.QueenRetextureSouthernQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, 0, 0, 0),
        ];
        qr.Records.Add(queenie);

        var uwe = new FcsFile { Author = "UWE", NextId = 5100000 };
        var uweReject = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "5061232-Universal Wasteland Expansion.mod", Name = "DIALOGUE_LINE" };
        uweReject.References["target race"] = [new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0)];
        uwe.Records.Add(uweReject);
        var uweWelcome = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "5063993-Universal Wasteland Expansion.mod", Name = "DIALOGUE_LINE" };
        uweWelcome.Strings["text0"] = "/RACENAMEHIVE/! Welcome /RACENAMEHIVE/!";
        uwe.Records.Add(uweWelcome);

        var pearl = new FcsFile { Author = "Pearl", NextId = 100 };
        pearl.Records.Add(MakeRace("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone"));
        pearl.Records.Add(MakeRace("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone", noHats: true));
        pearl.Records.Add(MakeRace("5007287-Pearl Hive.mod", "Pearl Hive Prince"));

        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { RecordType = FcsRecordType.DialogAction, StringId = "50-PlayableHivers.mod", Name = "Western Hive rejects other Hives" });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (QueenRetexture.ModFileName, qr),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            ("Pearl Hive.mod", pearl),
            ("PlayableHivers.mod", phStub));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // #6: QUEENIE! gated by Queen-only DC (400002, value0=1) and trade-allowed DC (400000, value0=0), and includes Western Queen (33)
        var mergedQueenie = db.Find("4999116-QueenRetexture.mod")!;
        Assert.Contains(mergedQueenie.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod" && r.Values.Value0 == 0);
        Assert.Contains(mergedQueenie.GetReferences("conditions"), r => r.TargetStringId == DialogueCompat.TargetIsHiveQueenConditionId && r.Values.Value0 == 1);
        Assert.Contains(mergedQueenie.GetReferences("target race"), r => r.TargetStringId == HiverRaceRegistry.WesternQueenId);
        var queenCond = db.Find(DialogueCompat.TargetIsHiveQueenConditionId);
        Assert.NotNull(queenCond);
        Assert.Equal(HiveDialogueConditions.TargetIsHiveQueenCode, queenCond!.GetInt("condition name", -1));

        // #8: UWE reject line gets Pearl races + DC 400000 == 1; UWE welcome line gets DC 400000 == 0
        var mergedReject = db.Find("5061232-Universal Wasteland Expansion.mod")!;
        Assert.Contains(mergedReject.GetReferences("target race"), r => r.TargetStringId == "5007282-Pearl Hive.mod");
        Assert.Contains(mergedReject.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod" && r.Values.Value0 == 1);
        var mergedWelcome = db.Find("5063993-Universal Wasteland Expansion.mod")!;
        Assert.Contains(mergedWelcome.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod" && r.Values.Value0 == 0);
    }

    [Fact]
    public void GenericHiveRecruitmentResolvesFactionAndSquadRacesForHiveLife()
    {
        using var harness = new CompatTestHarness();
        var hiveLife = new FcsFile { Author = "HiveLife", NextId = 100 };
        // Ashland + Sandstorm races
        hiveLife.Records.Add(MakeRace("5007312-only races.mod", "Ashland Worker"));
        hiveLife.Records.Add(MakeRace("5007311-only races.mod", "Ashland Soldier", noHats: true));
        hiveLife.Records.Add(MakeRace("5007310-only races.mod", "Ashland Prince"));
        hiveLife.Records.Add(MakeRace("5007284-only races.mod", "Sandstorm Worker"));
        hiveLife.Records.Add(MakeRace("5007285-only races.mod", "Sandstorm Soldier", noHats: true));
        hiveLife.Records.Add(MakeRace("5007283-only races.mod", "Sandstorm Prince"));

        var ashFaction = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "5007388-ashketchumfrompallettown.mod", Name = "Ash Ninjas" };
        ashFaction.References["races"] = [new FcsReference("5007312-only races.mod", 100, 0, 0)];
        hiveLife.Records.Add(ashFaction);

        var ashNpc = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "5007390-ashketchumfrompallettown.mod", Name = "Ash Ninja " };
        ashNpc.References["faction"] = [new FcsReference(ashFaction.StringId, 0, 0, 0)];
        hiveLife.Records.Add(ashNpc);

        var sandFaction = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "5007319-this sucks.mod", Name = "Sandstorm Hive" };
        sandFaction.References["races"] = [new FcsReference("5007284-only races.mod", 100, 0, 0)];
        hiveLife.Records.Add(sandFaction);

        var sandNpc = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "5007329-this sucks.mod", Name = "Sandstorm Guard" };
        hiveLife.Records.Add(sandNpc);

        var sandSquad = new FcsRecord { RecordType = FcsRecordType.SquadTemplate, StringId = "5007331-this sucks.mod", Name = "Sandstorm Squad" };
        sandSquad.References["faction"] = [new FcsReference(sandFaction.StringId, 0, 0, 0)];
        sandSquad.References["squad"] = [new FcsReference(sandNpc.StringId, 1, 0, 0)];
        hiveLife.Records.Add(sandSquad);

        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { RecordType = FcsRecordType.Dialogue, StringId = "79-PlayableHivers.mod", Name = "Hive recruit talk" });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("hivelife.mod", hiveLife),
            ("PlayableHivers.mod", phStub));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        Assert.Contains(db.Find(ashNpc.StringId)!.GetReferences("dialogue"), r => r.TargetStringId == "79-PlayableHivers.mod");
        Assert.Contains(db.Find(sandNpc.StringId)!.GetReferences("dialogue"), r => r.TargetStringId == "79-PlayableHivers.mod");
    }

    [Fact]
    public void PearlEquipmentPropagatesStandaloneAndHiveStartsIncludeOwnQueenAndPraetorian()
    {
        using var harness = new CompatTestHarness();
        var pearl = new FcsFile { Author = "Pearl", NextId = 100 };
        pearl.Records.Add(MakeRace("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone"));
        pearl.Records.Add(MakeRace("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone", noHats: true));
        pearl.Records.Add(MakeRace("5007287-Pearl Hive.mod", "Pearl Hive Prince"));

        var backpack = new FcsRecord { RecordType = FcsRecordType.Container, StringId = "5007299-Pearl Hive.mod", Name = "Pearl Soldier Backpack" };
        backpack.References["races"] = [new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0), new FcsReference("5007286-Pearl Hive.mod", 0, 0, 0)];
        pearl.Records.Add(backpack);

        var pearlPlate = MakeArmour("5007361-Pearl Hive.mod", "Pearl Hive Heavy Plate Armor", 5);
        pearlPlate.References["races exclude"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
        pearl.Records.Add(pearlPlate);

        var pearlStart = new FcsRecord { RecordType = FcsRecordType.NewGameStartoff, StringId = "5007294-Pearl Hive.mod", Name = "Pearl Hive Wanderers" };
        pearlStart.References["force race"] =
        [
            new FcsReference("5007282-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007286-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007287-Pearl Hive.mod", 0, 0, 0),
        ];
        pearl.Records.Add(pearlStart);

        var pearlQueenPatch = new FcsFile { Author = "PearlQ", NextId = 20 };
        pearlQueenPatch.Records.Add(MakeRace("10-Pearl queen patch.mod", "Pearl Hive Queen", isRobot: true));

        var pearlPraePatch = new FcsFile { Author = "PearlP", NextId = 20 };
        pearlPraePatch.Records.Add(MakeRace("10-Pearl Hive Praetorian.mod", "Pearl Hive Praetorian", noHats: true,
            editorLimits: "./mods/Hiver_Expansion/editor_data_stick_praetorian.xml"));

        var dark = new FcsFile { Author = "Dark", NextId = 100 };
        dark.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker Drone"));
        dark.Records.Add(MakeRace("5007284-Dark Hive.mod", "Dark Hive Soldier Drone", noHats: true));
        dark.Records.Add(MakeRace("5007271-Dark Hive.mod", "Dark Hive Prince"));
        dark.Records.Add(MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", isRobot: true));
        dark.Records.Add(MakeRace("5007285-Dark Hive.mod", "Dark Hive Praetorian", noHats: true,
            editorLimits: "./mods/Dark Hive/editor_data_stick_praetorian_soldier.xml"));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearl),
            ("Pearl queen patch.mod", pearlQueenPatch),
            ("Pearl Hive Praetorian.mod", pearlPraePatch),
            ("Dark Hive.mod", dark),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // #10: Pearl Hive.mod equipment propagates standalone
        Assert.True(RaceLimiter.Allows(db.Find("5007299-Pearl Hive.mod")!, db.Find("5007284-Dark Hive.mod")!));
        Assert.True(RaceLimiter.Allows(db.Find("5007299-Pearl Hive.mod")!, db.Find("10-Pearl Hive Praetorian.mod")!));
        Assert.False(RaceLimiter.Allows(db.Find("5007361-Pearl Hive.mod")!, db.Find("5007287-Dark Hive.mod")!));

        // #13: Pearl Hive Wanderers includes Pearl Queen & Pearl Praetorian in force race
        var forceRaces = db.Find("5007294-Pearl Hive.mod")!.GetReferences("force race").Select(r => r.TargetStringId).ToHashSet();
        Assert.Contains("10-Pearl queen patch.mod", forceRaces);
        Assert.Contains("10-Pearl Hive Praetorian.mod", forceRaces);
    }

    [Fact]
    public void UhmPraetorianHealthPreservesNorthernTitanAndUweSouthernPraetorian()
    {
        using var harness = new CompatTestHarness();
        var uhm = new FcsFile { Author = "UHM", NextId = 100 };
        uhm.Records.Add(MakeRace("13-Ultimate Hive Mod.mod", "Northern Hive Worker"));
        uhm.Records.Add(MakeRace("20-Ultimate Hive Mod.mod", "Northern Hive Soldier", noHats: true));
        uhm.Records.Add(MakeRace("21-Ultimate Hive Mod.mod", "Northern Hive Prince"));
        uhm.Records.Add(MakePraetorianAnatomy(
            MakeRace("22-Ultimate Hive Mod.mod", "Northern Hive Titan", noHats: true),
            275, 275, 275, 275, 275));
        uhm.Records.Add(MakePraetorianAnatomy(
            MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Southern Hive Praetorian", noHats: true,
                editorLimits: "./mods/Ultimate Hive Mod/Character/editor/editor_data_stick_praetorian.xml"),
            300, 250, 250, 250, 250));

        var uwe = new FcsFile { Author = "UWE", NextId = 100 };
        uwe.Records.Add(MakePraetorianAnatomy(
            MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Southern Hive Praetorian", noHats: true,
                editorLimits: "./mods/Hiver_Expansion/editor_data_stick_praetorian.xml"),
            650, 450, 400, 250, 400));

        // UHM HP On: Northern Titan stays flat 275
        var dbOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(dbOn, useUhmPraetorianHealth: true);
        var titanOn = dbOn.Find("22-Ultimate Hive Mod.mod")!.GetReferences("combat anatomy").ToDictionary(r => r.TargetStringId, r => r.Values.Value1);
        Assert.All(titanOn.Values, hp => Assert.Equal(275, hp));

        // UHM HP Off (with UWE loaded): Northern Titan stays flat 275 AND UWE Southern Praetorian restores to 650/450/400/250/400
        var dbOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(dbOff, useUhmPraetorianHealth: false);
        var titanOff = dbOff.Find("22-Ultimate Hive Mod.mod")!.GetReferences("combat anatomy").ToDictionary(r => r.TargetStringId, r => r.Values.Value1);
        Assert.All(titanOff.Values, hp => Assert.Equal(275, hp));

        var southOff = dbOff.Find(HiverRaceRegistry.HivesExpandedSouthernPraetorianId)!.GetReferences("combat anatomy").ToDictionary(r => r.TargetStringId, r => r.Values.Value1);
        Assert.Equal(650, southOff["32-gamedata.quack"]);
        Assert.Equal(450, southOff["101-gamedata.quack"]);
        Assert.Equal(400, southOff["100-gamedata.quack"]);
        Assert.Equal(250, southOff["28-gamedata.quack"]);
        Assert.Equal(400, southOff["30-gamedata.quack"]);
    }

    [Fact]
    public void Item15CorrelatedGroupsDynamicMissingCasteFactionGuardPhantomHasRaceAndPhysiologyFixes()
    {
        using var harness = new CompatTestHarness();
        var baseFile = CompatTestHarness.BuildVanillaBase();
        var healLegsGoal = new FcsRecord { RecordType = FcsRecordType.AiTask, StringId = "96153-rebirth.mod", Name = "Heal my legs when crippled" };
        baseFile.Records.Add(healLegsGoal);
        var slaverFaction = new FcsRecord { RecordType = FcsRecordType.Faction, StringId = "5442-gamedata.base", Name = "Slave Traders" };
        baseFile.Records.Add(slaverFaction);

        // Correlated Northern: standalone + UWE alternate NPC races
        var northern = new FcsFile { Author = "North", NextId = 30 };
        northern.Records.Add(MakeRace("11-Northern Hive Race.mod", "Northern Worker"));
        northern.Records.Add(MakeRace("12-Northern Hive Race.mod", "Northern Soldier", noHats: true));
        northern.Records.Add(MakeRace("14-Northern Hive Race.mod", "Northern Prince"));
        northern.Records.Add(MakeRace("13-Northern Hive Race.mod", "Northern Queen"));
        var northGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "10-Northern Hive Race.mod", Name = "Northern Hive" };
        northGroup.References["races"] =
        [
            new FcsReference("11-Northern Hive Race.mod", 0, 0, 0),
            new FcsReference("12-Northern Hive Race.mod", 0, 0, 0),
            new FcsReference("14-Northern Hive Race.mod", 0, 0, 0),
            new FcsReference("13-Northern Hive Race.mod", 0, 0, 0),
        ];
        northern.Records.Add(northGroup);

        var uwe = new FcsFile { Author = "UWE", NextId = 100 };
        uwe.Records.Add(MakeRace("1531909-Northern Hivers.mod", "UWE Northern Worker"));
        uwe.Records.Add(MakeRace("1531906-Northern Hivers.mod", "UWE Northern Soldier", noHats: true));
        uwe.Records.Add(MakeRace("1531900-Northern Hivers.mod", "UWE Northern Prince"));
        uwe.Records.Add(MakeRace("2759081-Hiver Expansion.mod", "UWE Northern Queen"));
        var uweNorthGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "5007825-Universal Wasteland Expansion.mod", Name = "UWE Northern" };
        uweNorthGroup.References["races"] =
        [
            new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531906-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531900-Northern Hivers.mod", 0, 0, 0),
        ];
        uwe.Records.Add(uweNorthGroup);

        // Partial lineage missing Soldier (Veil with Worker + Prince + Queen, no Soldier, no RaceGroup)
        var veil = new FcsFile { Author = "Veil", NextId = 30 };
        veil.Records.Add(MakeRace("14-Veil_Hive.mod", "Veil Worker"));
        veil.Records.Add(MakeRace("11-Veil_Hive.mod", "Veil Prince"));
        veil.Records.Add(MakeRace("12-Veil_Hive.mod", "Veil Queen"));

        // Primordial (no faction in standalone) + Visceral (invalid stat IDs, custom apex limits) + Ashen (typo group + Queen start) + Dark (Turrets conflict)
        var prim = new FcsFile { Author = "Prim", NextId = 100 };
        prim.Records.Add(MakeRace("5007304-Radiant Ancient Hive.mod", "Primordial Worker"));
        prim.Records.Add(MakeRace("5007301-Radiant Ancient Hive.mod", "Primordial Soldier", noHats: true));
        prim.Records.Add(MakeRace("5007305-Radiant Ancient Hive.mod", "Primordial Prince"));
        prim.Records.Add(MakeRace("5011714-Radiant Ancient Hive.mod", "Primordial Queen"));
        var primStart = new FcsRecord { RecordType = FcsRecordType.NewGameStartoff, StringId = "5011720-Radiant Ancient Hive.mod", Name = "The Red Remnants" };
        var primSquad = new FcsRecord { RecordType = FcsRecordType.SquadTemplate, StringId = "5011721-Radiant Ancient Hive.mod", Name = "Red Squad" };
        var primLeader = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "5011722-Radiant Ancient Hive.mod", Name = "Red Queen" };
        primLeader.References["race"] = [new FcsReference("5011714-Radiant Ancient Hive.mod", 100, 0, 0)];
        primSquad.References["leader"] = [new FcsReference(primLeader.StringId, 1, 0, 0)];
        primStart.References["squad"] = [new FcsReference(primSquad.StringId, 1, 0, 0)];
        prim.Records.Add(primLeader);
        prim.Records.Add(primSquad);
        prim.Records.Add(primStart);

        var ashen = new FcsFile { Author = "Ashen", NextId = 50 };
        var ashenWorker = MakeRace("12-Ashen_HIve.mod", "Ashen Worker", noShoes: false);
        ashen.Records.Add(ashenWorker);
        ashen.Records.Add(MakeRace("11-Ashen_HIve.mod", "Ashen Soldier", noHats: true));
        ashen.Records.Add(MakeRace("10-Ashen_HIve.mod", "Ashen Prince"));
        ashen.Records.Add(MakeRace("32-Ashen_HIve.mod", "Ashen Queen"));
        var ashenGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "13-Ashen_HIve.mod", Name = "Ashen HIve" };
        ashenGroup.References["races"] = [new FcsReference("12-Ashen_HIve.mod", 0, 0, 0)];
        ashen.Records.Add(ashenGroup);

        var visceral = new FcsFile { Author = "Visceral", NextId = 100 };
        var viscWorker = MakeRace("12-Ashen_Hive.mod", "Visceral Worker");
        viscWorker.Ints["stats good9"] = 41; // out-of-range
        viscWorker.Ints["stats good11"] = 43; // out-of-range
        viscWorker.Ints["stats good2"] = 55; // out-of-range
        visceral.Records.Add(viscWorker);
        visceral.Records.Add(MakeRace("11-Ashen_Hive.mod", "Visceral Soldier", noHats: true));
        visceral.Records.Add(MakeRace("10-Ashen_Hive.mod", "Visceral Prince"));
        visceral.Records.Add(MakeRace("99-Ashen_Hive.mod", "Visceral Queen"));
        visceral.Records.Add(MakeRace("13-Ashen_Hive.mod", "Visceral Apex", noHats: true, editorLimits: "./mods/Ashen_Hive/editor_data_stick_apex.xml"));

        var dark = new FcsFile { Author = "Dark", NextId = 100 };
        var darkWorker = MakeRace("5007275-Dark Hive.mod", "Dark Worker");
        darkWorker.Ints["stats good0"] = (int)StatsEnumerated.Turrets;
        darkWorker.Ints["stats bad0"] = (int)StatsEnumerated.Turrets;
        dark.Records.Add(darkWorker);
        dark.Records.Add(MakeRace("5007284-Dark Hive.mod", "Dark Soldier", noHats: true));
        dark.Records.Add(MakeRace("5007271-Dark Hive.mod", "Dark Prince"));

        // ACP phantom stub for Deadhive Praetorian (1535116) without HE/UWE/UHM providing it
        var acp = new FcsFile { Author = "Anrhaa", NextId = 100 };
        var phantomDeadPrae = new FcsRecord { RecordType = FcsRecordType.Race, StringId = HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, Name = "Deadhive Praetorian", Flags = 0xC040 };
        acp.Records.Add(phantomDeadPrae);

        var praeFix = new FcsFile { Author = "PraeFix", NextId = 20 };
        var praeFixNpc = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "1535204-Hiver_Expansion.mod", Name = "Prae" };
        praeFixNpc.Filenames["body"] = "./data/character/bodies/fixed_prae.bod2";
        praeFix.Records.Add(praeFixNpc);

        var db = harness.Load(
            ("gamedata.base", baseFile),
            (AnimationCollectionPackCompat.ModFileName, acp),
            ("Northern Hive Race.mod", northern),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            ("Veil_Hive.mod", veil),
            ("Radiant Ancient Hive.mod", prim),
            ("Ashen_HIve.mod", ashen),
            ("Ashen_Hive.mod", visceral),
            ("Dark Hive.mod", dark),
            (PraetorianFixCompat.ModFileName, praeFix),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        HiveLineageRegistry.BindRuntime(lineages);
        try
        {
            // #15a: Correlated Northern NPC races unified in 10-Northern Hive Race.mod for DC_IS_SAME_RACE_AS_ME
            var dlgDb = new DialogueDatabase(db);
            var playerGroup = dlgDb.RaceGroupOf("11-Northern Hive Race.mod");
            var uweNpcGroup = dlgDb.RaceGroupOf("1531909-Northern Hivers.mod");
            var uweQueenGroup = dlgDb.RaceGroupOf("2759081-Hiver Expansion.mod");
            Assert.NotNull(playerGroup);
            Assert.NotNull(uweNpcGroup);
            Assert.NotNull(uweQueenGroup);
            Assert.Equal(playerGroup!.Value.Group, uweNpcGroup!.Value.Group);
            Assert.Equal(playerGroup!.Value.Group, uweQueenGroup!.Value.Group);
            Assert.True(HiverRaceRegistry.IsSuppressedInCreation(db, "1531909-Northern Hivers.mod"));

            // #15 (dynamic missing caste & RaceGroup): Veil was missing Soldier + RaceGroup -> dynamically created & hooked into QueenProfile!
            var veilProfile = lineages.TryGetQueenProfile("12-Veil_Hive.mod");
            Assert.NotNull(veilProfile);
            Assert.Equal("146-PlayableHivers.mod", veilProfile!.Soldier);
            Assert.NotNull(db.Find("141-PlayableHivers.mod"));
            Assert.NotNull(db.Find("10-Veil_Hive.mod"));
            Assert.Contains(db.Find("10-Veil_Hive.mod")!.GetReferences("races"), r => r.TargetStringId == "141-PlayableHivers.mod");

            // #15b: Primordial NPC in known non-Hive faction (Slave Traders 5442-gamedata.base) must NOT match HiveId.Primordial
            var relations = FactionRelations.Build(db);
            int slaverIdx = relations.IndexOf("5442-gamedata.base");
            Assert.True(slaverIdx >= 0);
            Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, slaverIdx, "5007304-Radiant Ancient Hive.mod", out _));
            Assert.True(HiveLineageRegistry.TryGetNpcHive(relations, -1, "5007304-Radiant Ancient Hive.mod", out var primHive) && primHive == HiveId.Primordial);

            // #15c: PraetorianFix does NOT apply fixed_prae.bod2 to Visceral Apex (editor_data_stick_apex.xml)
            var viscApexBirth = db.Find("219-PlayableHivers.mod")!;
            Assert.DoesNotContain("fixed_prae", viscApexBirth.GetPath("body"), StringComparison.OrdinalIgnoreCase);

            // #15d: Phantom stub 1535116 must NOT satisfy HasRace
            Assert.False(new CompatEditSession("test", db, _ => new FcsRecord(), (_, _, _) => new FcsRecord(), _ => { }, _ => { }).HasRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId));

            // #15f: Ashen non-Queen newborns use fogman dialogue package 42043-rebirth.mod; Princes use Random personality 17196-Dialogue.mod
            Assert.Contains(db.Find("205-PlayableHivers.mod")!.GetReferences("dialogue package"), r => r.TargetStringId == "42043-rebirth.mod");
            Assert.Contains(db.Find("207-PlayableHivers.mod")!.GetReferences("personality"), r => r.TargetStringId == "17196-Dialogue.mod");
            Assert.Contains(db.Find("127-PlayableHivers.mod")!.GetReferences("personality"), r => r.TargetStringId == "17196-Dialogue.mod");

            // #15g: AI Goal 96153-rebirth.mod added to Queens and Ashen Hivers
            Assert.Contains(db.Find(HiverRaceRegistry.WesternQueenId)!.GetReferences("AI Goals"), r => r.TargetStringId == "96153-rebirth.mod");
            Assert.Contains(db.Find("12-Ashen_HIve.mod")!.GetReferences("AI Goals"), r => r.TargetStringId == "96153-rebirth.mod");

            // #15h: Out-of-range Visceral stats cleared & Dark Worker conflicting Turrets cleared from stats good
            Assert.Equal(0, db.Find("12-Ashen_Hive.mod")!.GetInt("stats good9", -1));
            Assert.Equal(0, db.Find("12-Ashen_Hive.mod")!.GetInt("stats good11", -1));
            Assert.Equal(0, db.Find("12-Ashen_Hive.mod")!.GetInt("stats good2", -1));
            Assert.Equal(0, db.Find("5007275-Dark Hive.mod")!.GetInt("stats good0", -1));
            Assert.Equal((int)StatsEnumerated.Turrets, db.Find("5007275-Dark Hive.mod")!.GetInt("stats bad0", -1));

            // L-1: RaceGroup typo fixed
            Assert.Equal("Ashen Hive", db.Find("13-Ashen_HIve.mod")!.Name);

            // L-2: PlayableQueens=Off hides external Queen-led start (5011720-Radiant Ancient Hive.mod)
            var settingsOffQueens = new HiveSettings { PlayableQueens = false };
            HiveCreationAndStartsRuntime.Bind(new SettingsBridge(settingsOffQueens));
            try
            {
                Assert.True(HiveCreationAndStartsRuntime.ShouldHideStart("5011720-Radiant Ancient Hive.mod"));
            }
            finally
            {
                HiveCreationAndStartsRuntime.Reset();
            }

            // Merged FCS no shoes = false on an external Hiver race is preserved (never defensively clobbered to true).
            Assert.False(db.Find("12-Ashen_HIve.mod")!.GetBool("no shoes", true));
            Assert.False(RaceData.From(db.Find("12-Ashen_HIve.mod")!, db).NoShoes);
        }
        finally
        {
            HiveLineageRegistry.ResetRuntime();
        }
    }

    [Fact]
    public void LowSeverityChecksBootDisabledHiveSettingsUweBodyMaskGuardAndQueenRetextureUhmParity()
    {
        // L-5: Boot-disabled external Hive keeps child settings hidden even if re-enabled mid-session before restart.
        var lineages = new HiveLineageData();
        lineages.MarkHiveLoaded(HiveId.Pearl, isEnabled: false);
        var settings = new HiveSettings { EnablePearlCompat = true };
        settings.ApplyAvailability(lineages, false, false, false);
        Assert.True(settings.PearlAvailable);
        Assert.False(settings.ShowPearlChildren);

        // L-3: UseUweHiverCosmeticsAndAi=Off preserves a non-UWE third-party body mask on HE Praetorians.
        using var harness = new CompatTestHarness();
        var he = new FcsFile { Author = "HE", NextId = 100 };
        var westPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Praetorian", noHats: true,
            editorLimits: "./mods/Hiver_Expansion/editor_data_stick_praetorian.xml");
        westPrae.Filenames["body mask male"] = "./mods/CustomRetexture/custom_prae_mask.dds";
        var southPrae = MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Southern Praetorian", noHats: true,
            editorLimits: "./mods/Hiver_Expansion/editor_data_stick_praetorian.xml");
        southPrae.Filenames["body mask male"] = "./mods/Universal Wasteland Expansion/stick_people_body_mask.dds";
        he.Records.Add(westPrae);
        he.Records.Add(southPrae);

        var uwe = new FcsFile { Author = "UWE", NextId = 100 };
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, he),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var uweOff = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
        };
        CompatTestHarness.RunDataPhase(db, userSettings: uweOff);
        Assert.Equal("./mods/CustomRetexture/custom_prae_mask.dds", db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!.GetPath("body mask male"));
        Assert.Equal("", db.Find(HiverRaceRegistry.HivesExpandedSouthernPraetorianId)!.GetPath("body mask male"));

        // L-4: QueenRetexture + UHM (UseUhmHiveRebalance=On) avoids hybrid Queen stats (keeps uniform UHM stats on 33/37/41).
        var qr = new FcsFile { Author = "QR", NextId = 100 };
        var qrSouth = MakeRace(HiverRaceRegistry.QueenRetextureSouthernQueenId, "Southern Queen");
        qrSouth.Floats["hunger rate"] = 1.5f;
        qrSouth.Floats["bleed rate"] = 0.1f;
        qrSouth.Floats["max blood"] = 75f;
        qrSouth.Ints["speed min skill"] = 70;
        qrSouth.Ints["speed max skill"] = 140;
        qrSouth.Ints["blood colour"] = 123456;
        qr.Records.Add(qrSouth);
        var uhm = new FcsFile { Author = "UHM", NextId = 100 };
        var uhmQueen = MakeRace(HiverRaceRegistry.VanillaHiveQueenId, "Hive Queen");
        uhmQueen.Flags = 1;
        uhmQueen.Floats["max blood"] = 100f;
        uhmQueen.Floats["min blood"] = 100f;
        uhmQueen.Bools["self healing"] = true;
        uhm.Records.Add(uhmQueen);

        var dbQrUhm = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (QueenRetexture.ModFileName, qr),
            (UltimateHiveModCompat.ModFileName, uhm),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(dbQrUhm);
        var westernQ = dbQrUhm.Find(HiverRaceRegistry.WesternQueenId)!;
        var southernQ = dbQrUhm.Find(HiverRaceRegistry.SouthernQueenId)!;
        Assert.Equal(westernQ.GetFloat("hunger rate", 0f), southernQ.GetFloat("hunger rate", 0f), precision: 2);
        Assert.Equal(westernQ.GetInt("speed max skill", 0), southernQ.GetInt("speed max skill", 0));
        Assert.Equal(123456, southernQ.GetInt("blood colour", 0));
    }

    [Fact]
    public void PraetorianFixBodyMorphAppliesPermanentEditorLimitsSurvivingRandomiseResetRaceSwitchAndSanitize()
    {
        using var harness = new CompatTestHarness();
        var he = new FcsFile { Author = "HE", NextId = 100 };
        he.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Praetorian", noHats: true,
            editorLimits: "./mods/Hiver_Expansion/Character/editor/editor_data_stick_praetorian.xml"));
        he.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Southern Praetorian", noHats: true,
            editorLimits: "./mods/Hiver_Expansion/Character/editor/editor_data_stick_praetorian.xml"));
        he.Records.Add(MakeRace(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian", noHats: true,
            editorLimits: "./mods/Hiver_Expansion/Character/editor/editor_data_stick_praetorian.xml"));

        var visceral = new FcsFile { Author = "Visceral", NextId = 100 };
        visceral.Records.Add(MakeRace("12-Ashen_Hive.mod", "Visceral Worker"));
        visceral.Records.Add(MakeRace("11-Ashen_Hive.mod", "Visceral Soldier", noHats: true));
        visceral.Records.Add(MakeRace("10-Ashen_Hive.mod", "Visceral Prince"));
        visceral.Records.Add(MakeRace("13-Ashen_Hive.mod", "Visceral Apex", noHats: true,
            editorLimits: "./mods/Ashen_Hive/editor_data_stick_apex.xml"));

        var praeFix = new FcsFile { Author = "PraeFix", NextId = 20 };
        var praeFixNpc = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "1535204-Hiver_Expansion.mod", Name = "Prae" };
        praeFixNpc.Filenames["body"] = "./data/character/bodies/fixed_prae.bod2";
        praeFix.Records.Add(praeFixNpc);

        // 1. ApplyPraetorianFixBodyMorph = On (default): qualifying Praetorians point at fixed editor limits XML;
        //    custom-limit Visceral Apex stays untouched.
        var dbOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, he),
            ("Ashen_Hive.mod", visceral),
            (PraetorianFixCompat.ModFileName, praeFix),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runOn = CompatTestHarness.RunDataPhase(dbOn);
        Assert.Empty(runOn.Errors);

        Assert.Equal(
            PraetorianFixCompat.FixedPraetorianEditorLimitsPath,
            dbOn.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!.GetPath("editor limits"));
        Assert.Equal(
            PraetorianFixCompat.FixedPraetorianEditorLimitsPath,
            dbOn.Find(HiverRaceRegistry.HivesExpandedSouthernPraetorianId)!.GetPath("editor limits"));
        Assert.Equal(
            PraetorianFixCompat.FixedPraetorianEditorLimitsPath,
            dbOn.Find(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId)!.GetPath("editor limits"));
        Assert.Equal(
            "./mods/Ashen_Hive/editor_data_stick_apex.xml",
            dbOn.Find("13-Ashen_Hive.mod")!.GetPath("editor limits"));

        // 2. ApplyPraetorianFixBodyMorph = Off: original editor limits XML preserved untouched.
        var dbOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, he),
            (PraetorianFixCompat.ModFileName, praeFix),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runOff = CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { [nameof(HiveSettings.ApplyPraetorianFixBodyMorph)] = false });
        Assert.Empty(runOff.Errors);
        Assert.Equal(
            "./mods/Hiver_Expansion/Character/editor/editor_data_stick_praetorian.xml",
            dbOff.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!.GetPath("editor limits"));

        // 3. Real CharacterDraft Randomise, Reset, Race Switch, and Sanitize against shipped editor XML keep beefy proportions.
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        string xmlPath = Path.Combine(repoRoot, "editor", "editor_data_stick_praetorian_fixed.xml");
        Assert.True(File.Exists(xmlPath), $"Expected shipped editor limits XML at {xmlPath}");

        string fakeInstall = Path.Combine(Path.GetTempPath(), $"ph-prae-limits-{Guid.NewGuid():N}");
        try
        {
            string editorDir = Path.Combine(fakeInstall, "data", "editor");
            Directory.CreateDirectory(editorDir);
            File.Copy(xmlPath, Path.Combine(editorDir, "editor_data_stick_praetorian_fixed.xml"));

            var westPrae = dbOn.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!;
            var worker = dbOn.Find(HiveLineageRegistry.VanillaHiveWorkerId)!;

            var initialLook = new FcsRecord { RecordType = FcsRecordType.CharacterAppearance, StringId = "1--INGAME", Name = "0" };
            initialLook.References["race"] = [new FcsReference(worker.StringId, 0, 0, 0)];

            var draft = new Meitou.Data.Characters.CharacterDraft(dbOn, fakeInstall, initialLook, "BigPrae");
            draft.SetRace(westPrae, seed: 42);

            // Race switch lands directly on fixed_prae mids
            Assert.Equal(160f, draft.Record.Floats["Arm bulk"]);
            Assert.Equal(125f, draft.Record.Floats["Frame"]);
            Assert.Equal(120f, draft.Record.Floats["Shoulders"]);
            Assert.Equal(140f, draft.Record.Floats["Legs bulk"]);
            Assert.Equal(140f, draft.Record.Floats["Hips"]);
            Assert.Equal(95f, draft.Record.Floats["Head size"]);

            // Randomise across multiple seeds stays strictly in the beefy fixed Praetorian range (never snaps back to skinny <=105 arms / >=170 hips)
            for (int seed = 1; seed <= 10; seed++)
            {
                var rolled = draft.RandomisedLook(seed);
                var sanitized = Meitou.Data.Characters.CharacterDraft.Sanitize(dbOn, fakeInstall, rolled, westPrae);
                Assert.InRange(sanitized.Floats["Arm bulk"], 145f, 175f);
                Assert.InRange(sanitized.Floats["Frame"], 115f, 135f);
                Assert.InRange(sanitized.Floats["Shoulders"], 110f, 130f);
                Assert.InRange(sanitized.Floats["Legs bulk"], 125f, 155f);
                Assert.InRange(sanitized.Floats["Hips"], 130f, 155f);
                Assert.InRange(sanitized.Floats["Head size"], 85f, 105f);
            }

            // Reset returns to exact fixed_prae mids
            draft.Randomise(null, seed: 7);
            draft.Reset();
            Assert.Equal(160f, draft.Record.Floats["Arm bulk"]);
            Assert.Equal(140f, draft.Record.Floats["Hips"]);
        }
        finally
        {
            if (Directory.Exists(fakeInstall))
                Directory.Delete(fakeInstall, recursive: true);
        }
    }

    [Fact]
    public void NoShoesPreservesMergedFcsValuesAcrossVanillaQueensAndSynthesizedCastes()
    {
        string[] vanillaNonQueenIds =
        [
            HiveLineageRegistry.VanillaHiveWorkerId,
            HiveLineageRegistry.VanillaHiveSoldierId,
            HiveLineageRegistry.VanillaHivePrinceId,
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
        ];
        string[] nativeQueenIds =
        [
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        ];

        // 1. Vanilla default preservation: without any shoe-unlock mod, all 9 vanilla Hivers & 3 native Queens keep no shoes = true.
        using (var harness = new CompatTestHarness())
        {
            var db = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
            var run = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(run.Errors);

            foreach (string id in vanillaNonQueenIds.Concat(nativeQueenIds))
                Assert.True(RaceData.From(db.Find(id)!, db).NoShoes, $"Expected vanilla default NoShoes=true on {id}");
        }

        // 2. Pure-FCS non-Queen shoe unlock (like [standalone] Hiver boots.mod) survives both load orders & idempotent re-run.
        foreach (bool bootModBeforePh in new[] { true, false })
        {
            using var harness = new CompatTestHarness();
            var bootMod = new FcsFile { Author = "Marawder", NextId = 10 };
            foreach (string id in vanillaNonQueenIds)
            {
                var edit = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id };
                edit.Bools["no shoes"] = false;
                bootMod.Records.Add(edit);
            }

            var db = bootModBeforePh
                ? harness.Load(
                    ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                    ("[standalone] Hiver boots.mod", bootMod),
                    ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()))
                : harness.Load(
                    ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                    ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
                    ("[standalone] Hiver boots.mod", bootMod));

            var firstRun = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(firstRun.Errors);
            var secondRun = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(secondRun.Errors);

            foreach (string id in vanillaNonQueenIds.Concat(nativeQueenIds))
                Assert.False(RaceData.From(db.Find(id)!, db).NoShoes, $"Expected merged NoShoes=false preserved/propagated on {id} (bootModBeforePh={bootModBeforePh})");
        }

        // 3. Explicit 57335-Newwworld.mod Queen no shoes = false delta forwards onto cloned native Queens (33/37/41) in both load orders.
        foreach (bool queenShoeModBeforePh in new[] { true, false })
        {
            using var harness = new CompatTestHarness();
            var queenShoeMod = new FcsFile { Author = "QueenShoes", NextId = 10 };
            var queenEdit = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen" };
            queenEdit.Bools["no shoes"] = false;
            queenShoeMod.Records.Add(queenEdit);

            var db = queenShoeModBeforePh
                ? harness.Load(
                    ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                    ("QueenShoes.mod", queenShoeMod),
                    ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()))
                : harness.Load(
                    ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                    ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
                    ("QueenShoes.mod", queenShoeMod));

            var run = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(run.Errors);

            foreach (string queenId in nativeQueenIds)
                Assert.False(RaceData.From(db.Find(queenId)!, db).NoShoes, $"Expected 57335 NoShoes=false delta forwarded to {queenId}");
        }

        // 4. Synthesized missing external Hive caste inherits donor's effective NoShoes across all 3 states (true, false, omitted).
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        Assert.NotNull(pearlSpec.SourceWorkerId);
        string donorWorkerId = pearlSpec.SourceWorkerId;
        foreach (bool? donorNoShoes in new bool?[] { true, false, null })
        {
            using var harness = new CompatTestHarness();
            var pearl = new FcsFile { Author = "Pearl", NextId = 10 };
            var donorWorker = new FcsRecord
            {
                StringId = donorWorkerId,
                RecordType = FcsRecordType.Race,
                Name = "Pearl Hive Worker Drone",
            };
            donorWorker.Bools["playable"] = true;
            donorWorker.Bools["is robot"] = false;
            if (donorNoShoes.HasValue)
                donorWorker.Bools["no shoes"] = donorNoShoes.Value;
            donorWorker.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
            donorWorker.Filenames["editor limits"] = "data/character/hive.limits";
            pearl.Records.Add(donorWorker);

            var db = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                (pearlSpec.PrimaryModFile, pearl),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

            var run = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(run.Errors);

            var donor = db.Find(donorWorkerId)!;
            var synthesizedSoldier = db.Find(pearlSpec.CloneSoldierId);
            Assert.NotNull(synthesizedSoldier);
            bool expectedNoShoes = donorNoShoes ?? false;
            Assert.Equal(expectedNoShoes, RaceData.From(donor, db).NoShoes);
            Assert.Equal(expectedNoShoes, RaceData.From(synthesizedSoldier, db).NoShoes);
        }
    }
}
