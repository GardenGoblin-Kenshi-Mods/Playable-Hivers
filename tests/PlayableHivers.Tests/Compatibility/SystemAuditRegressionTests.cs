using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.Save;
using Meitou.Data.Ui;
using Meitou.Localisation;
using Meitou.Simulation.Editing;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD regressions for the system-wide direct-base-races audit findings:
/// shirt exclusion precision, UWE+UHM opt-out isolation, UHM Praetorian float restore,
/// localized creation-screen standardization, Deadhive Queen DC_IS_SAME_RACE_AS_ME parity
/// across late-loaded unlockers, and seamless save migration / broken-stub recovery guards.
/// </summary>
public sealed class SystemAuditRegressionTests
{
    [Fact]
    public void ShirtRulesPreserveSoldierExcludedAndCasteSpecificShirtsAndUnblockExoskeleton()
    {
        using var harness = new CompatTestHarness();
        var baseMod = CompatTestHarness.BuildVanillaBase();

        // 1. Shirt excluding ONLY Soldier Drone (18961) -> Workers & Princes MUST stay allowed!
        const string soldierExcludedShirtId = "91001-custom.mod";
        var soldierExcludedShirt = new FcsRecord { StringId = soldierExcludedShirtId, RecordType = FcsRecordType.Armour, Name = "Slim Hive Tunic" };
        soldierExcludedShirt.Ints["slot"] = 8;
        soldierExcludedShirt.References["races exclude"] = [new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0)];
        baseMod.Records.Add(soldierExcludedShirt);

        // 2. Caste-specific Prince-only shirt (races = [5346]) -> Soldiers & Workers MUST NOT be added!
        const string princeOnlyShirtId = "91002-custom.mod";
        var princeOnlyShirt = new FcsRecord { StringId = princeOnlyShirtId, RecordType = FcsRecordType.Armour, Name = "Prince Silk Liner" };
        princeOnlyShirt.Ints["slot"] = 8;
        princeOnlyShirt.References["races"] = [new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0)];
        baseMod.Records.Add(princeOnlyShirt);

        // 3. Hiver Exoskeleton defined with races exclude instead of races whitelist -> non-Queens MUST be unblocked!
        var exo = new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" };
        exo.Ints["slot"] = 8;
        exo.References["races exclude"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        baseMod.Records.Add(exo);

        // 4. Custom Soldier+Praetorian helmet referencing HE Praetorian (1535109) when HE is NOT loaded, with Hiver Shell present
        var shell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = 3;
        shell.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0)];
        baseMod.Records.Add(shell);

        const string soldierPraeHelmId = "91003-custom.mod";
        var soldierPraeHelm = new FcsRecord { StringId = soldierPraeHelmId, RecordType = FcsRecordType.Armour, Name = "Soldier/Praetorian Crest" };
        soldierPraeHelm.Ints["slot"] = 3;
        soldierPraeHelm.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
        ];
        baseMod.Records.Add(soldierPraeHelm);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var westWorker = db.Find(CompatTestHarness.VanillaHiveWorkerId)!;
        var westSoldier = db.Find(CompatTestHarness.VanillaHiveSoldierId)!;
        var westPrince = db.Find(CompatTestHarness.VanillaHivePrinceId)!;
        var deadWorker = db.Find(HiverRaceRegistry.DeadhiveWorkerId)!;

        // Soldier-excluded shirt keeps Workers & Princes allowed!
        var slimTunic = db.Find(soldierExcludedShirtId)!;
        Assert.True(RaceLimiter.Allows(slimTunic, westWorker));
        Assert.True(RaceLimiter.Allows(slimTunic, westPrince));
        Assert.False(RaceLimiter.Allows(slimTunic, westSoldier));

        // Prince-only shirt stays Prince-only!
        var princeShirt = db.Find(princeOnlyShirtId)!;
        Assert.True(RaceLimiter.Allows(princeShirt, westPrince));
        Assert.False(RaceLimiter.Allows(princeShirt, westWorker));
        Assert.False(RaceLimiter.Allows(princeShirt, westSoldier));

        // Hiver Exoskeleton unblocks Deadhive Worker!
        Assert.True(RaceLimiter.Allows(db.Find(CompatRaceMechanics.HiverExoskeletonId)!, deadWorker));

        // Soldier+Praetorian helmet preserves Western Soldier even when Hives Expanded is not loaded!
        Assert.True(RaceLimiter.Allows(db.Find(soldierPraeHelmId)!, westSoldier));
    }

    [Fact]
    public void UweOffWithUhmOnPreservesUhmRebalanceAndUhmOffRestoresHivesExpandedPraetorianFloats()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        foreach (var rec in vanilla.Records.Where(r => r.RecordType == FcsRecordType.Race))
        {
            rec.Floats["heal rate"] = 1.0f;
            rec.Floats["min blood"] = 50f;
            rec.Floats["max blood"] = 50f;
            rec.Floats["vision range mult"] = 0.5f;
        }

        var cleanBase = harness.Load(("gamedata.base", vanilla));

        var he = CompatTestHarness.BuildHivesExpandedMod();
        var heWestPrae = he.Records.First(r => r.StringId == HiverRaceRegistry.HivesExpandedWesternPraetorianId);
        heWestPrae.Floats["heal rate"] = 1.0f;
        heWestPrae.Floats["strength"] = 1.1f;
        heWestPrae.Floats["hunger rate"] = 3.0f;

        var uwe = new FcsFile { Author = "UWE", Description = "UWE", NextId = 5070000 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var uweSouth = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, RecordType = FcsRecordType.Race, Name = "South", Flags = 1 };
        uweSouth.Floats["min blood"] = 35f;
        uweSouth.Floats["max blood"] = 70f;
        uwe.Records.Add(uweSouth);

        var uhm = new FcsFile { Author = "UHM", Description = "UHM", NextId = 800 };
        var uhmSouth = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, RecordType = FcsRecordType.Race, Name = "South", Flags = 1 };
        uhmSouth.Floats["heal rate"] = 2.2f;
        uhmSouth.Floats["max blood"] = 65f;
        uhm.Records.Add(uhmSouth);

        var uhmWestPrae = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian", Flags = 1 };
        uhmWestPrae.Floats["heal rate"] = 2.0f;
        uhmWestPrae.Floats["strength"] = 1.25f;
        uhmWestPrae.Floats["hunger rate"] = 2.5f;
        uhm.Records.Add(uhmWestPrae);

        // Case 1: UWE rebalance Off + UHM rebalance On -> UHM's edits on Southern Worker MUST NOT be wiped!
        var dbMixed = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, he),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            (UltimateHiveModCompat.ModFileName, uhm));

        CompatTestHarness.RunDataPhase(
            dbMixed,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUweHiveRebalance)] = false,
                [nameof(HiveSettings.UseUhmHiveRebalance)] = true,
            },
            cleanBase: cleanBase);

        Assert.Equal(2.2f, dbMixed.Find(HiverRaceRegistry.SouthernWorkerId)!.GetFloat("heal rate"), precision: 2);
        Assert.Equal(65f, dbMixed.Find(HiverRaceRegistry.SouthernWorkerId)!.GetFloat("max blood"), precision: 2);

        // Case 2: UHM rebalance Off -> Hives Expanded Praetorian floats restore to HE baseline (1.0 / 1.1 / 3.0)!
        var dbUhmOff = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, he),
            (UltimateHiveModCompat.ModFileName, uhm));

        CompatTestHarness.RunDataPhase(
            dbUhmOff,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUhmHiveRebalance)] = false,
            },
            cleanBase: cleanBase);

        var restoredPrae = dbUhmOff.Find(HiverRaceRegistry.WesternPraetorianId)!;
        Assert.Equal(1.0f, restoredPrae.GetFloat("heal rate"), precision: 2);
        Assert.Equal(1.1f, restoredPrae.GetFloat("strength"), precision: 2);
        Assert.Equal(3.0f, restoredPrae.GetFloat("hunger rate"), precision: 2);
    }

    [Fact]
    public void LocalizedCreationScreenStandardizerTranslatesWesternHiveWithoutEnglishRegression()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        // Load real German catalog for PlayableHivers
        string modRoot = LocateModRoot();
        var ownCatalog = new ModTranslations();
        Assert.True(ownCatalog.Add(modRoot, PlayableHiversLocalisation.TranslationDomain, "de"));
        var translator = PlayableHiversTranslator.FromCatalog(ownCatalog);
        var bridge = new SettingsBridge(new HiveSettings { StandardizeHiverRaceNames = true });

        var bindings = new UiBindings();
        bindings.Text["RaceText"] = "Schwarm"; // Simulated localized core group name already rendered by BindEditor
        bindings.Text["SubRaceText"] = "Schwarm-Arbeiterdrohne"; // Simulated localized core race name already rendered by BindEditor

        HiveCreationNameStandardizer.TryApplyToEditorBindings(
            bindings,
            EditKind.Creation,
            db,
            CompatTestHarness.VanillaHiveWorkerId,
            bridge,
            translator);

        // Western Hive must NOT overwrite localized core labels with untranslated English "Hive" / "Hive Worker Drone"!
        Assert.NotEqual("Hive", bindings.Text["RaceText"]);
        Assert.NotEqual("Hive Worker Drone", bindings.Text["SubRaceText"]);
    }

    [Theory]
    [InlineData("pru.mod", PlayableRacesUnlocked.DeadhiveGroupId)]
    [InlineData("UnlockedSubraces.mod", UnlockedSubraces.DeadhiveGroupId)]
    [InlineData("Ultimate Hive Mod.mod", HiveLineageRegistry.UhmDeadhiveGroupId)]
    public void DeadhiveQueenMaintainsSameRaceGroupParityWhenLateUnlockerAddsDeadhiveGroup(
        string unlockerModName,
        string duplicateGroupId)
    {
        using var harness = new CompatTestHarness();
        var unlocker = new FcsFile { Author = "Unlocker", Description = unlockerModName, NextId = 9000 };
        var dupGroup = new FcsRecord { StringId = duplicateGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Deadhive" };
        dupGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        unlocker.Records.Add(dupGroup);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (unlockerModName, unlocker));

        CompatTestHarness.RunDataPhase(db);

        var dlgDb = new DialogueDatabase(db);
        var workerGroup = dlgDb.RaceGroupOf(HiverRaceRegistry.DeadhiveWorkerId);
        var queenGroup = dlgDb.RaceGroupOf(HiverRaceRegistry.DeadhiveQueenId);
        Assert.NotNull(workerGroup);
        Assert.NotNull(queenGroup);
        Assert.Equal(workerGroup.Value.Group, queenGroup.Value.Group);
    }

    [Fact]
    public void SeamlessLegacyMigrationDoesNotWarnAndBrokenEmbeddedStubAndPearlExecutorRecoverCleanly()
    {
        using var harness = new CompatTestHarness();

        // 1. Seamless upgrade: 34-PlayableHivers.mod -> 57772-Newwworld.mod (NO warning banner, NO LogError)
        var dbUpgrade = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(dbUpgrade);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(dbUpgrade));

        var errors = new List<string>();
        SavedHiverRecoveryRuntime.Bind(errors.Add);
        SavedHiverRecoveryRuntime.ResetPendingCountForTests();

        var legacySouth = MakeSaveCharacter("Old South Drone", "10-PlayableHivers.mod", HiverRaceRegistry.LegacySouthernWorkerId);
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(legacySouth, dbUpgrade));
        Assert.Equal(HiverRaceRegistry.SouthernWorkerId, legacySouth.Appearance!.References["race"][0].TargetStringId);
        Assert.Equal(0, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());
        Assert.Empty(errors);

        // 2. Removed Hives Expanded while Pearl Hive embeds broken meshless 1535109 stub -> must fall back to 18961, NOT 1535109!
        var pearlWithStub = new FcsFile { Author = "Pearl", Description = "Pearl Hive", NextId = 5007400 };
        var brokenStub = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Broken Embedded Praetorian" };
        // No male mesh!
        pearlWithStub.Records.Add(brokenStub);
        var dbRemovedHe = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", pearlWithStub));
        CompatTestHarness.RunDataPhase(dbRemovedHe);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(dbRemovedHe));

        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        var praeChar = MakeSaveCharacter("Old Praetorian", "71-PlayableHivers.mod", HiverRaceRegistry.LegacyWesternPraetorianId);
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(praeChar, dbRemovedHe));
        Assert.Equal(CompatTestHarness.VanillaHiveSoldierId, praeChar.Appearance!.References["race"][0].TargetStringId);
        Assert.Equal(1, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());

        // 3. Removed Pearl Hive: PearlExecutorRaceId (5007342) + missing external RecordId recover cleanly!
        var phWithSoldierTemplate = CompatTestHarness.BuildPlayableHiversStub();
        phWithSoldierTemplate.Records.Add(new FcsRecord { StringId = "10-PlayableHivers.mod", RecordType = FcsRecordType.Character, Name = "Hive Soldier Drone" });
        var dbRemovedPearl = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", phWithSoldierTemplate));
        CompatTestHarness.RunDataPhase(dbRemovedPearl);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(dbRemovedPearl));

        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        var executorChar = MakeSaveCharacter("Old Pearl Executor", "999999-Pearl Hive.mod", HiveLineageRegistry.PearlExecutorRaceId);
        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(executorChar, dbRemovedPearl));
        Assert.Equal(CompatTestHarness.VanillaHiveSoldierId, executorChar.Appearance!.References["race"][0].TargetStringId);
        Assert.Equal("10-PlayableHivers.mod", executorChar.RecordId);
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

    static string LocateModRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && dir is not null; depth++, dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "locale")))
                return dir.FullName;
        }

        throw new DirectoryNotFoundException("Could not locate Playable Hivers mod root with locale/ directory.");
    }
}
