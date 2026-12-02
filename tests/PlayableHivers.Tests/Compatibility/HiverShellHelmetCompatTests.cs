using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies standardized <c>no hats = true</c> across all playable Hive Soldiers and Praetorians as base
/// Playable Hivers behavior, and <c>Just a Hiver Mod</c> / <c>Ultimate Hive Mod</c> <c>Hiver Shell</c>
/// helmet extension gated by <see cref="HiveSettings.ApplyHiverShellHelmets"/>.
/// </summary>
public sealed class HiverShellHelmetCompatTests
{
    const string SamuraiHelmetId = "2145-gamedata.base";
    const string HeHiveHelmetId = "1535149-Hiver_Expansion.mod";
    const string DarkSamuraiHelmetId = "5131233-Dark Hive.mod";
    const string UweColoredHiveHelmetId = "5022974-Universal Wasteland Expansion.mod";

    [Fact]
    public void BaseStandardizationWithoutJhmOrUhmNormalizesAllSoldiersAndPraetoriansToNoHats()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithHelmets();
        var primMod = BuildPrimordialHiveMod();
        var primPraeMod = BuildPrimordialPraetorianPatchWithNoHatsFalse();
        var veilMod = BuildVeilHiveMod();
        var veilPraeMod = BuildVeilPraetorianPatchMod();

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            ("Radiant Ancient Hive.mod", primMod),
            ("Radiant Primordial Hive - Praetorian Patch.mod", primPraeMod),
            ("Veil_Hive.mod", veilMod),
            ("Veil_Hive_Praetorian.mod", veilPraeMod));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        // Every built-in and external playable Soldier & Praetorian is standardized to no hats = true
        // (including Primordial Praetorian 114 whose patch shipped with no hats = false).
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            "111-PlayableHivers.mod", // Primordial Soldier
            "114-PlayableHivers.mod", // Primordial Praetorian (normalized from source no hats = false!)
            "141-PlayableHivers.mod", // Veil Soldier
            "144-PlayableHivers.mod", // Veil Praetorian
        })
        {
            var race = db.Find(raceId);
            Assert.NotNull(race);
            Assert.True(race.GetBool("no hats", false), $"Expected {raceId} to have no hats = true in base PH");
        }

        // Workers, Princes, and Queens keep normal helmet slots (no hats = false).
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.WesternQueenId,
            "110-PlayableHivers.mod",
            "112-PlayableHivers.mod",
            "113-PlayableHivers.mod",
            "140-PlayableHivers.mod",
        })
        {
            Assert.False(db.Find(raceId)!.GetBool("no hats", false), $"Expected non-soldier {raceId} to keep no hats = false");
        }

        var settings = new HiveSettings();
        settings.ApplyAvailability(HiveLineageRegistry.ForDatabase(db), false, false, HivesExpanded.IsPresent(db));
        Assert.False(settings.ShowHiverShellCompat);
    }

    [Theory]
    [InlineData("JhmOnly", true, false)]
    [InlineData("UhmOnly", false, true)]
    [InlineData("BothJhmAndUhm", true, true)]
    public void HiverShellEnabledExtendsSlotAndHiverShellToAllSoldiersAndPraetoriansWhileExcludingNormalHelmets(
        string scenario,
        bool includeJhm,
        bool includeUhm)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = BuildFullHelmetScenarioMods(includeJhm, includeUhm);
        var db = harness.Load([.. mods]);

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        string[] allSoldiersAndPraetorians =
        [
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            "131-PlayableHivers.mod", // Dark Soldier
            "134-PlayableHivers.mod", // Dark Praetorian
            "141-PlayableHivers.mod", // Veil Soldier
            "144-PlayableHivers.mod", // Veil Praetorian
        ];

        var hiverShell = db.Find(CompatRaceMechanics.HiverShellId)!;
        var samuraiHelmet = db.Find(SamuraiHelmetId)!;
        var heHiveHelmet = db.Find(HeHiveHelmetId)!;
        var darkSamuraiHelmet = db.Find(DarkSamuraiHelmetId)!;
        var uweColoredHelmet = db.Find(UweColoredHiveHelmetId)!;

        foreach (string raceId in allSoldiersAndPraetorians)
        {
            var race = db.Find(raceId)!;
            Assert.False(race.GetBool("no hats", true), $"Expected {raceId} to have no hats = false when Hiver Shell compat is On");
            Assert.True(RaceLimiter.Allows(hiverShell, race), $"Expected Hiver Shell to allow {raceId}");
            Assert.Equal(1, hiverShell.GetReferences("races").Count(r => r.TargetStringId == raceId));

            // Normal / modded helmets (both exclude-based and UWE allowlist-based) must reject Soldiers & Praetorians.
            Assert.False(RaceLimiter.Allows(samuraiHelmet, race), $"Expected vanilla Samurai Helmet to reject {raceId}");
            Assert.False(RaceLimiter.Allows(heHiveHelmet, race), $"Expected Hives Expanded Hive Helmet to reject {raceId}");
            Assert.False(RaceLimiter.Allows(darkSamuraiHelmet, race), $"Expected Dark Samurai Helmet to reject {raceId}");
            Assert.False(RaceLimiter.Allows(uweColoredHelmet, race), $"Expected UWE colored Hive Helmet to reject {raceId}");
        }

        // Workers & Princes keep wearing normal / Hive helmets cleanly.
        foreach (string workerOrPrinceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernPrinceId,
            "130-PlayableHivers.mod",
            "140-PlayableHivers.mod",
        })
        {
            var race = db.Find(workerOrPrinceId)!;
            Assert.True(RaceLimiter.Allows(samuraiHelmet, race), $"Expected Samurai Helmet to allow {workerOrPrinceId}");
            Assert.True(RaceLimiter.Allows(heHiveHelmet, race), $"Expected HE Hive Helmet to allow {workerOrPrinceId}");
            Assert.True(RaceLimiter.Allows(uweColoredHelmet, race), $"Expected UWE colored Hive Helmet to allow {workerOrPrinceId}");
        }

        var settings = new HiveSettings();
        settings.ApplyAvailability(HiveLineageRegistry.ForDatabase(db), false, false, HivesExpanded.IsPresent(db));
        Assert.True(settings.ShowHiverShellCompat);
    }

    [Theory]
    [InlineData("JhmOnly", true, false)]
    [InlineData("UhmOnly", false, true)]
    [InlineData("BothJhmAndUhm", true, true)]
    public void HiverShellDisabledNormalizesAllSoldiersAndPraetoriansToNoHatsWhilePreservingShirtUnlocks(
        string scenario,
        bool includeJhm,
        bool includeUhm)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = BuildFullHelmetScenarioMods(includeJhm, includeUhm);
        var db = harness.Load([.. mods]);

        var userSettings = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.ApplyHiverShellHelmets)] = false,
        };

        var result = CompatTestHarness.RunDataPhase(db, userSettings: userSettings);
        Assert.Empty(result.Errors);

        // ALL Soldiers & Praetorians (including vanilla Western Soldier 18961!) are normalized back to no hats = true.
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            "131-PlayableHivers.mod",
            "134-PlayableHivers.mod",
            "141-PlayableHivers.mod",
            "144-PlayableHivers.mod",
        })
        {
            Assert.True(db.Find(raceId)!.GetBool("no hats", false), $"Expected {raceId} to revert to no hats = true when ApplyHiverShellHelmets = false");
        }

        // Deadhive & Queen shirt unlocks stay enabled independently of Hiver Shell helmets.
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveSoldierId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.WesternQueenId)!.GetBool("no shirts", true));

        // External non-UHM Veil Soldier/Praetorian are not added to Hiver Shell when disabled.
        var hiverShell = db.Find(CompatRaceMechanics.HiverShellId)!;
        Assert.DoesNotContain(hiverShell.GetReferences("races"), r => r.TargetStringId == "144-PlayableHivers.mod");
    }

    // ==================== Synthetic Fixtures ====================

    static List<(string, FcsFile)> BuildFullHelmetScenarioMods(bool includeJhm, bool includeUhm)
    {
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", BuildBaseWithHelmets()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, BuildHivesExpandedWithHelmet()),
            ("Dark Hive.mod", BuildDarkHiveWithHelmet()),
            ("Veil_Hive.mod", BuildVeilHiveMod()),
            ("Veil_Hive_Praetorian.mod", BuildVeilPraetorianPatchMod()),
            (UniversalWastelandExpansionCompat.ModFileName, BuildUweWithColoredHelmet()),
        };

        if (includeJhm)
            mods.Add((JustAHiverModCompat.ModFileName, BuildJhmWithHiverShell()));
        if (includeUhm)
            mods.Add((UltimateHiveModCompat.ModFileName, BuildUhmWithHiverShell()));

        return mods;
    }

    static FcsFile BuildBaseWithHelmets()
    {
        var mod = CompatTestHarness.BuildVanillaBase();
        // Match real vanilla Kenshi: all 3 core Soldiers have no hats = true.
        foreach (string soldierId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
        })
        {
            mod.Records.First(r => r.StringId == soldierId).Bools["no hats"] = true;
        }

        var samuraiHelmet = new FcsRecord { StringId = SamuraiHelmetId, RecordType = FcsRecordType.Armour, Name = "Samurai Helmet" };
        samuraiHelmet.Ints["slot"] = 3;
        mod.Records.Add(samuraiHelmet);
        return mod;
    }

    static FcsFile BuildHivesExpandedWithHelmet()
    {
        var mod = CompatTestHarness.BuildHivesExpandedMod();
        var hiveHelmet = new FcsRecord { StringId = HeHiveHelmetId, RecordType = FcsRecordType.Armour, Name = "Hive Helmet" };
        hiveHelmet.Ints["slot"] = 3;
        hiveHelmet.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, 0, 0, 0),
        ];
        mod.Records.Add(hiveHelmet);
        return mod;
    }

    static FcsFile BuildDarkHiveWithHelmet()
    {
        var mod = new FcsFile { Author = "Johnson", Description = "Synthetic Dark Hive", NextId = 5132400 };
        mod.Records.Add(MakeRace("5007275-Dark Hive.mod", "Dark Hive Worker", true, noHats: false));
        mod.Records.Add(MakeRace("5007284-Dark Hive.mod", "Dark Hive Soldier", true, noHats: true));
        mod.Records.Add(MakeRace("5007271-Dark Hive.mod", "Dark Hive Prince", true, noHats: false));
        mod.Records.Add(MakeRace("5007287-Dark Hive.mod", "Dark Hive Queen", false, noHats: false, isRobot: true));
        mod.Records.Add(MakeRace("5007285-Dark Hive.mod", "Dark Hive Praetorian", true, noHats: true));

        var group = new FcsRecord { StringId = "5007277-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        group.References["races"] =
        [
            new FcsReference("5007275-Dark Hive.mod", 0, 0, 0),
            new FcsReference("5007284-Dark Hive.mod", 0, 0, 0),
            new FcsReference("5007271-Dark Hive.mod", 0, 0, 0),
            new FcsReference("5007285-Dark Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(group);

        var darkHelm = new FcsRecord { StringId = DarkSamuraiHelmetId, RecordType = FcsRecordType.Armour, Name = "Dark Samurai Helmet" };
        darkHelm.Ints["slot"] = 3;
        mod.Records.Add(darkHelm);
        return mod;
    }

    static FcsFile BuildPrimordialHiveMod()
    {
        var mod = new FcsFile { Author = "Prim", Description = "Synthetic Primordial Hive", NextId = 5012000 };
        mod.Records.Add(MakeRace("5007304-Radiant Ancient Hive.mod", "Primordial Worker", true, noHats: false));
        mod.Records.Add(MakeRace("5007301-Radiant Ancient Hive.mod", "Primordial Soldier", true, noHats: true));
        mod.Records.Add(MakeRace("5007305-Radiant Ancient Hive.mod", "Primordial Prince", true, noHats: false));
        mod.Records.Add(MakeRace("5011714-Radiant Ancient Hive.mod", "Primordial Queen", false, noHats: false));

        var group = new FcsRecord { StringId = "5007296-Radiant Ancient Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Primordial Hive" };
        group.References["races"] =
        [
            new FcsReference("5007304-Radiant Ancient Hive.mod", 0, 0, 0),
            new FcsReference("5007301-Radiant Ancient Hive.mod", 0, 0, 0),
            new FcsReference("5007305-Radiant Ancient Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildPrimordialPraetorianPatchWithNoHatsFalse()
    {
        var mod = new FcsFile { Author = "PrimPatch", Description = "Synthetic Primordial Praetorian Patch", NextId = 50 };
        // Mirrors real Workshop 2702675879 quirk: shipped with no hats = false!
        mod.Records.Add(MakeRace("10-Radiant Primordial Hive - Praetorian Patch.mod", "Primordial Hive Praetorian", true, noHats: false));
        return mod;
    }

    static FcsFile BuildVeilHiveMod()
    {
        var mod = new FcsFile { Author = "Veil", Description = "Synthetic Veil Hive", NextId = 50 };
        mod.Records.Add(MakeRace("14-Veil_Hive.mod", "Veil Worker", true, noHats: false));
        mod.Records.Add(MakeRace("13-Veil_Hive.mod", "Veil Soldier", true, noHats: true));
        mod.Records.Add(MakeRace("11-Veil_Hive.mod", "Veil Prince", true, noHats: false));
        mod.Records.Add(MakeRace("12-Veil_Hive.mod", "Veil Queen", false, noHats: false));

        var group = new FcsRecord { StringId = "10-Veil_Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Veil Hive" };
        group.References["races"] =
        [
            new FcsReference("14-Veil_Hive.mod", 0, 0, 0),
            new FcsReference("13-Veil_Hive.mod", 0, 0, 0),
            new FcsReference("11-Veil_Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildVeilPraetorianPatchMod()
    {
        var mod = new FcsFile { Author = "VeilPatch", Description = "Synthetic Veil Praetorian", NextId = 50 };
        mod.Records.Add(MakeRace("10-Veil_Hive_Praetorian.mod", "Veil Hive Praetorian", true, noHats: true));
        return mod;
    }

    static FcsFile BuildUweWithColoredHelmet()
    {
        var mod = new FcsFile { Author = "UWE", Description = "Synthetic UWE colored Hive Helmet", NextId = 5070000 };
        mod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });

        // Mirrors real UWE 5022974: slot=3 Hive Helmet whose races allowlist accidentally includes Soldiers & Praetorians!
        var coloredHelm = new FcsRecord { StringId = UweColoredHiveHelmetId, RecordType = FcsRecordType.Armour, Name = "Hive Helmet (colored)" };
        coloredHelm.Ints["slot"] = 3;
        coloredHelm.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
        ];
        mod.Records.Add(coloredHelm);
        return mod;
    }

    static FcsFile BuildJhmWithHiverShell()
    {
        var mod = new FcsFile { Author = "JHM", Description = "Synthetic JHM", NextId = 1532600 };

        var exo = new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" };
        exo.Ints["slot"] = 8;
        mod.Records.Add(exo);

        var shell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = 3;
        shell.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(shell);

        var westSoldier = new FcsRecord { StringId = CompatTestHarness.VanillaHiveSoldierId, RecordType = FcsRecordType.Race, Name = "Hive Soldier Drone", Flags = 1 };
        westSoldier.Bools["no hats"] = false;
        mod.Records.Add(westSoldier);

        var southSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "South Soldier", Flags = 1 };
        southSoldier.Bools["no hats"] = false;
        mod.Records.Add(southSoldier);

        var deadWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, RecordType = FcsRecordType.Race, Name = "Dead Worker", Flags = 1 };
        deadWorker.Bools["no shirts"] = false;
        mod.Records.Add(deadWorker);

        var deadSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveSoldierId, RecordType = FcsRecordType.Race, Name = "Dead Soldier", Flags = 1 };
        deadSoldier.Bools["no hats"] = false;
        deadSoldier.Bools["no shirts"] = false;
        mod.Records.Add(deadSoldier);

        var queen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        queen.Bools["no shirts"] = false;
        queen.References["natural armour"] =
        [
            new FcsReference(CompatRaceMechanics.HiverExoskeletonId, 0, 0, 0),
            new FcsReference(CompatRaceMechanics.HiverShellId, 0, 0, 0),
        ];
        mod.Records.Add(queen);

        var samuraiEdit = new FcsRecord { StringId = SamuraiHelmetId, RecordType = FcsRecordType.Armour, Name = "Samurai Helmet", Flags = 1 };
        samuraiEdit.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
        ];
        mod.Records.Add(samuraiEdit);

        return mod;
    }

    static FcsFile BuildUhmWithHiverShell()
    {
        var mod = new FcsFile { Author = "UHM", Description = "Synthetic UHM", NextId = 900 };

        var exo = new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" };
        exo.Ints["slot"] = 8;
        mod.Records.Add(exo);

        var shell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = 3;
        shell.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
            new FcsReference("5007284-Dark Hive.mod", 0, 0, 0),
            new FcsReference("5007285-Dark Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(shell);

        foreach (string id in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
            "5007284-Dark Hive.mod",
            "5007285-Dark Hive.mod",
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["no hats"] = false;
            r.Bools["no shirts"] = false;
            mod.Records.Add(r);
        }

        var deadWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, RecordType = FcsRecordType.Race, Name = "Dead Worker", Flags = 1 };
        deadWorker.Bools["no shirts"] = false;
        mod.Records.Add(deadWorker);

        var queen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        queen.Bools["self healing"] = true;
        queen.Bools["no shirts"] = false;
        queen.References["natural armour"] =
        [
            new FcsReference(CompatRaceMechanics.HiverExoskeletonId, 0, 0, 0),
            new FcsReference(CompatRaceMechanics.HiverShellId, 0, 0, 0),
        ];
        mod.Records.Add(queen);

        return mod;
    }

    static FcsRecord MakeRace(string id, string name, bool playable, bool noHats, bool isRobot = false)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = playable;
        r.Bools["is robot"] = isRobot;
        r.Bools["no hats"] = noHats;
        r.Floats["hunger rate"] = 0.6f;
        r.Ints["speed min skill"] = 70;
        r.Ints["speed max skill"] = 130;
        r.Ints["weather immunity0"] = 2;
        r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        r.Filenames["editor limits"] = "data/character/hive.limits";
        return r;
    }
}
