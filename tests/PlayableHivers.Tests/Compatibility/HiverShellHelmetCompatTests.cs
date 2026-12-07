using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Verifies unified post-FCS-merge Hiver headgear and shirt rules: vanilla <c>no hats = true</c> on Soldiers
/// and Praetorians when <c>Hiver Shell</c> is absent, automatic <c>Hiver Shell</c>-only unlock for all playable
/// Hivers/Soldiers/Praetorians when any mod provides <c>Hiver Shell</c> (excluding normal helmets), and
/// non-Queen Hiver shirt / <c>Hiver Exoskeleton</c> access while preserving vanilla Human shirt exclusions.
/// </summary>
[Collection("HarmonyTests")]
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
        // (including Primordial Praetorian whose patch shipped with no hats = false).
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            "5007301-Radiant Ancient Hive.mod", // Primordial Soldier
            "10-Radiant Primordial Hive - Praetorian Patch.mod", // Primordial Praetorian (normalized from no hats = false)
            "13-Veil_Hive.mod", // Veil Soldier
            "10-Veil_Hive_Praetorian.mod", // Veil Praetorian
        })
        {
            var race = db.Find(raceId);
            Assert.NotNull(race);
            Assert.True(race.GetBool("no hats", false), $"Expected {raceId} to have no hats = true");
        }

        // Workers, Princes, and Queens keep normal helmet slots (no hats = false).
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.WesternQueenId,
            "5007304-Radiant Ancient Hive.mod",
            "5007305-Radiant Ancient Hive.mod",
            "5011714-Radiant Ancient Hive.mod",
            "14-Veil_Hive.mod",
        })
        {
            Assert.False(db.Find(raceId)!.GetBool("no hats", false), $"Expected non-soldier {raceId} to keep no hats = false");
        }
    }

    [Theory]
    [InlineData("JhmOnly", true, false, false)]
    [InlineData("UhmOnly", false, true, false)]
    [InlineData("BothJhmAndUhm", true, true, false)]
    [InlineData("StandaloneHiverShellOnly", false, false, true)]
    public void WhenHiverShellIsPresentAllHiversAndSoldiersCanWearItWhileNormalHelmetsStayExcludedFromSoldiers(
        string scenario,
        bool includeJhm,
        bool includeUhm,
        bool includeStandaloneShell)
    {
        _ = scenario;
        using var harness = new CompatTestHarness();
        var mods = BuildFullHelmetScenarioMods(includeJhm, includeUhm, includeStandaloneShell);
        var db = harness.Load([.. mods]);

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var hiverShell = db.Find(CompatRaceMechanics.HiverShellId)!;
        var samuraiHelmet = db.Find(SamuraiHelmetId)!;
        var heHiveHelmet = db.Find(HeHiveHelmetId)!;
        var uweColoredHelmet = db.Find(UweColoredHiveHelmetId)!;

        // 1. ALL Soldiers & Praetorians unlock no hats = false so they can wear Hiver Shell,
        //    are allowed on Hiver Shell, and are excluded from normal/colored helmets.
        foreach (string soldierOrPraeId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            "5007284-Dark Hive.mod",
            "5007285-Dark Hive.mod",
            "13-Veil_Hive.mod",
            "10-Veil_Hive_Praetorian.mod",
        })
        {
            var race = db.Find(soldierOrPraeId)!;
            Assert.False(race.GetBool("no hats", true), $"Expected {soldierOrPraeId} to have no hats = false when Hiver Shell is loaded");
            Assert.True(RaceLimiter.Allows(hiverShell, race), $"Expected Hiver Shell to allow {soldierOrPraeId}");
            Assert.False(RaceLimiter.Allows(samuraiHelmet, race), $"Expected Samurai Helmet to exclude {soldierOrPraeId}");
            Assert.False(RaceLimiter.Allows(heHiveHelmet, race), $"Expected HE Hive Helmet to exclude {soldierOrPraeId}");
            Assert.False(RaceLimiter.Allows(uweColoredHelmet, race), $"Expected UWE colored Hive Helmet to exclude {soldierOrPraeId}");
        }

        // 2. ALL non-Soldier Hivers (Workers, Princes, Queens) can ALSO wear Hiver Shell AND normal/Hive helmets!
        foreach (string hiverId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            CompatTestHarness.VanillaHivePrinceId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            "5007275-Dark Hive.mod",
            "14-Veil_Hive.mod",
        })
        {
            var race = db.Find(hiverId)!;
            Assert.True(RaceLimiter.Allows(hiverShell, race), $"Expected Hiver Shell to allow {hiverId}");
            Assert.True(RaceLimiter.Allows(samuraiHelmet, race), $"Expected Samurai Helmet to allow {hiverId}");
        }
    }

    [Fact]
    public void AllNonQueenHiversCanWearHiverShirtsAndExoskeletonWhileKeepingHumanAndModAuthorExclusions()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithHelmets();

        // Vanilla Hiver Chain Shirt (slot=8, whitelists vanilla non-Queen Hivers only — NOT Queens, NOT Praetorians, NOT external)
        const string HiverChainShirtId = "1534053-Newwworld Plus.mod";
        var hiverChainShirt = new FcsRecord { StringId = HiverChainShirtId, RecordType = FcsRecordType.Armour, Name = "Hiver Chain Shirt" };
        hiverChainShirt.Ints["slot"] = 8;
        hiverChainShirt.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        baseMod.Records.Add(hiverChainShirt);

        // Vanilla Human Dark Leather Shirt (slot=8, excludes vanilla Hivers — does NOT list HE Praetorians or external Hives!)
        const string DarkLeatherShirtId = "2214-gamedata.base";
        var darkLeatherShirt = new FcsRecord { StringId = DarkLeatherShirtId, RecordType = FcsRecordType.Armour, Name = "Dark Leather Shirt" };
        darkLeatherShirt.Ints["slot"] = 8;
        darkLeatherShirt.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        baseMod.Records.Add(darkLeatherShirt);

        // Mod-author Skeleton-only shirt (slot=8, whitelists Skeleton only — must NEVER allow Hivers!)
        const string SkeletonShirtId = "90099-custom.mod";
        var skeletonShirt = new FcsRecord { StringId = SkeletonShirtId, RecordType = FcsRecordType.Armour, Name = "Skeleton Frame Liner" };
        skeletonShirt.Ints["slot"] = 8;
        skeletonShirt.References["races"] = [new FcsReference("30-gamedata.base", 0, 0, 0)];
        baseMod.Records.Add(skeletonShirt);

        // Vanilla Deadhive & Queen start with no shirts = true
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveWorkerId).Bools["no shirts"] = true;
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveSoldierId).Bools["no shirts"] = true;
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhivePrinceId).Bools["no shirts"] = true;
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaHiveQueenId).Bools["no shirts"] = true;

        var heMod = BuildHivesExpandedWithHelmet();
        // HE Hiver undershirt (slot=8, whitelists vanilla Western Hivers)
        const string HeShirtId = "1535999-Hiver_Expansion.mod";
        var heShirt = new FcsRecord { StringId = HeShirtId, RecordType = FcsRecordType.Armour, Name = "Hive Carapace Undershirt" };
        heShirt.Ints["slot"] = 8;
        heShirt.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        heMod.Records.Add(heShirt);

        // Standalone Hiver Exoskeleton (slot=8)
        var shellMod = new FcsFile { Author = "Shell", Description = "Hiver Shell Experiment", NextId = 1532600 };
        var exo = new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" };
        exo.Ints["slot"] = 8;
        exo.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0)];
        shellMod.Records.Add(exo);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, heMod),
            ("Hiver Shell Experiment.mod", shellMod),
            ("Veil_Hive.mod", BuildVeilHiveMod()),
            ("Veil_Hive_Praetorian.mod", BuildVeilPraetorianPatchMod()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var chainShirtRec = db.Find(HiverChainShirtId)!;
        var heShirtRec = db.Find(HeShirtId)!;
        var exoRec = db.Find(CompatRaceMechanics.HiverExoskeletonId)!;
        var humanShirtRec = db.Find(DarkLeatherShirtId)!;
        var skelShirtRec = db.Find(SkeletonShirtId)!;

        // 1. All non-Queen Hivers (Western, Southern, Deadhive, Praetorians, Veil) have no shirts = false,
        //    CAN wear Hiver shirts / HE shirts / Hiver Exoskeleton, and CANNOT wear Human shirts or Skeleton-only shirts!
        foreach (string nonQueenId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            "14-Veil_Hive.mod",
            "13-Veil_Hive.mod",
            "10-Veil_Hive_Praetorian.mod",
        })
        {
            var race = db.Find(nonQueenId)!;
            Assert.False(race.GetBool("no shirts", false), $"Expected non-Queen {nonQueenId} to have no shirts = false");
            Assert.True(RaceLimiter.Allows(chainShirtRec, race), $"Expected Hiver Chain Shirt to allow {nonQueenId}");
            Assert.True(RaceLimiter.Allows(heShirtRec, race), $"Expected HE Hive Shirt to allow {nonQueenId}");
            Assert.True(RaceLimiter.Allows(exoRec, race), $"Expected Hiver Exoskeleton to allow {nonQueenId}");
            Assert.False(RaceLimiter.Allows(humanShirtRec, race), $"Expected Dark Leather Shirt to keep excluding {nonQueenId}");
            Assert.False(RaceLimiter.Allows(skelShirtRec, race), $"Expected Skeleton-only shirt to keep excluding {nonQueenId}");
        }

        // 2. Queens keep vanilla no shirts = true (no upstream Queen shirt unlock) and stay excluded from non-Queen Hiver shirts.
        var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
        Assert.True(westQueen.GetBool("no shirts", false));
        Assert.False(RaceLimiter.Allows(chainShirtRec, westQueen));
        Assert.False(RaceLimiter.Allows(heShirtRec, westQueen));
        Assert.False(RaceLimiter.Allows(humanShirtRec, westQueen));
    }

    // ==================== Synthetic Fixtures ====================

    static List<(string, FcsFile)> BuildFullHelmetScenarioMods(bool includeJhm, bool includeUhm, bool includeStandaloneShell = false)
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
        if (includeStandaloneShell)
            mods.Add(("Hiver Shell Experiment.mod", BuildStandaloneHiverShellMod()));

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

    static FcsFile BuildStandaloneHiverShellMod()
    {
        var mod = new FcsFile { Author = "ShellAuthor", Description = "Standalone Hiver Shell Experiment", NextId = 1532600 };
        var shell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = 3;
        shell.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
        ];
        mod.Records.Add(shell);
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
