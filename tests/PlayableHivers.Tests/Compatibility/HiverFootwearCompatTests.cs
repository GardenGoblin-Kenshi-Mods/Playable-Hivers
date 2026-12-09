using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

[Collection("HarmonyTests")]
public sealed class HiverFootwearCompatTests
{
    static readonly string[] VanillaNonQueenIds =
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

    static readonly string[] NativeQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    static readonly string[] HivesExpandedPraetorianIds =
    [
        HiverRaceRegistry.HivesExpandedWesternPraetorianId,
        HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
        HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
    ];

    static FcsRecord MakeExternalRace(string id, string name, bool? noShoes = true, bool noHats = false)
    {
        var race = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        race.Bools["playable"] = true;
        race.Bools["is robot"] = false;
        race.Bools["no hats"] = noHats;
        if (noShoes.HasValue)
            race.Bools["no shoes"] = noShoes.Value;
        race.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        race.Filenames["editor limits"] = "data/character/hive.limits";
        return race;
    }

    static FcsFile BuildPearlWithQueen(bool? noShoes = true)
    {
        var spec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        var mod = new FcsFile { Author = "Pearl", NextId = 100 };
        mod.Records.Add(MakeExternalRace(spec.SourceWorkerId!, "Pearl Hive Worker Drone", noShoes));
        mod.Records.Add(MakeExternalRace(spec.SourceSoldierId!, "Pearl Hive Soldier Drone", noShoes, noHats: true));
        mod.Records.Add(MakeExternalRace(spec.SourcePrinceId!, "Pearl Hive Prince", noShoes));
        mod.Records.Add(MakeExternalRace(spec.SourceQueenId!, "Pearl Hive Queen", noShoes, noHats: true));
        return mod;
    }

    static FcsFile BuildAshenWorkerOnly(bool? noShoes = true)
    {
        var spec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Ashen);
        var mod = new FcsFile { Author = "Ashen", NextId = 100 };
        mod.Records.Add(MakeExternalRace(spec.SourceWorkerId!, "Ashen Hive Worker", noShoes));
        return mod;
    }

    static FcsRecord MakeBootArmour(string id, string name, IEnumerable<string>? allowRaces = null, IEnumerable<string>? excludeRaces = null)
    {
        var armour = new FcsRecord { StringId = id, RecordType = FcsRecordType.Armour, Name = name };
        armour.Ints["slot"] = (int)AttachSlot.Boots;
        if (allowRaces is not null)
            armour.References["races"] = allowRaces.Select(static r => new FcsReference(r, 0, 0, 0)).ToList();
        if (excludeRaces is not null)
            armour.References["races exclude"] = excludeRaces.Select(static r => new FcsReference(r, 0, 0, 0)).ToList();
        return armour;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AllHiverShoeUnlockPropagatesToExternalHivesPraetoriansQueensAndSynthesizedCastes(bool bootModBeforePh)
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        var ashenSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Ashen);

        using var harness = new CompatTestHarness();
        var vanillaBase = CompatTestHarness.BuildVanillaBase();
        vanillaBase.Records.Add(MakeBootArmour("549-gamedata.base", "Samurai Boots"));
        var cleanBase = harness.Load(("gamedata.base", vanillaBase));

        var bootMod = new FcsFile { Author = "Marawder", NextId = 10 };
        foreach (string id in VanillaNonQueenIds)
        {
            var edit = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id };
            edit.Bools["no shoes"] = false;
            bootMod.Records.Add(edit);
        }

        // Also test base-game vanilla boot excluding only 18960/18961/5346 (without 57335) so Queen exclusion symmetry is covered.
        var samuraiBootExclude = new FcsRecord { StringId = "549-gamedata.base", RecordType = FcsRecordType.Armour, Name = "Samurai Boots", Flags = 1 };
        samuraiBootExclude.References["races exclude"] =
        [
            new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 0, 0, 0),
        ];
        bootMod.Records.Add(samuraiBootExclude);

        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", vanillaBase),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
            (ashenSpec.PrimaryModFile, BuildAshenWorkerOnly(noShoes: true)),
        };
        if (bootModBeforePh)
        {
            mods.Add(("[standalone] Hiver boots.mod", bootMod));
            mods.Add(("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        }
        else
        {
            mods.Add(("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
            mods.Add(("[standalone] Hiver boots.mod", bootMod));
        }

        var db = harness.Load(mods.ToArray());
        var firstRun = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(firstRun.Errors);
        var secondRun = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(secondRun.Errors);
        Assert.DoesNotContain("549-gamedata.base", secondRun.Edits.Keys);
        Assert.DoesNotContain(secondRun.Logs, static l => l.Contains("compat HiverFootwearRules:", StringComparison.Ordinal));

        string[] expectedUnlockedIds =
        [
            .. VanillaNonQueenIds,
            .. NativeQueenIds,
            .. HivesExpandedPraetorianIds,
            pearlSpec.SourceWorkerId!,
            pearlSpec.SourceSoldierId!,
            pearlSpec.SourcePrinceId!,
            pearlSpec.SourceQueenId!,
            ashenSpec.SourceWorkerId!,
            ashenSpec.CloneSoldierId,
            ashenSpec.ClonePrinceId,
        ];
        foreach (string raceId in expectedUnlockedIds)
            Assert.False(RaceData.From(db.Find(raceId)!, db).NoShoes, $"Expected NoShoes=false on {raceId}");

        // Explicit upstream vanilla-boot exclusion (18960/18961/5346) mirrors onto native & external Queens too.
        var samuraiBoots = db.Find("549-gamedata.base")!;
        foreach (string queenId in NativeQueenIds.Append(pearlSpec.SourceQueenId!))
            Assert.False(RaceLimiter.Allows(samuraiBoots, db.Find(queenId)!), $"Expected vanilla Samurai Boots excluded for Queen {queenId}");
    }

    [Fact]
    public void CasteSpecificShoeUnlockOnlyPropagatesToMatchingCaste()
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var princeShoes = new FcsFile { Author = "PrinceSandals", NextId = 10 };
        var princeEdit = new FcsRecord { StringId = HiveLineageRegistry.VanillaHivePrinceId, RecordType = FcsRecordType.Race, Name = "Hive Prince" };
        princeEdit.Bools["no shoes"] = false;
        princeShoes.Records.Add(princeEdit);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
            ("PrinceSandals.mod", princeShoes),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(run.Errors);

        foreach (string princeId in new[]
        {
            HiveLineageRegistry.VanillaHivePrinceId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            pearlSpec.SourcePrinceId!,
        })
        {
            Assert.False(RaceData.From(db.Find(princeId)!, db).NoShoes, $"Expected Prince {princeId} unlocked");
        }

        foreach (string lockedId in new[]
        {
            HiveLineageRegistry.VanillaHiveWorkerId,
            HiveLineageRegistry.VanillaHiveSoldierId,
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            pearlSpec.SourceWorkerId!,
            pearlSpec.SourceSoldierId!,
            pearlSpec.SourceQueenId!,
            HiverRaceRegistry.WesternQueenId,
        })
        {
            Assert.True(RaceData.From(db.Find(lockedId)!, db).NoShoes, $"Expected non-Prince {lockedId} to remain locked");
        }
    }

    [Fact]
    public void ExternalHiveNoShoesFalseOrOmittedDoesNotFalseTriggerVanillaOrOtherHives()
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        var ashenSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Ashen);
        var darkSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Dark);

        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var dark = new FcsFile { Author = "Dark", NextId = 100 };
        dark.Records.Add(MakeExternalRace(darkSpec.SourceWorkerId!, "Dark Hive Worker", noShoes: null)); // omitted => false

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
            (ashenSpec.PrimaryModFile, BuildAshenWorkerOnly(noShoes: false)),
            (darkSpec.PrimaryModFile, dark),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var run = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(run.Errors);

        // External races that authored false / omitted preserve their own value.
        Assert.False(RaceData.From(db.Find(ashenSpec.SourceWorkerId!)!, db).NoShoes);
        Assert.False(RaceData.From(db.Find(darkSpec.SourceWorkerId!)!, db).NoShoes);

        // Vanilla, Praetorians, Pearl, and Queens must NOT be falsely unlocked.
        foreach (string lockedId in VanillaNonQueenIds
                     .Concat(NativeQueenIds)
                     .Concat(HivesExpandedPraetorianIds)
                     .Append(pearlSpec.SourceWorkerId!)
                     .Append(pearlSpec.SourceSoldierId!)
                     .Append(pearlSpec.SourcePrinceId!)
                     .Append(pearlSpec.SourceQueenId!))
        {
            Assert.True(RaceData.From(db.Find(lockedId)!, db).NoShoes, $"Unexpected false-positive shoe unlock on {lockedId}");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExplicitQueenShoeUnlockPropagatesAcrossNativeAndExternalQueens(bool queenModBeforePh)
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var queenShoes = new FcsFile { Author = "QueenBoots", NextId = 10 };
        var queenEdit = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen" };
        queenEdit.Bools["no shoes"] = false;
        queenShoes.Records.Add(queenEdit);

        var mods = new List<(string, FcsFile)>
        {
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
        };
        if (queenModBeforePh)
        {
            mods.Add(("QueenBoots.mod", queenShoes));
            mods.Add(("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        }
        else
        {
            mods.Add(("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
            mods.Add(("QueenBoots.mod", queenShoes));
        }

        var db = harness.Load(mods.ToArray());
        var run = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(run.Errors);

        foreach (string queenId in NativeQueenIds.Append(pearlSpec.SourceQueenId!))
            Assert.False(RaceData.From(db.Find(queenId)!, db).NoShoes, $"Expected Queen {queenId} unlocked");
        foreach (string nonQueenId in VanillaNonQueenIds.Append(pearlSpec.SourceWorkerId!))
            Assert.True(RaceData.From(db.Find(nonQueenId)!, db).NoShoes, $"Expected non-Queen {nonQueenId} untouched");
    }

    [Fact]
    public void ThirdPartySlot9BootWhitelistsPropagateAdditivelyWithoutBlockingUnrelatedBoots()
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        const string NonQueenHiverBootsId = "10-CustomHiverBoots.mod";
        const string PrinceOnlyBootsId = "11-CustomHiverBoots.mod";
        const string QueenOnlyBootsId = "12-CustomHiverBoots.mod";
        const string ExcludeNonHiversBootsId = "13-CustomHiverBoots.mod";
        const string PearlExclusiveBootsId = "90-Pearl Hive.mod";
        const string UnrelatedHumanBootsId = "10-HumanArmorPack.mod";

        var customBoots = new FcsFile { Author = "BootMaker", NextId = 20 };
        customBoots.Records.Add(MakeBootArmour(
            NonQueenHiverBootsId,
            "Custom Hiver Greaves",
            allowRaces:
            [
                HiveLineageRegistry.VanillaHiveWorkerId,
                HiveLineageRegistry.VanillaHiveSoldierId,
                HiveLineageRegistry.VanillaHivePrinceId,
            ]));
        customBoots.Records.Add(MakeBootArmour(
            PrinceOnlyBootsId,
            "Hive Prince Slippers",
            allowRaces: [HiveLineageRegistry.VanillaHivePrinceId]));
        customBoots.Records.Add(MakeBootArmour(
            QueenOnlyBootsId,
            "Hive Queen Sabatons",
            allowRaces: [HiverRaceRegistry.VanillaHiveQueenId]));
        customBoots.Records.Add(MakeBootArmour(
            ExcludeNonHiversBootsId,
            "Standalone Style Hiver Boots",
            excludeRaces: [CompatTestHarness.VanillaGreenlanderId]));

        var pearlMod = BuildPearlWithQueen(noShoes: true);
        pearlMod.Records.Add(MakeBootArmour(
            PearlExclusiveBootsId,
            "Pearl Exclusive Sandals",
            allowRaces: [pearlSpec.SourceWorkerId!]));

        var humanArmor = new FcsFile { Author = "HumanArmourer", NextId = 20 };
        humanArmor.Records.Add(MakeBootArmour(UnrelatedHumanBootsId, "Ranger Boots"));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (pearlSpec.PrimaryModFile, pearlMod),
            ("CustomHiverBoots.mod", customBoots),
            ("HumanArmorPack.mod", humanArmor),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        var firstRun = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(firstRun.Errors);
        var secondRun = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(secondRun.Errors);
        Assert.DoesNotContain(NonQueenHiverBootsId, secondRun.Edits.Keys);
        Assert.DoesNotContain(secondRun.Logs, static l => l.Contains("compat HiverFootwearRules:", StringComparison.Ordinal));

        // 1. General Hiver boot whitelist (all 3 base castes: W/S/P) extends to Southern, Deadhive, Praetorians, Pearl, AND Queens — not Humans.
        var nonQueenBoots = db.Find(NonQueenHiverBootsId)!;
        foreach (string allowedId in VanillaNonQueenIds
                     .Concat(NativeQueenIds)
                     .Concat(HivesExpandedPraetorianIds)
                     .Append(pearlSpec.SourceWorkerId!)
                     .Append(pearlSpec.SourceSoldierId!)
                     .Append(pearlSpec.SourcePrinceId!)
                     .Append(pearlSpec.SourceQueenId!))
        {
            Assert.True(RaceLimiter.Allows(nonQueenBoots, db.Find(allowedId)!), $"Expected {NonQueenHiverBootsId} to allow {allowedId}");
        }

        Assert.False(
            RaceLimiter.Allows(nonQueenBoots, db.Find(CompatTestHarness.VanillaGreenlanderId)!),
            $"Expected {NonQueenHiverBootsId} NOT to add {CompatTestHarness.VanillaGreenlanderId}");

        // 2. Prince-only boot extends strictly to Princes.
        var princeBoots = db.Find(PrinceOnlyBootsId)!;
        Assert.True(RaceLimiter.Allows(princeBoots, db.Find(HiverRaceRegistry.VanillaSouthernPrinceId)!));
        Assert.True(RaceLimiter.Allows(princeBoots, db.Find(HiverRaceRegistry.VanillaDeadhivePrinceId)!));
        Assert.True(RaceLimiter.Allows(princeBoots, db.Find(pearlSpec.SourcePrinceId!)!));
        Assert.False(RaceLimiter.Allows(princeBoots, db.Find(pearlSpec.SourceWorkerId!)!));
        Assert.False(RaceLimiter.Allows(princeBoots, db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!));
        Assert.False(RaceLimiter.Allows(princeBoots, db.Find(HiverRaceRegistry.WesternQueenId)!));

        // 3. Queen boot whitelist extends to native & external Queens only.
        var queenBoots = db.Find(QueenOnlyBootsId)!;
        foreach (string queenId in NativeQueenIds.Append(pearlSpec.SourceQueenId!))
            Assert.True(RaceLimiter.Allows(queenBoots, db.Find(queenId)!));
        Assert.False(RaceLimiter.Allows(queenBoots, db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!));

        // 4. Non-Hiver-excluded boot (3776863139 style) allows all Hivers untouched and still excludes Greenlander.
        var excludeStyleBoots = db.Find(ExcludeNonHiversBootsId)!;
        Assert.True(RaceLimiter.Allows(excludeStyleBoots, db.Find(pearlSpec.SourceWorkerId!)!));
        Assert.True(RaceLimiter.Allows(excludeStyleBoots, db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!));
        Assert.False(RaceLimiter.Allows(excludeStyleBoots, db.Find(CompatTestHarness.VanillaGreenlanderId)!));

        // 5. External-Hive-exclusive boot (no vanilla Hivers referenced) stays strictly Pearl-exclusive.
        var pearlBoots = db.Find(PearlExclusiveBootsId)!;
        Assert.True(RaceLimiter.Allows(pearlBoots, db.Find(pearlSpec.SourceWorkerId!)!));
        Assert.False(RaceLimiter.Allows(pearlBoots, db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!));

        // 6. Unrelated third-party human boots receive ZERO defensive races exclude edits.
        var humanBoots = db.Find(UnrelatedHumanBootsId)!;
        Assert.Empty(humanBoots.GetReferences("races exclude"));
        Assert.True(RaceLimiter.Allows(humanBoots, db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!));
    }

    [Fact]
    public void EditLateDataPropagatesShoeUnlockCommittedByLaterCodeModEditData()
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
            (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        // Run PlayableHivers EditData first (nothing unlocked yet).
        var editDataRun = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        Assert.Empty(editDataRun.Errors);
        Assert.True(RaceData.From(db.Find(pearlSpec.SourceWorkerId!)!, db).NoShoes);

        // Simulate a later code mod committing no shoes = false on vanilla Western Hivers + vanilla Queen in its EditData.
        foreach (string id in new[]
        {
            HiveLineageRegistry.VanillaHiveWorkerId,
            HiveLineageRegistry.VanillaHiveSoldierId,
            HiveLineageRegistry.VanillaHivePrinceId,
            HiverRaceRegistry.VanillaHiveQueenId,
        })
        {
            var codeModEdit = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = db.Find(id)!.Name, Flags = 1 };
            codeModEdit.Bools["no shoes"] = false;
            db.Change(codeModEdit, "LaterBootCodeMod.mod");
        }

        // Now run EditLateData only via a fresh CompatEditSession (matching Meitou's two-pass ModHost).
        var lateEdits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var lateQueue = new List<FcsRecord>();
        var lateErrors = new List<string>();
        var lateSession = new CompatEditSession(
            "playable-hivers",
            db,
            id =>
            {
                if (lateEdits.TryGetValue(id, out var existing))
                    return existing;
                var target = db.Find(id)!;
                var rec = new FcsRecord { StringId = id, RecordType = target.Type, Name = target.Name, Flags = 1 };
                lateEdits[id] = rec;
                lateQueue.Add(rec);
                return rec;
            },
            (id, type, name) => new FcsRecord { StringId = id, RecordType = type, Name = name },
            _ => { },
            lateErrors.Add,
            initialEdits: null,
            userSettings: UserSettingsSnapshot.FromDictionary(null),
            baseGameData: cleanBase);

        PlayableHiversMod.RunEditLateDataPasses(lateSession);
        Assert.Empty(lateErrors);
        foreach (var rec in lateQueue)
            db.Change(rec, "PlayableHivers.mod");

        Assert.False(RaceData.From(db.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!, db).NoShoes);
        Assert.False(RaceData.From(db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!, db).NoShoes);
        Assert.False(RaceData.From(db.Find(pearlSpec.SourceWorkerId!)!, db).NoShoes);
        Assert.False(RaceData.From(db.Find(HiverRaceRegistry.WesternQueenId)!, db).NoShoes);
        Assert.False(RaceData.From(db.Find(pearlSpec.SourceQueenId!)!, db).NoShoes);
    }

    [Fact]
    public void PartialWorkerSoldierUnlockPraetorianOnlyEmbeddedStubGuardAndQueenOnlyBaseBootPreservation()
    {
        var pearlSpec = HiveLineageRegistry.ExternalSpecs.Single(static s => s.Hive == HiveId.Pearl);

        // 1. Partial vanilla unlock (Workers + Soldiers, NOT Princes) unlocks W/S/Praetorians while keeping Princes & Queens locked.
        using (var harness = new CompatTestHarness())
        {
            var partialMod = new FcsFile { Author = "PartialBoots", NextId = 10 };
            foreach (string id in new[] { HiveLineageRegistry.VanillaHiveWorkerId, HiveLineageRegistry.VanillaHiveSoldierId })
            {
                var edit = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id };
                edit.Bools["no shoes"] = false;
                partialMod.Records.Add(edit);
            }

            const string WsBootId = "10-PartialBoots.mod";
            const string ThirdPartyExcludedBootId = "11-PartialBoots.mod";
            partialMod.Records.Add(MakeBootArmour(
                WsBootId,
                "Worker Soldier Greaves",
                allowRaces: [HiveLineageRegistry.VanillaHiveWorkerId, HiveLineageRegistry.VanillaHiveSoldierId]));
            partialMod.Records.Add(MakeBootArmour(
                ThirdPartyExcludedBootId,
                "Third Party Human Boots",
                excludeRaces:
                [
                    HiveLineageRegistry.VanillaHiveWorkerId,
                    HiveLineageRegistry.VanillaHiveSoldierId,
                    HiveLineageRegistry.VanillaHivePrinceId,
                ]));

            // Also test cleanBase: null fallback here.
            var db = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
                (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
                ("PartialBoots.mod", partialMod),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

            var run = CompatTestHarness.RunDataPhase(db, cleanBase: null);
            Assert.Empty(run.Errors);

            Assert.False(RaceData.From(db.Find(pearlSpec.SourceWorkerId!)!, db).NoShoes);
            Assert.False(RaceData.From(db.Find(pearlSpec.SourceSoldierId!)!, db).NoShoes);
            Assert.False(RaceData.From(db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!, db).NoShoes);
            Assert.True(RaceData.From(db.Find(pearlSpec.SourcePrinceId!)!, db).NoShoes);
            Assert.True(RaceData.From(db.Find(HiverRaceRegistry.WesternQueenId)!, db).NoShoes);
            Assert.True(RaceData.From(db.Find(pearlSpec.SourceQueenId!)!, db).NoShoes);

            var wsBoot = db.Find(WsBootId)!;
            Assert.True(RaceLimiter.Allows(wsBoot, db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!));
            Assert.False(RaceLimiter.Allows(wsBoot, db.Find(pearlSpec.SourcePrinceId!)!));
            Assert.False(RaceLimiter.Allows(wsBoot, db.Find(HiverRaceRegistry.WesternQueenId)!));

            // Non-base-file boot excluding [18960, 18961, 5346] must NOT be mutated by ReconcileHiverFootwearRules.
            Assert.DoesNotContain(ThirdPartyExcludedBootId, run.Edits.Keys);
        }

        // 2. Embedded unowned 1535109-Hiver_Expansion.mod inside Pearl Hive.mod (without HivesExpanded loaded)
        //    must NOT false-trigger Praetorian shoe unlock on Pearl Praetorian!
        using (var harness = new CompatTestHarness())
        {
            var pearl = BuildPearlWithQueen(noShoes: true);
            var embeddedPrae = MakeExternalRace(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Embedded HE Praetorian", noShoes: false);
            pearl.Records.Add(embeddedPrae);

            var pearlPraeMod = new FcsFile { Author = "PearlPrae", NextId = 10 };
            pearlPraeMod.Records.Add(MakeExternalRace(pearlSpec.SourcePraetorianId!, "Pearl Hive Praetorian", noShoes: true));

            var db = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                (pearlSpec.PrimaryModFile, pearl),
                ("Pearl Hive Praetorian.mod", pearlPraeMod),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

            var run = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(run.Errors);
            Assert.True(RaceData.From(db.Find(pearlSpec.SourcePraetorianId!)!, db).NoShoes);
        }

        // 3. Real HivesExpanded Praetorian-only unlock + Praetorian-only boot whitelist stay scoped strictly to Praetorians.
        using (var harness = new CompatTestHarness())
        {
            var praeBootsMod = new FcsFile { Author = "PraeBoots", NextId = 10 };
            var praeEdit = new FcsRecord
            {
                StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId,
                RecordType = FcsRecordType.Race,
                Name = "Hive Praetorian",
                Flags = 1,
            };
            praeEdit.Bools["no shoes"] = false;
            praeBootsMod.Records.Add(praeEdit);
            const string PraeBootId = "10-PraeBoots.mod";
            praeBootsMod.Records.Add(MakeBootArmour(
                PraeBootId,
                "Praetorian Stompers",
                allowRaces: [HiverRaceRegistry.HivesExpandedWesternPraetorianId]));

            var pearlPraeMod = new FcsFile { Author = "PearlPrae", NextId = 10 };
            pearlPraeMod.Records.Add(MakeExternalRace(pearlSpec.SourcePraetorianId!, "Pearl Hive Praetorian", noShoes: true));

            var db = harness.Load(
                ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
                (HivesExpanded.ModFileName, CompatTestHarness.BuildHivesExpandedMod()),
                (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
                ("Pearl Hive Praetorian.mod", pearlPraeMod),
                ("PraeBoots.mod", praeBootsMod),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

            var run = CompatTestHarness.RunDataPhase(db);
            Assert.Empty(run.Errors);

            Assert.False(RaceData.From(db.Find(pearlSpec.SourcePraetorianId!)!, db).NoShoes);
            Assert.True(RaceData.From(db.Find(pearlSpec.SourceSoldierId!)!, db).NoShoes);
            Assert.True(RaceData.From(db.Find(HiverRaceRegistry.WesternQueenId)!, db).NoShoes);

            var praeBoot = db.Find(PraeBootId)!;
            Assert.True(RaceLimiter.Allows(praeBoot, db.Find(pearlSpec.SourcePraetorianId!)!));
            Assert.False(RaceLimiter.Allows(praeBoot, db.Find(pearlSpec.SourceSoldierId!)!));
            Assert.False(RaceLimiter.Allows(praeBoot, db.Find(HiverRaceRegistry.WesternQueenId)!));
        }

        // 4. Queen-only shoe mod (57335 no shoes = false, non-Queens still locked) must NOT have Queens excluded from a
        //    vanilla base boot that only excluded [18960, 18961, 5346] (intentionally omitting 57335).
        using (var harness = new CompatTestHarness())
        {
            var vanillaBase = CompatTestHarness.BuildVanillaBase();
            vanillaBase.Records.Add(MakeBootArmour("549-gamedata.base", "Samurai Boots"));
            var cleanBase = harness.Load(("gamedata.base", vanillaBase));

            var queenShoesMod = new FcsFile { Author = "QueenOnlyBoots", NextId = 10 };
            var queenEdit = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
            queenEdit.Bools["no shoes"] = false;
            queenShoesMod.Records.Add(queenEdit);

            var nonQueenExclude = new FcsRecord { StringId = "549-gamedata.base", RecordType = FcsRecordType.Armour, Name = "Samurai Boots", Flags = 1 };
            nonQueenExclude.References["races exclude"] =
            [
                new FcsReference(HiveLineageRegistry.VanillaHiveWorkerId, 0, 0, 0),
                new FcsReference(HiveLineageRegistry.VanillaHiveSoldierId, 0, 0, 0),
                new FcsReference(HiveLineageRegistry.VanillaHivePrinceId, 0, 0, 0),
            ];
            queenShoesMod.Records.Add(nonQueenExclude);

            var db = harness.Load(
                ("gamedata.base", vanillaBase),
                (pearlSpec.PrimaryModFile, BuildPearlWithQueen(noShoes: true)),
                ("QueenOnlyBoots.mod", queenShoesMod),
                ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

            var run = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
            Assert.Empty(run.Errors);

            var samuraiBoots = db.Find("549-gamedata.base")!;
            Assert.False(RaceData.From(db.Find(HiverRaceRegistry.WesternQueenId)!, db).NoShoes);
            Assert.True(RaceLimiter.Allows(samuraiBoots, db.Find(HiverRaceRegistry.WesternQueenId)!));
            Assert.True(RaceLimiter.Allows(samuraiBoots, db.Find(pearlSpec.SourceQueenId!)!));
        }
    }
}
