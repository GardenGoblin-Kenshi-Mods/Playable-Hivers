using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD regressions for the race-data consistency &amp; mod-compatibility test-gap audit:
/// H1 (same-mod external Praetorian Human-shirt exclusion), H2 (built-in Southern/Deadhive &amp; Praetorian
/// EquipmentCompat propagation across Armour/LimbReplacement/Item/Container), H3 (post-refactor direct 1535109
/// broken-stub &amp; AllHiversTestStart recovery), H4 (UWE+UHM+Standalone Northern Hive matrices &amp; hook gates),
/// H5 (database-scoped QueenProfile/IsPlayablePraetorian isolation), M1–M5 (Queen birth templates, companion-only
/// guard, dead RawMeat tombstone elimination, RACE_GROUP last-group-wins parity, QueenRetexture/UnlockRaces
/// recovery, Queen speed floor), plus zero-coverage external Hives (Hive Life, Veil, Eastern, Visceral+Ashen,
/// Dark Queen's Puppy) and external-Hive runtime gameplay.
/// </summary>
[Collection("HarmonyTests")]
public sealed class RaceDataAndCompatGapRegressionTests
{
    [Fact]
    public void SameModExternalPraetoriansAreExcludedFromVanillaHumanShirts()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var humanShirt = new FcsRecord { StringId = "92001-gamedata.base", RecordType = FcsRecordType.Armour, Name = "Dark Leather Shirt" };
        humanShirt.Ints["slot"] = 8;
        humanShirt.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        vanilla.Records.Add(humanShirt);

        var darkMod = BuildExternalModFromSpec(HiveId.Dark);
        var visceralMod = BuildExternalModFromSpec(HiveId.Visceral);
        var uweMod = BuildUweWithMidlandAndNorthern();

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("Dark Hive.mod", darkMod),
            ("Visceral_hive.mod", visceralMod),
            ("Universal Wasteland Expansion.mod", uweMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var shirt = db.Find("92001-gamedata.base")!;
        foreach (string praeId in new[]
        {
            "5007285-Dark Hive.mod",
            "13-Ashen_Hive.mod",
            "5032400-Universal Wasteland Expansion.mod",
            "5032401-Universal Wasteland Expansion.mod",
        })
        {
            var praeRace = db.Find(praeId)!;
            Assert.False(RaceLimiter.Allows(shirt, praeRace),
                $"Same-mod external Praetorian {praeId} must be excluded from vanilla Human shirt!");
        }
    }

    [Fact]
    public void EquipmentCompatPropagatesWesternAndPraetorianItemsToBuiltInSouthernDeadhiveAndPraetorians()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();

        var hiveLimb = new FcsRecord { StringId = "92101-gamedata.base", RecordType = FcsRecordType.LimbReplacement, Name = "Hive Only Arm" };
        hiveLimb.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        vanilla.Records.Add(hiveLimb);

        var humanContainer = new FcsRecord { StringId = "92102-gamedata.base", RecordType = FcsRecordType.Container, Name = "Human Backpack" };
        humanContainer.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        vanilla.Records.Add(humanContainer);

        var heMod = CompatTestHarness.BuildHivesExpandedMod();
        var praeArmor = new FcsRecord { StringId = "92103-Hiver_Expansion.mod", RecordType = FcsRecordType.Armour, Name = "Praetorian Chestplate" };
        praeArmor.Ints["slot"] = 4;
        praeArmor.References["races"] = [new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0)];
        heMod.Records.Add(praeArmor);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("Hiver_Expansion.mod", heMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);
        Assert.Empty(db.Issues);

        var limbRec = db.Find("92101-gamedata.base")!;
        var packRec = db.Find("92102-gamedata.base")!;
        foreach (string builtInId in new[]
        {
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
        })
        {
            var race = db.Find(builtInId)!;
            Assert.True(RaceLimiter.Allows(limbRec, race), $"Built-in {builtInId} must inherit Western-only LimbReplacement.");
            Assert.False(RaceLimiter.Allows(packRec, race), $"Built-in {builtInId} must inherit Western-excluded Container.");
        }

        var praeArmorRec = db.Find("92103-Hiver_Expansion.mod")!;
        Assert.True(RaceLimiter.Allows(praeArmorRec, db.Find(HiverRaceRegistry.SouthernPraetorianId)!));
        Assert.True(RaceLimiter.Allows(praeArmorRec, db.Find(HiverRaceRegistry.DeadhivePraetorianId)!));
    }

    [Fact]
    public void PostRefactorDirectPraetorianBrokenStubAndDisabledAllHiversTestStartRecoverCleanly()
    {
        using var harness = new CompatTestHarness();
        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        phStub.Records.Add(new FcsRecord { StringId = "10-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Hive Soldier Drone" });
        phStub.Records.Add(new FcsRecord { StringId = "12-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Hive Worker Drone" });
        phStub.Records.Add(new FcsRecord { StringId = "13-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Hive Queen" });

        // 1. Direct post-refactor 1535109 save when Hiver_Expansion.mod is uninstalled while Pearl Hive embeds broken meshless stub.
        var pearlMod = BuildExternalModFromSpec(HiveId.Pearl);
        pearlMod.Records.Add(new FcsRecord
        {
            StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            RecordType = FcsRecordType.Race,
            Name = "Broken Embedded Praetorian",
        });

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl Hive.mod", pearlMod),
            ("PlayableHivers.mod", phStub));
        CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool> { [nameof(HiveSettings.EnablePearlCompat)] = false });
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(db));

        SavedHiverRecoveryRuntime.Bind(_ => { });
        SavedHiverRecoveryRuntime.ResetPendingCountForTests();

        var directPrae = MakeSaveCharacter("Direct Prae", "71-PlayableHivers.mod", HiverRaceRegistry.HivesExpandedWesternPraetorianId);
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(directPrae, db));
        Assert.Equal(CompatTestHarness.VanillaHiveSoldierId, directPrae.Appearance!.References["race"][0].TargetStringId);
        Assert.Equal("10-PlayableHivers.mod", directPrae.RecordId);

        // 2. All Hivers (Test) character (290-PlayableHivers.mod = Pearl Worker) when EnablePearlCompat = false.
        //    Saved race 5007282-Pearl Hive.mod still exists in db, but RecordId 290-PlayableHivers.mod was not generated.
        var testStartPearlWorker = MakeSaveCharacter("Pearl Hive Worker", "290-PlayableHivers.mod", "5007282-Pearl Hive.mod");
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(testStartPearlWorker, db));
        Assert.Equal("5007282-Pearl Hive.mod", testStartPearlWorker.Appearance!.References["race"][0].TargetStringId);
        Assert.Equal("12-PlayableHivers.mod", testStartPearlWorker.RecordId);
    }

    [Fact]
    public void StandaloneNorthernAndUweUhmLoadOrderAndHookGatesBehaveConsistently()
    {
        using var harness = new CompatTestHarness();
        var northernMod = BuildExternalModFromSpec(HiveId.Northern, includeCompanionPraetorian: false);
        var northernPraeMod = new FcsFile { Author = "NorthPrae", NextId = 20 };
        northernPraeMod.Records.Add(MakeRace("10-Northern Hive Race Praetorian.mod", "Northern Hive Praetorian", playable: true, hunger: 3.0f, minSpeed: 60, maxSpeed: 90));

        // 1. Standalone Northern + UWE with ExtendUweMechanicsToExternalHives = false -> NO UWE fists/leisure/extra attack slots!
        var dbExtOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Northern Hive Race.mod", northernMod),
            ("Northern Hive Race Praetorian.mod", northernPraeMod),
            ("Universal Wasteland Expansion.mod", BuildUweWithMidlandAndNorthern()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runExtOff = CompatTestHarness.RunDataPhase(
            dbExtOff,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.ExtendUweMechanicsToExternalHives)] = false,
                [nameof(HiveSettings.UseUweTradeAndFactionHooks)] = false,
            });
        Assert.Empty(runExtOff.Errors);

        Assert.Equal(0, dbExtOff.Find("10-Northern Hive Race Praetorian.mod")!.GetInt("extra attack slots", 0));
        Assert.DoesNotContain(dbExtOff.Find("11-Northern Hive Race.mod")!.GetReferences("animation files"),
            r => r.TargetStringId == UniversalWastelandExpansionCompat.LeisureAnimationFileId);
        // UseUweTradeAndFactionHooks = false must NOT register Wrath of the Fog or sync UweDeadhiveGroupId!
        Assert.False(HiveLineageRegistry.ForDatabase(dbExtOff).IsHiveStart(HiveLineageRegistry.UweWrathOfTheFogStartId));
        Assert.DoesNotContain(dbExtOff.Find(UniversalWastelandExpansionCompat.UweDeadhiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.DeadhiveQueenId);

        // 2. Standalone Northern + UWE with ExtendUweMechanicsToExternalHives = true -> gets UWE fists, leisure, bed, AND 2 attack slots!
        var dbExtOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Northern Hive Race.mod", northernMod),
            ("Northern Hive Race Praetorian.mod", northernPraeMod),
            ("Universal Wasteland Expansion.mod", BuildUweWithMidlandAndNorthern()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var runExtOn = CompatTestHarness.RunDataPhase(
            dbExtOn,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.ExtendUweMechanicsToExternalHives)] = true,
                [nameof(HiveSettings.UseUweGasImmunity)] = true,
            });
        Assert.Empty(runExtOn.Errors);

        Assert.Equal(2, dbExtOn.Find("10-Northern Hive Race Praetorian.mod")!.GetInt("extra attack slots", 0));
        Assert.Contains(dbExtOn.Find("11-Northern Hive Race.mod")!.GetReferences("fists lv1"),
            r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
        Assert.Contains(dbExtOn.Find("11-Northern Hive Race.mod")!.GetReferences("fists lv100"),
            r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
        Assert.Contains(dbExtOn.Find("11-Northern Hive Race.mod")!.GetReferences("animation files"),
            r => r.TargetStringId == UniversalWastelandExpansionCompat.LeisureAnimationFileId);
        Assert.True(RaceData.From(dbExtOn.Find(HiverRaceRegistry.DeadhiveQueenId)!, dbExtOn).ImmuneTo(WeatherAffecting.Gas),
            "Deadhive Queen must receive UWE Gas immunity when UseUweGasImmunity=true.");

        // 3. UWE + UHM with UHM loaded AFTER UWE, UseUweHiveRebalance = true, UseUhmHiveRebalance = false ->
        //    UHM opt-out MUST NOT clobber UWE's Praetorian floats!
        var uweWithPrae = BuildUweWithMidlandAndNorthern();
        var uweWestPrae = MakeRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", playable: false, hunger: 2.25f, minSpeed: 60, maxSpeed: 90);
        uweWestPrae.Floats["heal rate"] = 1.4f;
        uweWestPrae.Floats["strength"] = 1.35f;
        uweWestPrae.Filenames["editor limits"] = "data/character/limits/prae.lim";
        uweWithPrae.Records.Add(uweWestPrae);

        var uhmMod = BuildMinimalUhmMod();
        var dbUweUhm = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Universal Wasteland Expansion.mod", uweWithPrae),
            ("Ultimate Hive Mod.mod", uhmMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var baseDb = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var runUweUhm = CompatTestHarness.RunDataPhase(
            dbUweUhm,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUweHiveRebalance)] = true,
                [nameof(HiveSettings.UseUhmHiveRebalance)] = false,
            },
            cleanBase: baseDb);
        Assert.Empty(runUweUhm.Errors);

        var westPrae = dbUweUhm.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!;
        Assert.Equal(1.4f, westPrae.GetFloat("heal rate", 0f), precision: 2);
        Assert.Equal(1.35f, westPrae.GetFloat("strength", 0f), precision: 2);
        Assert.Equal(2.25f, westPrae.GetFloat("hunger rate", 0f), precision: 2);
    }

    [Fact]
    public void QueenProfileAndIsPlayablePraetorianDoNotLeakGlobalActiveRegistryIntoFreshDatabase()
    {
        using var harness = new CompatTestHarness();
        var dbWithExternal = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Dark Hive.mod", BuildExternalModFromSpec(HiveId.Dark)),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(dbWithExternal);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(dbWithExternal));

        try
        {
            var freshDb = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
            CompatTestHarness.RunDataPhase(freshDb);

            Assert.Null(QueenProfile.Of("5007287-Dark Hive.mod", freshDb));
            Assert.False(HiverRaceRegistry.IsPlayablePraetorian("5007285-Dark Hive.mod", freshDb));
        }
        finally
        {
            HiveLineageRegistry.ResetRuntime();
        }
    }

    [Fact]
    public void ExternalQueenBirthTemplatesUseQueenMetadataAndPraetorianFixMorphsTestStart()
    {
        using var harness = new CompatTestHarness();
        var praeFix = new FcsFile { Author = "PraeFix", NextId = 10 };
        var npcPrae = new FcsRecord { StringId = "1535204-Hiver_Expansion.mod", RecordType = FcsRecordType.Character, Name = "NPC Prae", Flags = 1 };
        npcPrae.Filenames["body"] = "./data/character/bodies/fixed_prae.bod2";
        praeFix.Records.Add(npcPrae);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Hiver_Expansion.mod", CompatTestHarness.BuildHivesExpandedMod()),
            ("Praetorian fix.mod", praeFix),
            ("Dark Hive.mod", BuildExternalModFromSpec(HiveId.Dark)),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var darkQueenChar = db.Find("138-PlayableHivers.mod")!;
        Assert.Equal(100, darkQueenChar.GetInt("female chance", 0));
        Assert.Equal(9, darkQueenChar.GetInt("NPC class", 0));
        Assert.Contains(darkQueenChar.GetReferences("dialogue package"), r => r.TargetStringId == "96109-Dialogue.mod");
        Assert.Contains(darkQueenChar.GetReferences("dialogue package player"), r => r.TargetStringId == "96109-Dialogue.mod");
        Assert.Contains(darkQueenChar.GetReferences("personality"), r => r.TargetStringId == "17196-Dialogue.mod");

        // All Hivers (Test) built-in Praetorian characters receive fixed_prae.bod2 too!
        var westTestPrae = db.OfType(FcsRecordType.Character)
            .FirstOrDefault(c => c.StringId.StartsWith("26", StringComparison.Ordinal)
                && c.GetReferences("race").Any(r => r.TargetStringId == HiverRaceRegistry.WesternPraetorianId));
        Assert.NotNull(westTestPrae);
        Assert.Equal("./data/character/bodies/fixed_prae.bod2", westTestPrae.GetPath("body"));
    }

    [Fact]
    public void CompanionQueenPatchWithoutBaseHiveModDoesNotBirthWesternHivers()
    {
        using var harness = new CompatTestHarness();
        var pearlQueenOnly = new FcsFile { Author = "PearlQueen", NextId = 20 };
        pearlQueenOnly.Records.Add(MakeRace("10-Pearl queen patch.mod", "Pearl Hive Queen", playable: false, hunger: 3.0f, minSpeed: 60, maxSpeed: 90));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Pearl queen patch.mod", pearlQueenOnly),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        // Without base Pearl Hive.mod, standalone companion patch should NOT register a Pearl Queen pointing at Western templates.
        Assert.Null(QueenProfile.Of("10-Pearl queen patch.mod", db));
    }

    [Fact]
    public void DisablingRawFoodsDoesNotEmitBogusRemovedTombstonesOnCleanRaces()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Dark Hive.mod", BuildExternalModFromSpec(HiveId.Dark)),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.DarkConsumeRawFoods)] = false,
            });
        Assert.Empty(run.Errors);

        // Dark Hive Worker never had Raw Meat in Dark Hive.mod, so EditData should NOT emit a Removed tombstone for it.
        if (run.Edits.TryGetValue("5007275-Dark Hive.mod", out var darkWorkerEdit)
            && darkWorkerEdit.References.TryGetValue("special food", out var refs))
        {
            Assert.DoesNotContain(refs, r => r.IsRemoved && r.TargetStringId == CompatRaceMechanics.RawMeatId);
        }
    }

    [Fact]
    public void LateLoadedRaceGroupReAdditionsAndNorthernFallbackPraetorianGroupParityAreCleanedUp()
    {
        using var harness = new CompatTestHarness();
        // 1. A late-loaded mod re-adds Southern Worker to Western Hive group 42901-rebirth.mod.
        var lateMod = new FcsFile { Author = "LateMod", NextId = 10 };
        var westernGroupEdit = new FcsRecord { StringId = "42901-rebirth.mod", RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westernGroupEdit.References["races"] = [new FcsReference(HiverRaceRegistry.SouthernWorkerId, 0, 0, 0)];
        lateMod.Records.Add(westernGroupEdit);

        // 2. Standalone Northern Hive (without Northern Praetorian patch) falling back to UWE Northern Praetorian (5032401).
        var northernMod = BuildExternalModFromSpec(HiveId.Northern, includeCompanionPraetorian: false);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Northern Hive Race.mod", northernMod),
            ("Universal Wasteland Expansion.mod", BuildUweWithMidlandAndNorthern()),
            ("LateFacesMod.mod", lateMod));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var westernGroup = db.Find("42901-rebirth.mod")!;
        Assert.DoesNotContain(westernGroup.GetReferences("races"), r => r.TargetStringId == HiverRaceRegistry.SouthernWorkerId);

        var dialogueDb = new DialogueDatabase(db);
        var northWorkerGroup = dialogueDb.RaceGroupOf("11-Northern Hive Race.mod");
        var northFallbackPraeGroup = dialogueDb.RaceGroupOf("5032401-Universal Wasteland Expansion.mod");
        Assert.Equal("10-Northern Hive Race.mod", northWorkerGroup?.Group);
        Assert.Equal(northWorkerGroup?.Group, northFallbackPraeGroup?.Group);
    }

    [Fact]
    public void QueenRetextureAndUnlockRacesUninstallRecoveryAndExplicitQueenSpeedFloor()
    {
        using var harness = new CompatTestHarness();
        var phStub = CompatTestHarness.BuildPlayableHiversStub();
        var fastQueen = phStub.Records.Single(r => r.StringId == HiverRaceRegistry.SouthernQueenId);
        fastQueen.Ints["speed min skill"] = 75;
        fastQueen.Ints["speed max skill"] = 120;

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", phStub));
        CompatTestHarness.RunDataPhase(db);

        // Explicit Queen authored faster than 60/90 keeps its higher speed floor.
        Assert.Equal(75, db.Find(HiverRaceRegistry.SouthernQueenId)!.GetInt("speed min skill", 0));
        Assert.Equal(120, db.Find(HiverRaceRegistry.SouthernQueenId)!.GetInt("speed max skill", 0));

        // Uninstall recovery for QueenRetexture (1535101 / 1535099) and UnlockRaces (1535114).
        SavedHiverRecoveryRuntime.Bind(_ => { });
        var qrSouth = MakeSaveCharacter("QR South Queen", "13-PlayableHivers.mod", "1535101-QueenRetexture.mod");
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(qrSouth, db));
        Assert.Equal(HiverRaceRegistry.SouthernQueenId, qrSouth.Appearance!.References["race"][0].TargetStringId);

        var qrDead = MakeSaveCharacter("QR Fog Queen", "13-PlayableHivers.mod", "1535099-QueenRetexture.mod");
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(qrDead, db));
        Assert.Equal(HiverRaceRegistry.DeadhiveQueenId, qrDead.Appearance!.References["race"][0].TargetStringId);

        var unlockedQueen = MakeSaveCharacter("UnlockRaces Queen", "13-PlayableHivers.mod", "1535114-UnlockRaces.mod");
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(unlockedQueen, db));
        Assert.Equal(HiverRaceRegistry.WesternQueenId, unlockedQueen.Appearance!.References["race"][0].TargetStringId);
    }

    [Fact]
    public void HiveLifeAllFourLineagesVeilEasternVisceralAshenAndDarkPuppyWorkCleanly()
    {
        using var harness = new CompatTestHarness();
        var hiveLifeMod = new FcsFile { Author = "HiveLife", NextId = 5007500 };
        AddSpecToFile(hiveLifeMod, HiveId.Ashland);
        AddSpecToFile(hiveLifeMod, HiveId.Feral);
        AddSpecToFile(hiveLifeMod, HiveId.Sandstorm);
        AddSpecToFile(hiveLifeMod, HiveId.Swampland);

        var veilMod = BuildExternalModFromSpec(HiveId.Veil, includeCompanionPraetorian: false);
        var veilPraeMod = new FcsFile { Author = "VeilPrae", NextId = 20 };
        veilPraeMod.Records.Add(MakeRace("10-Veil_Hive_Praetorian.mod", "Veil Hive Praetorian", playable: true, hunger: 3.0f, minSpeed: 60, maxSpeed: 90));

        var uhmMod = BuildMinimalUhmMod();
        AddSpecToFile(uhmMod, HiveId.Eastern);

        var ashenMod = BuildExternalModFromSpec(HiveId.Ashen);
        var visceralMod = BuildExternalModFromSpec(HiveId.Visceral);
        visceralMod.Records.Single(r => r.StringId == "13-Ashen_Hive.mod").Ints["extra attack slots"] = 3;
        visceralMod.Records.Single(r => r.StringId == "99-Ashen_Hive.mod").Floats["hunger rate"] = 0.7f;

        var darkMod = BuildExternalModFromSpec(HiveId.Dark);
        darkMod.Records.Add(MakeRace("5131069-Dark Hive.mod", "Queen's Puppy", playable: false, hunger: 1.0f, minSpeed: 60, maxSpeed: 90));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("hivelife.mod", hiveLifeMod),
            ("Veil_Hive.mod", veilMod),
            ("Veil_Hive_Praetorian.mod", veilPraeMod),
            ("Ultimate Hive Mod.mod", uhmMod),
            ("Ashen_HIve.mod", ashenMod),
            ("Visceral_hive.mod", visceralMod),
            ("Dark Hive.mod", darkMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.EnableFeralCompat)] = false,
            });
        Assert.Empty(run.Errors);

        var lineages = HiveLineageRegistry.ForDatabase(db);
        // Hive Life: Ashland, Sandstorm, Swampland active; Feral disabled & untouched!
        Assert.True(lineages.IsHiveEnabled(HiveId.Ashland));
        Assert.True(lineages.IsHiveEnabled(HiveId.Sandstorm));
        Assert.True(lineages.IsHiveEnabled(HiveId.Swampland));
        Assert.False(lineages.IsHiveEnabled(HiveId.Feral));
        Assert.Null(db.Find("175-PlayableHivers.mod"));

        // Veil 5 castes + factionless TryGetNpcHive fallback
        Assert.True(lineages.TryGetPlayableHive("10-Veil_Hive_Praetorian.mod", out var veilHive) && veilHive == HiveId.Veil);
        Assert.True(lineages.TryGetNpcHive("14-Veil_Hive.mod", out var veilNpc) && veilNpc == HiveId.Veil);

        // Eastern Hive active with faction & start
        Assert.True(lineages.IsHiveEnabled(HiveId.Eastern));
        Assert.True(lineages.TryGetFactionHive("44-Ultimate Hive Mod.mod", out var eastNpc) && eastNpc == HiveId.Eastern);
        Assert.True(lineages.IsHiveStart("780-Ultimate Hive Mod.mod"));

        // Visceral + Ashen simultaneous: preserves Apex Soldier 3 attack slots & Visceral Queen 0.7 hunger rate
        Assert.True(lineages.IsHiveEnabled(HiveId.Ashen));
        Assert.True(lineages.IsHiveEnabled(HiveId.Visceral));
        Assert.Equal(3, db.Find("13-Ashen_Hive.mod")!.GetInt("extra attack slots", 0));
        Assert.Equal(0.7f, db.Find("99-Ashen_Hive.mod")!.GetFloat("hunger rate", 0f), precision: 2);

        // Dark Queen's Puppy excluded
        Assert.False(lineages.TryGetPlayableHive("5131069-Dark Hive.mod", out _));
        Assert.False(db.Find("5131069-Dark Hive.mod")!.GetBool("playable", false));
    }

    [Fact]
    public void ExternalQueenBirthsAllFiveCastesAndExternalHiverFeedsCleanlyAtRuntime()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("Dark Hive.mod", BuildExternalModFromSpec(HiveId.Dark)),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(db));

        try
        {
            var settings = new HiveSettings
            {
                AllowQueenBirths = true,
                AllowQueenOffspring = true,
                AllowHivesExpandedPraetorianBirths = true,
                DarkConsumeCorpses = true,
                DarkAttackedOnSight = true,
            };
            settings.ApplyAvailability(
                HiveLineageRegistry.ForDatabase(db),
                hasQueenRetexture: false,
                hasUnlockedSubraces: false,
                hasHivesExpanded: false);
            var bridge = new SettingsBridge(settings);
            var spawnedRecords = new List<string>();
            var birthSystem = new BirthSystem(
                spawnIntoPlayerSquad: (world, squadId, recordId, pos) =>
                {
                    spawnedRecords.Add(recordId);
                    return world.Characters.Spawn(
                        new CharacterHot { Alive = true, Position = new Vector3(pos.X, 0f, pos.Y), MaxSpeed = 50f, WalkSpeed = 20f },
                        new CharacterCold
                        {
                            Name = recordId,
                            IsPlayer = true,
                            Faction = 0,
                            SquadId = squadId,
                            Medical = new MedicalState([new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f)]),
                        },
                        world.Tick);
                },
                openCharacterEditor: (_, _) => { },
                log: _ => { },
                offspring: new OffspringHub(),
                settings: bridge);
            var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, bindBloodRuntime: false);

            using var testWorld = new MeitouTestWorld(modSystems: [birthSystem, feedSystem]);
            var darkQueen = testWorld.SpawnPlayer(
                "Dark Queen",
                new Vector3(10f, 0f, 10f),
                race: new RaceData { StringId = "5007287-Dark Hive.mod", Name = "Dark Hive Queen" });

            foreach (var kind in new[] { BirthKind.Worker, BirthKind.Soldier, BirthKind.Prince, BirthKind.Queen, BirthKind.GiantPraetorian })
            {
                darkQueen.Cold.Medical!.Hunger = 3.0f;
                testWorld.World.Commands.Enqueue(new QueenBirthCommand(darkQueen.Id, kind) { Tick = testWorld.World.Tick });
                testWorld.RunTicks(1);
            }

            Assert.Equal(
                ["135-PlayableHivers.mod", "136-PlayableHivers.mod", "137-PlayableHivers.mod", "138-PlayableHivers.mod", "139-PlayableHivers.mod"],
                spawnedRecords);

            // External Dark Hive Worker can feed on a corpse when DarkConsumeCorpses = true.
            var darkWorker = testWorld.SpawnPlayer(
                "Dark Worker",
                Vector3.Zero,
                race: new RaceData { StringId = "5007275-Dark Hive.mod", Name = "Dark Hive Worker" });
            darkWorker.Cold.Medical!.Hunger = 1.0f;
            var corpse = testWorld.SpawnNpc("Bandit", new Vector3(1f, 0f, 0f), isDead: true);
            corpse.Cold.Race = new RaceData { StringId = CompatTestHarness.VanillaGreenlanderId, Name = "Greenlander" };

            testWorld.World.Commands.Enqueue(new FogmenFeedCommand(darkWorker.Id, corpse.Id) { Tick = testWorld.World.Tick });
            testWorld.RunTicks(60);
            Assert.True(darkWorker.Cold.Medical.Hunger > 1.0f);
        }
        finally
        {
            HiveLineageRegistry.ResetRuntime();
        }
    }

    static FcsFile BuildExternalModFromSpec(HiveId hive, bool includeCompanionPraetorian = true)
    {
        var mod = new FcsFile { Author = "Test", NextId = 5009000 };
        AddSpecToFile(mod, hive, includeCompanionPraetorian);
        return mod;
    }

    static void AddSpecToFile(FcsFile mod, HiveId hive, bool includeCompanionPraetorian = true)
    {
        Assert.True(HiveLineageRegistry.TryGetExternalSpec(hive, out var spec));
        var group = new FcsRecord { StringId = spec!.PrimaryRaceGroupId, RecordType = FcsRecordType.RaceGroup, Name = spec.DisplayName };
        var groupRefs = new List<FcsReference>();

        void AddRace(string? id, string suffix, float hunger = 0.6f)
        {
            if (string.IsNullOrEmpty(id))
                return;
            mod.Records.Add(MakeRace(id, $"{spec.DisplayName} {suffix}", playable: true, hunger: hunger, minSpeed: 60, maxSpeed: 90));
            groupRefs.Add(new FcsReference(id, 0, 0, 0));
        }

        AddRace(spec.SourceWorkerId, "Worker");
        AddRace(spec.SourceSoldierId, "Soldier");
        AddRace(spec.SourcePrinceId, "Prince");
        if (spec.QueenPatchModFile is null)
            AddRace(spec.SourceQueenId, "Queen", hunger: 3.0f);
        if (includeCompanionPraetorian || spec.PraetorianPatchModFile is null)
            AddRace(spec.SourcePraetorianId, "Praetorian", hunger: 3.0f);

        group.References["races"] = groupRefs;
        mod.Records.Add(group);

        foreach (string factionId in spec.NpcFactionIds)
            mod.Records.Add(new FcsRecord { StringId = factionId, RecordType = FcsRecordType.Faction, Name = spec.DisplayName });
        foreach (string startId in spec.ModStartIds)
        {
            if (!mod.Records.Any(r => r.StringId == startId))
                mod.Records.Add(new FcsRecord { StringId = startId, RecordType = FcsRecordType.NewGameStartoff, Name = $"{spec.DisplayName} Start" });
        }
    }

    static FcsFile BuildUweWithMidlandAndNorthern()
    {
        var mod = new FcsFile { Author = "UWE", NextId = 5090000 };
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.LeisureAnimationFileId, RecordType = FcsRecordType.AnimationFile, Name = "Leisure Objects" });
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.GetOutOfBedGoalId, RecordType = FcsRecordType.AiTask, Name = "Get Out Of Bed" });
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.UweDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" });
        mod.Records.Add(new FcsRecord { StringId = HiveLineageRegistry.UweWrathOfTheFogStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "Wrath of the Fog" });

        AddSpecToFile(mod, HiveId.Midland);

        var uweNorthGroup = new FcsRecord { StringId = "5007825-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        mod.Records.Add(MakeRace("1531909-Northern Hivers.mod", "Northern Worker", playable: true, hunger: 0.6f, minSpeed: 60, maxSpeed: 90));
        mod.Records.Add(MakeRace("1531906-Northern Hivers.mod", "Northern Soldier", playable: true, hunger: 0.6f, minSpeed: 60, maxSpeed: 90));
        mod.Records.Add(MakeRace("1531900-Northern Hivers.mod", "Northern Prince", playable: true, hunger: 0.6f, minSpeed: 60, maxSpeed: 90));
        mod.Records.Add(MakeRace("2759081-Hiver Expansion.mod", "Northern Queen", playable: true, hunger: 3.0f, minSpeed: 60, maxSpeed: 90));
        mod.Records.Add(MakeRace("5032401-Universal Wasteland Expansion.mod", "Northern Praetorian", playable: true, hunger: 3.0f, minSpeed: 60, maxSpeed: 90));
        uweNorthGroup.References["races"] =
        [
            new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531906-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531900-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("2759081-Hiver Expansion.mod", 0, 0, 0),
            new FcsReference("5032401-Universal Wasteland Expansion.mod", 0, 0, 0),
        ];
        mod.Records.Add(uweNorthGroup);
        return mod;
    }

    static FcsFile BuildMinimalUhmMod()
    {
        var mod = new FcsFile { Author = "UHM", NextId = 900 };
        mod.Records.Add(new FcsRecord { StringId = HiveLineageRegistry.UhmDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" });
        return mod;
    }

    static FcsRecord MakeRace(string id, string name, bool playable, float hunger, int minSpeed, int maxSpeed)
    {
        var race = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        race.Bools["playable"] = playable;
        race.Floats["hunger rate"] = hunger;
        race.Ints["speed min skill"] = minSpeed;
        race.Ints["speed max skill"] = maxSpeed;
        race.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        return race;
    }

    static SaveCharacter MakeSaveCharacter(string name, string recordId, string raceId)
    {
        var appearance = new FcsRecord { RecordType = FcsRecordType.CharacterAppearance, StringId = "app-1", Name = "app" };
        appearance.References["race"] = [new FcsReference(raceId, 0, 0, 0)];
        var gameState = new FcsRecord { StringId = "gs-1", RecordType = FcsRecordType.Character, Name = name };
        var instance = new FcsInstance { Id = "inst-1" };
        var platoon = new SavePlatoon(new FcsRecord { Name = "Player" }, file: null);
        return new SaveCharacter(platoon, instance)
        {
            GameState = gameState,
            RecordId = recordId,
            Appearance = appearance,
        };
    }
}
