using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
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
    const string HiverChainShirtId = "1534053-Newwworld Plus.mod";
    const string DarkLeatherShirtId = "2214-gamedata.base";
    const string SkeletonShirtId = "90099-custom.mod";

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

        // Every built-in and external playable Soldier, Praetorian, AND Queen that authors no hats = true
        // preserves no hats = true when no explicit Soldier/Queen Hiver headgear is loaded,
        // while external mods authoring no hats = false (e.g. Primordial Praetorian patch) are respected.
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.WesternPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            HiverRaceRegistry.WesternQueenId,
            "5007301-Radiant Ancient Hive.mod", // Primordial Soldier
            "13-Veil_Hive.mod", // Veil Soldier
            "10-Veil_Hive_Praetorian.mod", // Veil Praetorian
        })
        {
            var race = db.Find(raceId);
            Assert.NotNull(race);
            Assert.True(race.GetBool("no hats", false), $"Expected {raceId} to have no hats = true");
        }

        // External FCS races authoring no hats = false are preserved when no Hiver headgear override is active.
        Assert.False(
            db.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!.GetBool("no hats", true),
            "Expected Primordial Praetorian's mod-authored no hats = false to be respected");
        Assert.False(
            db.Find("5011714-Radiant Ancient Hive.mod")!.GetBool("no hats", true),
            "Expected Primordial Queen's mod-authored no hats = false to be respected");

        // Workers and Princes keep normal helmet slots (no hats = false).
        foreach (string raceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernPrinceId,
            "5007304-Radiant Ancient Hive.mod",
            "5007305-Radiant Ancient Hive.mod",
            "14-Veil_Hive.mod",
        })
        {
            Assert.False(db.Find(raceId)!.GetBool("no hats", false), $"Expected Worker/Prince {raceId} to keep no hats = false");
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

        // 2. Workers and Princes can wear BOTH Hiver Shell AND normal helmets!
        foreach (string hiverId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            CompatTestHarness.VanillaHivePrinceId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhivePrinceId,
            "5007275-Dark Hive.mod",
            "14-Veil_Hive.mod",
        })
        {
            var race = db.Find(hiverId)!;
            Assert.True(RaceLimiter.Allows(hiverShell, race), $"Expected Hiver Shell to allow {hiverId}");
            Assert.True(RaceLimiter.Allows(samuraiHelmet, race), $"Expected Samurai Helmet to allow {hiverId}");
        }

        // 3. Queens unlock no hats = false for Hiver Shell while staying excluded from non-Queen helmets (Samurai Helmet).
        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var queen = db.Find(queenId)!;
            Assert.False(queen.GetBool("no hats", false), $"Expected {queenId} to have no hats = false when Hiver Shell is loaded");
            Assert.True(RaceLimiter.Allows(hiverShell, queen), $"Expected Hiver Shell to allow {queenId}");
            Assert.False(RaceLimiter.Allows(samuraiHelmet, queen), $"Expected Samurai Helmet to exclude {queenId}");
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

    [Fact]
    public void QueenShirtsStayDisabledAndStandardizedAcrossAllQueensWhenNoUnlockModIsLoaded()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithShirts();
        var darkHive = BuildDarkHiveWithHelmet();
        var veilHive = BuildVeilHiveMod();
        var pearlHive = BuildPearlHiveMod();
        var pearlQueenPatch = BuildPearlQueenPatchMod();
        var shellMod = BuildStandaloneHiverShellAndExoskeletonMod();

        // Simulate a mod forgetting to set no shirts on an external Queen (omitted bool defaults to false in RaceData.From):
        // standardization must explicitly enforce no shirts = true across ALL Queens when no Queen shirt unlock mod is loaded.
        darkHive.Records.First(r => r.StringId == "5007287-Dark Hive.mod").Bools.Remove("no shirts");
        veilHive.Records.First(r => r.StringId == "12-Veil_Hive.mod").Bools["no shirts"] = true;
        pearlQueenPatch.Records.First(r => r.StringId == "10-Pearl queen patch.mod").Bools["no shirts"] = true;

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Dark Hive.mod", darkHive),
            ("Veil_Hive.mod", veilHive),
            ("Pearl Hive.mod", pearlHive),
            ("Pearl queen patch.mod", pearlQueenPatch),
            ("Hiver Shell Experiment.mod", shellMod));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var chainShirt = db.Find(HiverChainShirtId)!;
        var exo = db.Find(CompatRaceMechanics.HiverExoskeletonId)!;
        var humanShirt = db.Find(DarkLeatherShirtId)!;

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
            "5007287-Dark Hive.mod",
            "12-Veil_Hive.mod",
            "10-Pearl queen patch.mod",
        })
        {
            var queen = db.Find(queenId)!;
            var decoded = RaceData.From(queen, db);
            Assert.True(queen.GetBool("no shirts", false), $"Expected {queenId} to have no shirts = true without a Queen shirt unlock mod");
            Assert.True(decoded.NoShirts, $"Expected decoded RaceData.NoShirts = true for {queenId}");
            Assert.False(RaceLimiter.Allows(chainShirt, queen), $"Expected {queenId} excluded from Hiver Chain Shirt without unlock mod");
            Assert.False(RaceLimiter.Allows(exo, queen), $"Expected {queenId} excluded from Hiver Exoskeleton without unlock mod");
            Assert.False(RaceLimiter.Allows(humanShirt, queen), $"Expected {queenId} excluded from Human shirt");
        }
    }

    [Theory]
    [InlineData("jhm")]
    [InlineData("uhm")]
    [InlineData("uwe")]
    public void VanillaQueenShirtUnlockModStandardizesNoShirtsFalseAndHiverShirtsAcrossAllQueens(string unlockProvider)
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithShirts();
        var heMod = BuildHivesExpandedWithHelmetAndShirt();
        var darkHive = BuildDarkHiveWithHelmet();
        darkHive.Records.First(r => r.StringId == "5007287-Dark Hive.mod").Bools["no shirts"] = true;
        var veilHive = BuildVeilHiveMod();
        veilHive.Records.First(r => r.StringId == "12-Veil_Hive.mod").Bools["no shirts"] = true;
        var pearlHive = BuildPearlHiveMod();
        var pearlQueenPatch = BuildPearlQueenPatchMod();
        pearlQueenPatch.Records.First(r => r.StringId == "10-Pearl queen patch.mod").Bools["no shirts"] = true;

        var providerMod = unlockProvider switch
        {
            "jhm" => (JustAHiverModCompat.ModFileName, BuildJhmWithHiverShell()),
            "uhm" => (UltimateHiveModCompat.ModFileName, BuildUhmWithHiverShell()),
            "uwe" => (UniversalWastelandExpansionCompat.ModFileName, BuildUweWithQueenShirtUnlock()),
            _ => throw new ArgumentOutOfRangeException(nameof(unlockProvider)),
        };

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            (HivesExpanded.ModFileName, heMod),
            ("Dark Hive.mod", darkHive),
            ("Veil_Hive.mod", veilHive),
            ("Pearl Hive.mod", pearlHive),
            ("Pearl queen patch.mod", pearlQueenPatch),
            providerMod);

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var chainShirt = db.Find(HiverChainShirtId)!;
        var heShirt = db.Find("1535999-Hiver_Expansion.mod")!;
        var exo = db.Find(CompatRaceMechanics.HiverExoskeletonId);
        var humanShirt = db.Find(DarkLeatherShirtId)!;
        var skelShirt = db.Find(SkeletonShirtId)!;

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
            "5007287-Dark Hive.mod",
            "12-Veil_Hive.mod",
            "10-Pearl queen patch.mod",
        })
        {
            var queen = db.Find(queenId)!;
            var decoded = RaceData.From(queen, db);
            Assert.False(queen.GetBool("no shirts", true), $"Expected {queenId} to have no shirts = false with {unlockProvider}");
            Assert.False(decoded.NoShirts, $"Expected decoded RaceData.NoShirts = false for {queenId} with {unlockProvider}");
            Assert.True(RaceLimiter.Allows(chainShirt, queen), $"Expected Hiver Chain Shirt to allow {queenId} with {unlockProvider}");
            Assert.True(RaceLimiter.Allows(heShirt, queen), $"Expected HE Hive Shirt to allow {queenId} with {unlockProvider}");
            if (exo is not null)
                Assert.True(RaceLimiter.Allows(exo, queen), $"Expected Hiver Exoskeleton to allow {queenId} with {unlockProvider}");
            Assert.False(RaceLimiter.Allows(humanShirt, queen), $"Expected Dark Leather Shirt to keep excluding {queenId}");
            Assert.False(RaceLimiter.Allows(skelShirt, queen), $"Expected Skeleton-only shirt to keep excluding {queenId}");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExternalQueenShirtUnlockModKeysStandardizedQueenShirtsAndRespectsDisableToggle(bool enableVisceral)
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithShirts();
        var darkHive = BuildDarkHiveWithHelmet();
        darkHive.Records.First(r => r.StringId == "5007287-Dark Hive.mod").Bools["no shirts"] = true;
        var veilHive = BuildVeilHiveMod();
        veilHive.Records.First(r => r.StringId == "12-Veil_Hive.mod").Bools["no shirts"] = true;
        var visceralHive = BuildVisceralHiveModWithQueenShirtsEnabled();

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Dark Hive.mod", darkHive),
            ("Veil_Hive.mod", veilHive),
            ("Ashen_Hive.mod", visceralHive));

        var result = CompatTestHarness.RunDataPhase(
            db,
            externalHiveEnables: new Dictionary<HiveId, bool>
            {
                [HiveId.Visceral] = enableVisceral,
            });
        Assert.Empty(result.Errors);

        var chainShirt = db.Find(HiverChainShirtId)!;
        var humanShirt = db.Find(DarkLeatherShirtId)!;

        string[] otherQueenIds =
        [
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
            "5007287-Dark Hive.mod",
            "12-Veil_Hive.mod",
        ];

        foreach (string queenId in otherQueenIds)
        {
            var queen = db.Find(queenId)!;
            Assert.Equal(!enableVisceral, queen.GetBool("no shirts", false));
            Assert.Equal(enableVisceral, RaceLimiter.Allows(chainShirt, queen));
            Assert.False(RaceLimiter.Allows(humanShirt, queen));
        }

        if (enableVisceral)
        {
            var visceralQueen = db.Find("99-Ashen_Hive.mod")!;
            Assert.False(visceralQueen.GetBool("no shirts", true));
            Assert.True(RaceLimiter.Allows(chainShirt, visceralQueen));
            Assert.False(RaceLimiter.Allows(humanShirt, visceralQueen));
        }
    }

    [Fact]
    public void PhantomStubQueenRecordsDoNotFalselyUnlockQueenShirts()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithShirts();

        // ACP-style phantom stub of Visceral Queen (no mesh/body/heads, only no shirts = false) must NOT trigger Queen shirt unlock!
        var acp = new FcsFile { Author = "ACP", Description = "Synthetic ACP with phantom Queen stub", NextId = 10 };
        var phantomQueen = new FcsRecord { StringId = "99-Ashen_Hive.mod", RecordType = FcsRecordType.Race, Name = "Visceral Hive Queen" };
        phantomQueen.Bools["no shirts"] = false;
        acp.Records.Add(phantomQueen);

        var db = harness.Load(
            ("gamedata.base", baseMod),
            ("Animation - Collection Pack.mod", acp),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            Assert.True(db.Find(queenId)!.GetBool("no shirts", false), $"Phantom stub must not unlock shirts for {queenId}");
        }
    }

    [Fact]
    public void HiveSoldierPlateArmorAllowsOnlySoldiersAndPraetoriansEvenWhenAcpWhitelistIncludesPrincesAndQueens()
    {
        using var harness = new CompatTestHarness();
        var baseMod = BuildBaseWithHelmets();
        var heMod = BuildHivesExpandedWithHelmet();
        const string HiveSoldierPlateId = "1535124-Hiver_Expansion.mod";
        var heSoldierPlate2 = new FcsRecord { StringId = HiveSoldierPlateId, RecordType = FcsRecordType.Armour, Name = "Hive Soldier Plate Armor" };
        heSoldierPlate2.Ints["slot"] = 5;
        heSoldierPlate2.Filenames["mesh"] = @".\mods\Hiver_Expansion\items\armour\meshes\HiveSoldierChest.mesh";
        heSoldierPlate2.References["races exclude"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        heMod.Records.Add(heSoldierPlate2);

        const string UweColoredSoldierPlateId = "5022988-Universal Wasteland Expansion.mod";
        var uweMod = BuildUweWithColoredHelmet();
        var uweSoldierPlate = new FcsRecord { StringId = UweColoredSoldierPlateId, RecordType = FcsRecordType.Armour, Name = "Hive Soldier Plate Armor (colored)" };
        uweSoldierPlate.Ints["slot"] = 5;
        uweSoldierPlate.Filenames["mesh"] = @".\data\items\armour\meshes\HiveSoldierChest.mesh";
        uweSoldierPlate.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, 0, 0, 0),
        ];
        uweMod.Records.Add(uweSoldierPlate);

        // Mirrors real Animation - Collection Pack.mod (3066628535): converts HE & UWE Soldier Plate Armors to
        // Ref[races] whitelists that erroneously include Princes & Queens while omitting Workers!
        var acpMod = new FcsFile { Author = "Anrhaa", Description = "Synthetic ACP polluting Soldier Plate", NextId = 10 };
        foreach (string plateId in new[] { CompatTestHarness.SoldierPlateArmorId, HiveSoldierPlateId, UweColoredSoldierPlateId })
        {
            var acpPlate = new FcsRecord { StringId = plateId, RecordType = FcsRecordType.Armour, Name = plateId, Flags = 0x0000BD00 };
            acpPlate.References["races"] =
            [
                new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, 0, 0, 0),
                // Erroneous ACP Prince & Queen entries:
                new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
                new FcsReference("5007271-Dark Hive.mod", 0, 0, 0),
                new FcsReference("5007287-Dark Hive.mod", 0, 0, 0),
                new FcsReference("11-Veil_Hive.mod", 0, 0, 0),
                new FcsReference("12-Veil_Hive.mod", 0, 0, 0),
            ];
            acpMod.Records.Add(acpPlate);
        }

        // (a) With ACP + HE + UWE + Dark Hive + Veil Hive
        var dbAcp = harness.Load(
            ("gamedata.base", baseMod),
            ("Animation - Collection Pack.mod", acpMod),
            (HivesExpanded.ModFileName, heMod),
            (UniversalWastelandExpansionCompat.ModFileName, uweMod),
            ("Dark Hive.mod", BuildDarkHiveWithHelmet()),
            ("Veil_Hive.mod", BuildVeilHiveMod()),
            ("Veil_Hive_Praetorian.mod", BuildVeilPraetorianPatchMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var runAcp = CompatTestHarness.RunDataPhase(dbAcp);
        Assert.Empty(runAcp.Errors);

        string[] allowedSoldierIds =
        [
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
        ];
        string[] blockedNonSoldierIds =
        [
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
            "5007271-Dark Hive.mod",
            "5007287-Dark Hive.mod",
            "14-Veil_Hive.mod",
            "11-Veil_Hive.mod",
            "12-Veil_Hive.mod",
        ];

        foreach (string plateId in new[] { CompatTestHarness.SoldierPlateArmorId, HiveSoldierPlateId, UweColoredSoldierPlateId })
        {
            var plate = dbAcp.Find(plateId)!;
            foreach (string id in allowedSoldierIds)
                Assert.True(RaceLimiter.Allows(plate, dbAcp.Find(id)!), $"Expected {plateId} to ALLOW soldier-caste {id}");
            foreach (string id in blockedNonSoldierIds)
                Assert.False(RaceLimiter.Allows(plate, dbAcp.Find(id)!), $"Expected {plateId} to BLOCK non-soldier {id}");
        }

        // (b) Standalone HE (races exclude) + external Dark Hive with a partial patch that excluded only Dark Worker (omitting Prince & Queen)
        var partialPatch = new FcsFile { Author = "Partial", NextId = 10 };
        var partialPlateEdit = new FcsRecord { StringId = HiveSoldierPlateId, RecordType = FcsRecordType.Armour, Name = "Hive Soldier Plate Armor", Flags = 1 };
        partialPlateEdit.References["races exclude"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        partialPatch.Records.Add(partialPlateEdit);

        var dbExclude = harness.Load(
            ("gamedata.base", baseMod),
            (HivesExpanded.ModFileName, heMod),
            ("Dark Hive.mod", BuildDarkHiveWithHelmet()),
            ("PartialPatch.mod", partialPatch),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var runExclude = CompatTestHarness.RunDataPhase(dbExclude);
        Assert.Empty(runExclude.Errors);

        var excludePlate = dbExclude.Find(HiveSoldierPlateId)!;
        Assert.True(RaceLimiter.Allows(excludePlate, dbExclude.Find("5007284-Dark Hive.mod")!));
        Assert.True(RaceLimiter.Allows(excludePlate, dbExclude.Find("5007285-Dark Hive.mod")!));
        Assert.False(RaceLimiter.Allows(excludePlate, dbExclude.Find("5007275-Dark Hive.mod")!));
        Assert.False(RaceLimiter.Allows(excludePlate, dbExclude.Find("5007271-Dark Hive.mod")!));
        Assert.False(RaceLimiter.Allows(excludePlate, dbExclude.Find("5007287-Dark Hive.mod")!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExternalQueenWithNoHatsTrueStandardizesToEnabledHeadSlotWithAndWithoutHiverShell(bool includeHiverShell)
    {
        using var harness = new CompatTestHarness();
        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", BuildBaseWithShirts()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Ashen_Hive.mod", BuildVisceralHiveModWithQueenShirtsEnabled()),
        };
        if (includeHiverShell)
            mods.Add((JustAHiverModCompat.ModFileName, BuildJhmWithHiverShell()));

        var db = harness.Load([.. mods]);
        var run = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(run.Errors);

        var visceralQueen = db.Find("99-Ashen_Hive.mod")!;
        if (includeHiverShell)
        {
            Assert.False(visceralQueen.GetBool("no hats", false), "Visceral Hive Queen must unlock no hats = false when Hiver Shell is loaded");
            Assert.False(RaceData.From(visceralQueen, db).NoHats);
            var hiverShell = db.Find(CompatRaceMechanics.HiverShellId)!;
            Assert.True(RaceLimiter.Allows(hiverShell, visceralQueen), "Visceral Hive Queen must be allowed to wear Hiver Shell");
        }
        else
        {
            Assert.True(visceralQueen.GetBool("no hats", false), "Visceral Hive Queen must stay no hats = true when no Queen/AllHiver headgear is loaded");
            Assert.True(RaceData.From(visceralQueen, db).NoHats);
        }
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

    static FcsFile BuildBaseWithShirts()
    {
        var baseMod = BuildBaseWithHelmets();

        var chainShirt = new FcsRecord { StringId = HiverChainShirtId, RecordType = FcsRecordType.Armour, Name = "Hiver Chain Shirt" };
        chainShirt.Ints["slot"] = 8;
        chainShirt.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        baseMod.Records.Add(chainShirt);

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

        var skeletonShirt = new FcsRecord { StringId = SkeletonShirtId, RecordType = FcsRecordType.Armour, Name = "Skeleton Lining" };
        skeletonShirt.Ints["slot"] = 8;
        skeletonShirt.References["races"] = [new FcsReference(CompatTestHarness.VanillaSkeletonMk2Id, 0, 0, 0)];
        baseMod.Records.Add(skeletonShirt);

        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveWorkerId).Bools["no shirts"] = true;
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveSoldierId).Bools["no shirts"] = true;
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhivePrinceId).Bools["no shirts"] = true;
        baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaHiveQueenId).Bools["no shirts"] = true;
        return baseMod;
    }

    static FcsFile BuildHivesExpandedWithHelmetAndShirt()
    {
        var mod = BuildHivesExpandedWithHelmet();
        var heShirt = new FcsRecord { StringId = "1535999-Hiver_Expansion.mod", RecordType = FcsRecordType.Armour, Name = "Hive Carapace Undershirt" };
        heShirt.Ints["slot"] = 8;
        heShirt.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaHivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(heShirt);
        return mod;
    }

    static FcsFile BuildStandaloneHiverShellAndExoskeletonMod()
    {
        var mod = BuildStandaloneHiverShellMod();
        var exo = new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" };
        exo.Ints["slot"] = 8;
        exo.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0)];
        mod.Records.Add(exo);
        return mod;
    }

    static FcsFile BuildUweWithQueenShirtUnlock()
    {
        var mod = BuildUweWithColoredHelmet();
        var queen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        queen.Bools["no shirts"] = false;
        mod.Records.Add(queen);
        return mod;
    }

    static FcsFile BuildPearlHiveMod()
    {
        var mod = new FcsFile { Author = "Pearl", Description = "Synthetic Pearl Hive", NextId = 5007400 };
        mod.Records.Add(MakeRace("5007282-Pearl Hive.mod", "Pearl Worker", true, noHats: false));
        mod.Records.Add(MakeRace("5007283-Pearl Hive.mod", "Pearl Soldier", true, noHats: true));
        mod.Records.Add(MakeRace("5007284-Pearl Hive.mod", "Pearl Prince", true, noHats: false));

        var group = new FcsRecord { StringId = "5007281-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        group.References["races"] =
        [
            new FcsReference("5007282-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007283-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007284-Pearl Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildPearlQueenPatchMod()
    {
        var mod = new FcsFile { Author = "PearlQueen", Description = "Synthetic Pearl Queen patch", NextId = 50 };
        mod.Records.Add(MakeRace("10-Pearl queen patch.mod", "Pearl Hive Queen", true, noHats: false));
        return mod;
    }

    static FcsFile BuildVisceralHiveModWithQueenShirtsEnabled()
    {
        var mod = new FcsFile { Author = "Visceral", Description = "Synthetic Ashen_Hive.mod (Visceral Hive)", NextId = 200 };
        mod.Records.Add(MakeRace("10-Ashen_Hive.mod", "Visceral Worker", true, noHats: false));
        mod.Records.Add(MakeRace("11-Ashen_Hive.mod", "Visceral Soldier", true, noHats: true));
        mod.Records.Add(MakeRace("12-Ashen_Hive.mod", "Visceral Prince", true, noHats: false));
        var queen = MakeRace("99-Ashen_Hive.mod", "Visceral Hive Queen", true, noHats: true);
        queen.Bools["no shirts"] = false;
        mod.Records.Add(queen);

        var group = new FcsRecord { StringId = "13-Ashen_Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Visceral Hive" };
        group.References["races"] =
        [
            new FcsReference("10-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("11-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("12-Ashen_Hive.mod", 0, 0, 0),
            new FcsReference("99-Ashen_Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(group);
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
