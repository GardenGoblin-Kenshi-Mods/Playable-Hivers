using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD tests for QueenRetexture stats/traits + "QUEENIE!" dialogue, Just a Hiver Mod Queen
/// natural armour, Praetorian fix birth-body morph, Pearl &amp; Primordial companion lineage parity,
/// Radiant Primordial Western shopkeeper DC 400000 gating, rogue Dark Hive faction exclusions,
/// and NPC Queen campaign invariance.
/// </summary>
[Collection("HarmonyTests")]
public sealed class CompanionAndOverhaulUpliftTests
{
    const string HiverExoskeletonId = "1532525-Hiver Shell Experiment.mod";
    const string HiverShellId = "1532526-Hiver Shell Experiment.mod";
    const string FixedPraeBodyPath = "./data/character/bodies/fixed_prae.bod2";
    const string SouthSeveredLimbId = "96911-__Southern hive.mod";
    const string DeadSeveredLimbId = "96906-__Southern hive.mod";

    [Fact]
    public void QueenRetexturePropagatesStatsBloodSeveredLimbsAndQueenieDialogueAndSupportsOptOut()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        // Default On
        var dbOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("QueenRetexture.mod", BuildQueenRetextureMod()));
        CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);

        var southQueen = dbOn.Find(HiverRaceRegistry.SouthernQueenId)!;
        var deadQueen = dbOn.Find(HiverRaceRegistry.DeadhiveQueenId)!;
        Assert.Equal(1.5f, southQueen.GetFloat("hunger rate"));
        Assert.Equal(70, southQueen.GetInt("speed min skill"));
        Assert.Equal(140, southQueen.GetInt("speed max skill"));
        Assert.Equal(0.1f, southQueen.GetFloat("bleed rate"));
        Assert.Equal(75f, southQueen.GetFloat("max blood"));
        Assert.Contains(southQueen.GetReferences("severed limbs"), r => r.TargetStringId == SouthSeveredLimbId);

        Assert.Equal(1.5f, deadQueen.GetFloat("hunger rate"));
        Assert.Equal(14793778, deadQueen.GetInt("blood colour"));
        Assert.Contains(deadQueen.GetReferences("severed limbs"), r => r.TargetStringId == DeadSeveredLimbId);

        // "QUEENIE!" dialogue line propagates to PH 37 & 41
        var queenie = dbOn.Find("4999116-QueenRetexture.mod")!;
        Assert.Contains(queenie.GetReferences("target race"), r => r.TargetStringId == HiverRaceRegistry.SouthernQueenId);
        Assert.Contains(queenie.GetReferences("target race"), r => r.TargetStringId == HiverRaceRegistry.DeadhiveQueenId);

        // Opt-out Off: keeps PH baseline stats (hunger 3.0, speed 60/90)
        var dbOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("QueenRetexture.mod", BuildQueenRetextureMod()));
        CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { ["UseQueenRetextureStatsAndTraits"] = false },
            cleanBase: cleanBase);

        var southQueenOff = dbOff.Find(HiverRaceRegistry.SouthernQueenId)!;
        Assert.Equal(3.0f, southQueenOff.GetFloat("hunger rate"));
        Assert.Equal(60, southQueenOff.GetInt("speed min skill"));
        Assert.Equal(90, southQueenOff.GetInt("speed max skill"));
    }

    [Fact]
    public void JustAHiverModPropagatesQueenNaturalArmourAndSupportsOptOut()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var dbOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Just a Hiver Mod.mod", BuildJustAHiverModWithShells()));
        CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var q = dbOn.Find(queenId)!;
            Assert.Contains(q.GetReferences("natural armour"), r => r.TargetStringId == HiverExoskeletonId);
            Assert.Contains(q.GetReferences("natural armour"), r => r.TargetStringId == HiverShellId);
        }

        // Opt-out Off
        var dbOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Just a Hiver Mod.mod", BuildJustAHiverModWithShells()));
        CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { ["ApplyHiverQueenNaturalArmour"] = false },
            cleanBase: cleanBase);

        Assert.Empty(dbOff.Find(HiverRaceRegistry.WesternQueenId)!.GetReferences("natural armour"));
        Assert.Empty(dbOff.Find(HiverRaceRegistry.SouthernQueenId)!.GetReferences("natural armour"));
        Assert.Empty(dbOff.Find(HiverRaceRegistry.DeadhiveQueenId)!.GetReferences("natural armour"));
    }

    [Fact]
    public void PraetorianFixPropagatesFixedPraeBodyMorphToBirthCharactersAndSupportsOptOut()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var dbOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", BuildHivesExpandedSimple()),
            ("Praetorian fix.mod", BuildPraetorianFixWithBody()));
        CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);

        foreach (string birthCharId in new[] { "71-PlayableHivers.mod", "72-PlayableHivers.mod", "73-PlayableHivers.mod" })
            Assert.Equal(FixedPraeBodyPath, dbOn.Find(birthCharId)!.GetPath("body"));

        var dbOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", BuildHivesExpandedSimple()),
            ("Praetorian fix.mod", BuildPraetorianFixWithBody()));
        CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { ["ApplyPraetorianFixBodyMorph"] = false },
            cleanBase: cleanBase);

        foreach (string birthCharId in new[] { "71-PlayableHivers.mod", "72-PlayableHivers.mod", "73-PlayableHivers.mod" })
            Assert.Equal("", dbOff.Find(birthCharId)!.GetPath("body"));
    }

    [Fact]
    public void PearlCompanionQueenAndPraetorianInheritDustStormHealAndBleedAndSupportOptOut()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", CompatTestHarness.BuildVanillaBase()));

        var dbOn = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", BuildPearlBase()),
            ("Pearl queen patch.mod", BuildPearlQueenPatch()),
            ("Pearl Hive Praetorian.mod", BuildPearlPraetorianPatch()));
        CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);

        var pearlQueen = dbOn.Find("10-Pearl queen patch.mod")!;
        var pearlPrae = dbOn.Find("10-Pearl Hive Praetorian.mod")!;
        Assert.True(RaceData.From(pearlQueen, dbOn).ImmuneTo(WeatherAffecting.DustStorm));
        Assert.Equal(4.0f, pearlQueen.GetFloat("heal rate"));
        Assert.Equal(0.15f, pearlQueen.GetFloat("bleed rate"));
        Assert.True(RaceData.From(pearlPrae, dbOn).ImmuneTo(WeatherAffecting.DustStorm));
        Assert.Equal(4.0f, pearlPrae.GetFloat("heal rate"));
        Assert.Equal(0.15f, pearlPrae.GetFloat("bleed rate"));

        var dbOff = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Pearl Hive.mod", BuildPearlBase()),
            ("Pearl queen patch.mod", BuildPearlQueenPatch()),
            ("Pearl Hive Praetorian.mod", BuildPearlPraetorianPatch()));
        CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { ["PropagatePearlTraitsToCompanions"] = false },
            cleanBase: cleanBase);

        var pearlQueenOff = dbOff.Find("10-Pearl queen patch.mod")!;
        var pearlPraeOff = dbOff.Find("10-Pearl Hive Praetorian.mod")!;
        Assert.False(RaceData.From(pearlQueenOff, dbOff).ImmuneTo(WeatherAffecting.DustStorm));
        Assert.Equal(1.0f, pearlQueenOff.GetFloat("heal rate"));
        Assert.False(RaceData.From(pearlPraeOff, dbOff).ImmuneTo(WeatherAffecting.DustStorm));
        Assert.Equal(1.0f, pearlPraeOff.GetFloat("heal rate"));
    }

    [Fact]
    public void PrimordialPraetorianInheritsSwimSpeedAndWesternShopRejectLinesGateOnDc400000()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildVanillaWithWesternShopDialogues()));

        var dbOn = harness.Load(
            ("gamedata.base", BuildVanillaWithWesternShopDialogues()),
            ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            ("Radiant Ancient Hive.mod", BuildPrimordialWithShopRejects()),
            ("Radiant Primordial Hive - Praetorian Patch.mod", BuildPrimordialPraetorianPatch()));
        CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);

        // Swim speed 3.0 propagated to Primordial Praetorian directly
        Assert.Equal(3.0f, dbOn.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!.GetFloat("swim speed mult"));

        // Custom Primordial Western shopkeeper rejection lines gated with DC 400000 (50-PlayableHivers.mod)
        foreach (string lineId in new[]
        {
            "5011818-Radiant Ancient Hive.mod",
            "5011824-Radiant Ancient Hive.mod",
            "5011835-Radiant Ancient Hive.mod",
        })
        {
            Assert.Contains(dbOn.Find(lineId)!.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod");
        }

        // Opt-out Off keeps Primordial Praetorian swim speed at 1.0
        var dbOff = harness.Load(
            ("gamedata.base", BuildVanillaWithWesternShopDialogues()),
            ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            ("Radiant Ancient Hive.mod", BuildPrimordialWithShopRejects()),
            ("Radiant Primordial Hive - Praetorian Patch.mod", BuildPrimordialPraetorianPatch()));
        CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { ["PropagatePrimordialSwimToPraetorian"] = false },
            cleanBase: cleanBase);

        Assert.Equal(1.0f, dbOff.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!.GetFloat("swim speed mult"));
    }

    [Fact]
    public void DarkReaversAndRogueDarkFactionsExcludedFromNpcHiveRecognitionWhileDarkHiveMatches()
    {
        using var harness = new CompatTestHarness();
        var darkMod = new FcsFile { Author = "Dark", Description = "Dark Hive", NextId = 5133000 };
        darkMod.Records.Add(new FcsRecord { StringId = "5007286-Dark Hive.mod", RecordType = FcsRecordType.Faction, Name = "Dark Hive" });
        darkMod.Records.Add(new FcsRecord { StringId = "5131014-Dark Hive.mod", RecordType = FcsRecordType.Faction, Name = "Dark Reavers" });
        darkMod.Records.Add(new FcsRecord { StringId = "5131935-Dark Hive.mod", RecordType = FcsRecordType.Faction, Name = "Steel Raiders" });
        darkMod.Records.Add(new FcsRecord { StringId = "5132544-Dark Hive.mod", RecordType = FcsRecordType.Faction, Name = "Traitors" });

        var worker = new FcsRecord { StringId = "5007275-Dark Hive.mod", RecordType = FcsRecordType.Race, Name = "Dark Hive Worker Drone" };
        worker.Bools["playable"] = true;
        worker.Filenames["male mesh"] = "stick.mesh";
        worker.Filenames["editor limits"] = "limits.xml";
        darkMod.Records.Add(worker);
        var group = new FcsRecord { StringId = "5007277-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        group.References["races"] = [new FcsReference("5007275-Dark Hive.mod", 0, 0, 0)];
        darkMod.Records.Add(group);

        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Dark Hive.mod", darkMod));
        CompatTestHarness.RunDataPhase(db);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(db));

        var relations = FactionRelations.Build(db);
        Assert.True(HiveLineageRegistry.TryGetNpcHive(relations, relations.IndexOf("5007286-Dark Hive.mod"), "5007275-Dark Hive.mod", out var darkHive));
        Assert.Equal(HiveId.Dark, darkHive);

        // Hostile rogue bandit factions must NOT falsely resolve as HiveId.Dark via race fallback!
        Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, relations.IndexOf("5131014-Dark Hive.mod"), "5007275-Dark Hive.mod", out _));
        Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, relations.IndexOf("5131935-Dark Hive.mod"), "5007275-Dark Hive.mod", out _));
        Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, relations.IndexOf("5132544-Dark Hive.mod"), "5007275-Dark Hive.mod", out _));
    }

    [Fact]
    public void CompatMechanicSettingsDefaultTrueExceptExternalUweExtensionAndHideWhenAbsent()
    {
        var settings = new HiveSettings();

        // All propagated mechanic toggles default true; ExtendUweMechanicsToExternalHives defaults false.
        Assert.True(settings.UseQueenRetextureStatsAndTraits);
        Assert.True(settings.ApplyHiverQueenNaturalArmour);
        Assert.True(settings.ApplyPraetorianFixBodyMorph);
        Assert.True(settings.UseUhmWeatherImmunities);
        Assert.True(settings.UseUhmHiveRebalance);
        Assert.True(settings.UseUhmPraetorianHealth);
        Assert.True(settings.UseUweHiverFists);
        Assert.True(settings.UseUweGasImmunity);
        Assert.True(settings.UseUweHiveRebalance);
        Assert.True(settings.UseUwePraetorianAttackSlots);
        Assert.True(settings.UseUweHiverCosmeticsAndAi);
        Assert.True(settings.UseUweTradeAndFactionHooks);
        Assert.True(settings.PropagatePearlTraitsToCompanions);
        Assert.True(settings.PropagatePrimordialSwimToPraetorian);
        Assert.False(settings.ExtendUweMechanicsToExternalHives);

        // Visibility flags stay hidden when compat mods are absent.
        var emptyLineages = new HiveLineageData();
        settings.ApplyAvailability(emptyLineages, hasQueenRetexture: false, hasUnlockedSubraces: false, hasHivesExpanded: false);
        Assert.False(settings.UniversalWastelandExpansionAvailable);
        Assert.False(settings.UltimateHiveModAvailable);
        Assert.False(settings.ShowQueenNaturalArmour);
        Assert.False(settings.ShowUwePraetorianAttackSlots);
        Assert.False(settings.ShowPearlCompanionTraits);
        Assert.False(settings.ShowPrimordialPraetorianTraits);
    }

    static FcsFile BuildQueenRetextureMod()
    {
        var mod = new FcsFile { Author = "QR", Description = "QueenRetexture", NextId = 5000000 };
        var southQ = new FcsRecord { StringId = HiverRaceRegistry.QueenRetextureSouthernQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen South" };
        southQ.Floats["hunger rate"] = 1.5f;
        southQ.Floats["bleed rate"] = 0.1f;
        southQ.Floats["max blood"] = 75f;
        southQ.Ints["speed min skill"] = 70;
        southQ.Ints["speed max skill"] = 140;
        southQ.Ints["blood colour"] = 8388608;
        southQ.Filenames["male mesh"] = "south_q.mesh";
        southQ.References["severed limbs"] = [new FcsReference(SouthSeveredLimbId, 0, 0, 0)];
        mod.Records.Add(southQ);

        var deadQ = new FcsRecord { StringId = HiverRaceRegistry.QueenRetextureDeadhiveQueenId, RecordType = FcsRecordType.Race, Name = "Dead Hive Queen" };
        deadQ.Floats["hunger rate"] = 1.5f;
        deadQ.Floats["bleed rate"] = 0.1f;
        deadQ.Floats["max blood"] = 75f;
        deadQ.Ints["speed min skill"] = 70;
        deadQ.Ints["speed max skill"] = 140;
        deadQ.Ints["blood colour"] = 14793778;
        deadQ.Filenames["male mesh"] = "dead_q.mesh";
        deadQ.References["severed limbs"] = [new FcsReference(DeadSeveredLimbId, 0, 0, 0)];
        mod.Records.Add(deadQ);

        var queenieLine = new FcsRecord { StringId = "4999116-QueenRetexture.mod", RecordType = FcsRecordType.DialogueLine, Name = "QUEENIE" };
        queenieLine.Strings["text0"] = "QUEENIE!";
        queenieLine.References["target race"] =
        [
            new FcsReference(HiverRaceRegistry.QueenRetextureSouthernQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(queenieLine);

        // Mirror real QueenRetexture.mod (1737749536): edits vanilla Southern Hive group and creates
        // its own competing "Dead Hive" RaceGroup (1535103-QueenRetexture.mod).
        southQ.Bools["playable"] = true;
        southQ.Filenames["editor limits"] = @".\data\editor\editor_data_stick_queen.xml";
        deadQ.Bools["playable"] = true;
        deadQ.Filenames["editor limits"] = @".\data\editor\editor_data_stick_queen.xml";

        var southGroupEdit = new FcsRecord
        {
            StringId = CompatTestHarness.SouthernHiveGroupId,
            RecordType = FcsRecordType.RaceGroup,
            Name = "Southern Hive",
            Flags = 1,
        };
        southGroupEdit.References["races"] = [new FcsReference(HiverRaceRegistry.QueenRetextureSouthernQueenId, 0, 0, 0)];
        mod.Records.Add(southGroupEdit);

        var deadHiveGroup = new FcsRecord
        {
            StringId = "1535103-QueenRetexture.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Dead Hive",
        };
        deadHiveGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
        ];
        mod.Records.Add(deadHiveGroup);
        return mod;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void QueenRetextureDuplicateDeadHiveGroupIsSuppressedAndAllThreeQueensAreStandardizedInCreation(
        bool queenRetextureBeforePlayableHivers)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var qr = BuildQueenRetextureMod();

        var db = queenRetextureBeforePlayableHivers
            ? harness.Load(("gamedata.base", vanilla), ("QueenRetexture.mod", qr), ("PlayableHivers.mod", ph))
            : harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", ph), ("QueenRetexture.mod", qr));

        CompatTestHarness.RunDataPhase(db);
        HiveCreationAndStartsRuntime.Bind(new SettingsBridge(new HiveSettings()));

        var rawGroups = PlayableRaces.Of(db);
        var filteredOn = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, bridge: null);

        // QueenRetexture's competing Dead Hive RaceGroup must never appear alongside canonical 44-PlayableHivers.mod.
        Assert.DoesNotContain(filteredOn, g => g.Group.StringId == "1535103-QueenRetexture.mod");

        var western = Assert.Single(filteredOn, g => g.Group.StringId == CompatTestHarness.WesternHiveGroupId);
        var southern = Assert.Single(filteredOn, g => g.Group.StringId == CompatTestHarness.SouthernHiveGroupId);
        var deadhive = Assert.Single(filteredOn, g => g.Group.StringId == CompatTestHarness.DeadhiveGroupId);

        Assert.Contains(western.Races, r => r.StringId == HiverRaceRegistry.WesternQueenId);
        Assert.Contains(southern.Races, r => r.StringId == HiverRaceRegistry.SouthernQueenId);
        Assert.Contains(deadhive.Races, r => r.StringId == HiverRaceRegistry.DeadhiveQueenId);

        // Competing Queens are suppressed across all three lineages.
        var allVisibleRaceIds = filteredOn.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
        Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, allVisibleRaceIds);
        Assert.DoesNotContain(HiverRaceRegistry.QueenRetextureSouthernQueenId, allVisibleRaceIds);
        Assert.DoesNotContain(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, allVisibleRaceIds);

        // No race ID may appear in more than one creation group (otherwise CharacterEditorPanel.IndexOf traps stepping).
        Assert.Equal(allVisibleRaceIds.Count, allVisibleRaceIds.Distinct(StringComparer.Ordinal).Count());

        var reachable = SimulateEditorReachableRaceIds(filteredOn);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, reachable);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, reachable);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, reachable);

        // PlayableQueens = false hides all three Queens identically.
        var bridgeOff = new SettingsBridge(new HiveSettings { PlayableQueens = false });
        var filteredOff = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, bridgeOff);
        var offRaceIds = filteredOff.SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, offRaceIds);
        Assert.DoesNotContain(HiverRaceRegistry.SouthernQueenId, offRaceIds);
        Assert.DoesNotContain(HiverRaceRegistry.DeadhiveQueenId, offRaceIds);
        Assert.Contains(HiverRaceRegistry.DeadhiveWorkerId, offRaceIds);

        // Dialogue parity: 1535103-QueenRetexture.mod receives Deadhive Queen (41) for DC_IS_SAME_RACE_AS_ME.
        var qrDeadGroup = db.Find("1535103-QueenRetexture.mod")!;
        Assert.Contains(qrDeadGroup.GetReferences("races"), r => r.TargetStringId == HiverRaceRegistry.DeadhiveQueenId);
    }

    [Fact]
    public void UnregisteredCompetingDeadhiveRaceGroupCannotShadowCanonicalDeadhiveQueenInCreation()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();

        var thirdParty = new FcsFile { Author = "ThirdParty", Description = "Unregistered Fogmen Unlock", NextId = 9100 };
        var pureDuplicateGroup = new FcsRecord
        {
            StringId = "9001-UnknownFogmenUnlock.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Fogmen",
        };
        pureDuplicateGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
        ];
        thirdParty.Records.Add(pureDuplicateGroup);

        var customNonHiver = new FcsRecord
        {
            StringId = "9003-UnknownFogmenUnlock.mod",
            RecordType = FcsRecordType.Race,
            Name = "Custom Mutant",
        };
        customNonHiver.Bools["playable"] = true;
        customNonHiver.Filenames["editor limits"] = @".\data\editor\editor_data_human.xml";
        thirdParty.Records.Add(customNonHiver);

        var mixedGroup = new FcsRecord
        {
            StringId = "9002-UnknownFogmenUnlock.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Mixed Mutants",
        };
        mixedGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference("9003-UnknownFogmenUnlock.mod", 0, 0, 0),
        ];
        thirdParty.Records.Add(mixedGroup);

        // Load third-party mod BEFORE PlayableHivers so its groups appear first in raw data order.
        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("UnknownFogmenUnlock.mod", thirdParty),
            ("PlayableHivers.mod", ph));
        CompatTestHarness.RunDataPhase(db);
        HiveCreationAndStartsRuntime.Bind(new SettingsBridge(new HiveSettings()));

        var filtered = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);

        Assert.DoesNotContain(filtered, g => g.Group.StringId == "9001-UnknownFogmenUnlock.mod");
        var mixed = Assert.Single(filtered, g => g.Group.StringId == "9002-UnknownFogmenUnlock.mod");
        Assert.Equal(["9003-UnknownFogmenUnlock.mod"], mixed.Races.Select(r => r.StringId).ToArray());

        var deadhive = Assert.Single(filtered, g => g.Group.StringId == CompatTestHarness.DeadhiveGroupId);
        Assert.Contains(deadhive.Races, r => r.StringId == HiverRaceRegistry.DeadhiveQueenId);

        var reachable = SimulateEditorReachableRaceIds(filtered);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, reachable);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, reachable);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, reachable);
        Assert.Contains("9003-UnknownFogmenUnlock.mod", reachable);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RealWorkshopLoadOrderExposesAllThreeQueensEquallyInWanderingTraderCreation(
        bool queenRetextureBeforePlayableHivers)
    {
        string? kenshiPath = Environment.GetEnvironmentVariable("KENSHI_PATH");
        if (string.IsNullOrWhiteSpace(kenshiPath) || !Directory.Exists(kenshiPath))
            return;

        string? workshopRoot = LocateSteamWorkshopRoot(kenshiPath);
        if (workshopRoot is null)
            return;

        string acpPath = Path.Combine(workshopRoot, "3066628535", "Animation - Collection Pack.mod");
        string qrPath = Path.Combine(workshopRoot, "1737749536", "QueenRetexture.mod");
        string hpPath = Path.Combine(workshopRoot, "1820566492", "Hive Prosthetics.mod");
        string juryPath = Path.Combine(workshopRoot, "3544471746", "Juryrigged - All Races Playable.mod");
        string basePath = Path.Combine(kenshiPath, "data", "gamedata.base");
        string newworldPath = Path.Combine(kenshiPath, "data", "Newwworld.mod");
        string dialoguePath = Path.Combine(kenshiPath, "data", "Dialogue.mod");
        string rebirthPath = Path.Combine(kenshiPath, "data", "rebirth.mod");

        if (!File.Exists(basePath)
            || !File.Exists(newworldPath)
            || !File.Exists(dialoguePath)
            || !File.Exists(rebirthPath)
            || !File.Exists(acpPath)
            || !File.Exists(qrPath)
            || !File.Exists(hpPath)
            || !File.Exists(juryPath))
        {
            return;
        }

        string? phModPath = LocateBuiltPlayableHiversMod();
        if (phModPath is null)
            return;

        var loadOrder = new LoadOrder();
        loadOrder.Entries.Add(new LoadOrderEntry("gamedata.base", basePath));
        loadOrder.Entries.Add(new LoadOrderEntry("Newwworld.mod", newworldPath));
        loadOrder.Entries.Add(new LoadOrderEntry("Dialogue.mod", dialoguePath));
        loadOrder.Entries.Add(new LoadOrderEntry("rebirth.mod", rebirthPath));
        loadOrder.Entries.Add(new LoadOrderEntry("Animation - Collection Pack.mod", acpPath));
        if (queenRetextureBeforePlayableHivers)
        {
            loadOrder.Entries.Add(new LoadOrderEntry("QueenRetexture.mod", qrPath));
            loadOrder.Entries.Add(new LoadOrderEntry("Hive Prosthetics.mod", hpPath));
            loadOrder.Entries.Add(new LoadOrderEntry(Path.GetFileName(phModPath), phModPath));
        }
        else
        {
            loadOrder.Entries.Add(new LoadOrderEntry("Hive Prosthetics.mod", hpPath));
            loadOrder.Entries.Add(new LoadOrderEntry(Path.GetFileName(phModPath), phModPath));
            loadOrder.Entries.Add(new LoadOrderEntry("QueenRetexture.mod", qrPath));
        }

        loadOrder.Entries.Add(new LoadOrderEntry("Juryrigged - All Races Playable.mod", juryPath));

        var db = GameDatabase.Load(loadOrder);
        CompatTestHarness.RunDataPhase(db);
        HiveCreationAndStartsRuntime.Bind(new SettingsBridge(new HiveSettings()));

        // Verify The Wandering Trader (1994-gamedata.base) has standardized Queen availability across all 3 Hives.
        var wanderingTrader = db.Find("1994-gamedata.base");
        Assert.NotNull(wanderingTrader);
        var forceRace = wanderingTrader.GetReferences("force race").Select(r => r.TargetStringId).ToArray();
        var rawGroups = PlayableRaces.Of(db, forceRace);
        var filtered = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, bridge: null);

        Assert.DoesNotContain(filtered, g => g.Group.StringId == "1535103-QueenRetexture.mod");

        var western = Assert.Single(filtered, g => g.Group.StringId == CompatTestHarness.WesternHiveGroupId);
        var southern = Assert.Single(filtered, g => g.Group.StringId == CompatTestHarness.SouthernHiveGroupId);
        var deadhive = Assert.Single(filtered, g => g.Group.StringId == CompatTestHarness.DeadhiveGroupId);

        Assert.Contains(western.Races, r => r.StringId == HiverRaceRegistry.WesternQueenId);
        Assert.Contains(southern.Races, r => r.StringId == HiverRaceRegistry.SouthernQueenId);
        Assert.Contains(deadhive.Races, r => r.StringId == HiverRaceRegistry.DeadhiveQueenId);

        var allRaceIds = filtered.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
        Assert.Equal(allRaceIds.Count, allRaceIds.Distinct(StringComparer.Ordinal).Count());

        var reachable = SimulateEditorReachableRaceIds(filtered);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, reachable);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, reachable);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, reachable);
    }

    /// <summary>
    /// Simulates Meitou's <c>CharacterEditorPanel</c> RaceRight + SubRaceRight navigation using its exact
    /// first-match <c>IndexOf(groups, currentRace)</c> lookup, returning every race ID a player can reach.
    /// </summary>
    static HashSet<string> SimulateEditorReachableRaceIds(IReadOnlyList<EditorRaceGroup> groups)
    {
        var reachable = new HashSet<string>(StringComparer.Ordinal);
        if (groups.Count == 0)
            return reachable;

        static int IndexOf(IReadOnlyList<EditorRaceGroup> gList, string raceId)
        {
            for (int i = 0; i < gList.Count; i++)
            {
                if (gList[i].Races.Any(r => string.Equals(r.StringId, raceId, StringComparison.Ordinal)))
                    return i;
            }

            return -1;
        }

        string currentRaceId = groups[0].Races[0].StringId;
        for (int groupStep = 0; groupStep < groups.Count; groupStep++)
        {
            int g = Math.Max(0, IndexOf(groups, currentRaceId));
            int r = Math.Max(0, groups[g].Races.ToList().FindIndex(x => string.Equals(x.StringId, currentRaceId, StringComparison.Ordinal)));

            // Cycle every subrace within the current resolved group.
            for (int subStep = 0; subStep < groups[g].Races.Count; subStep++)
            {
                reachable.Add(groups[g].Races[r].StringId);
                r = (r + 1) % groups[g].Races.Count;
            }

            // Click RaceRightButton from the current resolved group.
            int nextG = (g + 1) % groups.Count;
            currentRaceId = groups[nextG].Races[0].StringId;
        }

        return reachable;
    }

    static string? LocateSteamWorkshopRoot(string kenshiPath)
    {
        string? steamApps = Directory.GetParent(Path.GetFullPath(kenshiPath).TrimEnd(Path.DirectorySeparatorChar))?.Parent?.FullName;
        if (steamApps is not null)
        {
            string candidate = Path.Combine(steamApps, "workshop", "content", "233860");
            if (Directory.Exists(candidate))
                return candidate;
        }

        string homeCandidate = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local", "share", "Steam", "steamapps", "workshop", "content", "233860");
        return Directory.Exists(homeCandidate) ? homeCandidate : null;
    }

    static string? LocateBuiltPlayableHiversMod()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "meitou.json")))
            {
                string devMod = Path.Combine(dir.FullName, "out", "PlayableHivers-dev", "PlayableHivers-dev.mod");
                if (File.Exists(devMod))
                    return devMod;

                string releaseMod = Path.Combine(dir.FullName, "out", "PlayableHivers", "PlayableHivers.mod");
                if (File.Exists(releaseMod))
                    return releaseMod;
            }

            dir = dir.Parent;
        }

        return null;
    }

    static FcsFile BuildJustAHiverModWithShells()
    {
        var mod = new FcsFile { Author = "JHM", Description = "Just a Hiver Mod", NextId = 1532600 };
        mod.Records.Add(new FcsRecord { StringId = HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" });
        mod.Records.Add(new FcsRecord { StringId = HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" });
        var q = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        q.Bools["no shirts"] = false;
        q.References["natural armour"] =
        [
            new FcsReference(HiverExoskeletonId, 0, 0, 0),
            new FcsReference(HiverShellId, 0, 0, 0),
        ];
        mod.Records.Add(q);
        return mod;
    }

    static FcsFile BuildHivesExpandedSimple()
    {
        var mod = new FcsFile { Author = "HE", Description = "Hiver_Expansion", NextId = 1535300 };
        foreach (var (id, name) in new[]
        {
            (HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian"),
            (HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South Hive"),
            (HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian "),
        })
        {
            var p = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            p.Bools["no shirts"] = true;
            p.Filenames["male mesh"] = "prae.mesh";
            p.Filenames["editor limits"] = "prae.xml";
            mod.Records.Add(p);
        }

        return mod;
    }

    static FcsFile BuildPraetorianFixWithBody()
    {
        var mod = new FcsFile { Author = "PF", Description = "Praetorian fix", NextId = 200 };
        var p = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian", Flags = 1 };
        p.Bools["no shirts"] = false;
        mod.Records.Add(p);

        var npc = new FcsRecord { StringId = "1535204-Hiver_Expansion.mod", RecordType = FcsRecordType.Character, Name = "Praetorian Droneguard", Flags = 1 };
        npc.Filenames["body"] = FixedPraeBodyPath;
        mod.Records.Add(npc);
        return mod;
    }

    static FcsFile BuildPearlBase()
    {
        var mod = new FcsFile { Author = "Pearl", Description = "Pearl Hive", NextId = 5008000 };
        var group = new FcsRecord { StringId = "5007288-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        var w = new FcsRecord { StringId = "5007282-Pearl Hive.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Worker Drone" };
        w.Bools["playable"] = true;
        w.Floats["heal rate"] = 4.0f;
        w.Floats["bleed rate"] = 0.15f;
        w.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        w.Ints["weather immunity1"] = (int)WeatherAffecting.DustStorm;
        w.Filenames["male mesh"] = "stick.mesh";
        w.Filenames["editor limits"] = "limits.xml";
        mod.Records.Add(w);
        group.References["races"] = [new FcsReference("5007282-Pearl Hive.mod", 0, 0, 0)];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildPearlQueenPatch()
    {
        var mod = new FcsFile { Author = "PearlQ", Description = "Pearl Queen", NextId = 100 };
        var q = new FcsRecord { StringId = "10-Pearl queen patch.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Queen" };
        q.Bools["playable"] = true;
        q.Floats["heal rate"] = 1.0f;
        q.Floats["bleed rate"] = 0.2f;
        q.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        q.Filenames["male mesh"] = "queen.mesh";
        q.Filenames["editor limits"] = "queen.xml";
        mod.Records.Add(q);
        return mod;
    }

    static FcsFile BuildPearlPraetorianPatch()
    {
        var mod = new FcsFile { Author = "PearlP", Description = "Pearl Praetorian", NextId = 100 };
        var p = new FcsRecord { StringId = "10-Pearl Hive Praetorian.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Praetorian" };
        p.Bools["playable"] = true;
        p.Floats["heal rate"] = 1.0f;
        p.Floats["bleed rate"] = 0.3f;
        p.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        p.Filenames["male mesh"] = "prae.mesh";
        p.Filenames["editor limits"] = "prae.xml";
        mod.Records.Add(p);
        return mod;
    }

    static FcsFile BuildVanillaWithWesternShopDialogues()
    {
        var mod = CompatTestHarness.BuildVanillaBase();
        // Remove conflicting WesternShopRejectLineId record that reused 43329-rebirth.mod as DialogueLine
        mod.Records.RemoveAll(r => r.StringId == "43329-rebirth.mod");
        mod.Records.Add(new FcsRecord { StringId = "43329-rebirth.mod", RecordType = FcsRecordType.Dialogue, Name = "hive shopkeep sees" });
        mod.Records.Add(new FcsRecord { StringId = "43349-rebirth.mod", RecordType = FcsRecordType.Dialogue, Name = "hive shop talk" });
        return mod;
    }

    static FcsFile BuildPlayableHiversWithRejectCond()
    {
        var mod = CompatTestHarness.BuildPlayableHiversStub();
        var cond = new FcsRecord { StringId = "50-PlayableHivers.mod", RecordType = FcsRecordType.DialogAction, Name = "Western rejects hive" };
        cond.Ints["condition name"] = HiveDialogueConditions.WesternHiveRejectsOtherHivesCode;
        cond.Ints["compare by"] = 0;
        cond.Ints["who"] = 1;
        mod.Records.Add(cond);
        return mod;
    }

    static FcsFile BuildPrimordialWithShopRejects()
    {
        var mod = new FcsFile { Author = "Radiant", Description = "Radiant Ancient Hive", NextId = 5012000 };
        var group = new FcsRecord { StringId = "5007296-Radiant Ancient Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Primordial Hive" };
        var w = new FcsRecord { StringId = "5007304-Radiant Ancient Hive.mod", RecordType = FcsRecordType.Race, Name = "Primordial Hive Worker Drone" };
        w.Bools["playable"] = true;
        w.Floats["swim speed mult"] = 3.0f;
        w.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        w.Filenames["male mesh"] = "stick.mesh";
        w.Filenames["editor limits"] = "limits.xml";
        mod.Records.Add(w);
        group.References["races"] = [new FcsReference("5007304-Radiant Ancient Hive.mod", 0, 0, 0)];
        mod.Records.Add(group);

        var line1 = new FcsRecord { StringId = "5011818-Radiant Ancient Hive.mod", RecordType = FcsRecordType.DialogueLine, Name = "No trade red one" };
        line1.References["target race"] = [new FcsReference("5007304-Radiant Ancient Hive.mod", 0, 0, 0)];
        var line2 = new FcsRecord { StringId = "5011824-Radiant Ancient Hive.mod", RecordType = FcsRecordType.DialogueLine, Name = "Lost red one again" };
        line2.References["target race"] = [new FcsReference("5007304-Radiant Ancient Hive.mod", 0, 0, 0)];
        var line3 = new FcsRecord { StringId = "5011835-Radiant Ancient Hive.mod", RecordType = FcsRecordType.DialogueLine, Name = "Sees red one" };
        line3.References["target race"] = [new FcsReference("5007304-Radiant Ancient Hive.mod", 0, 0, 0)];
        mod.Records.AddRange([line1, line2, line3]);

        var talkMerge = new FcsRecord { StringId = "43349-rebirth.mod", RecordType = FcsRecordType.Dialogue, Name = "hive shop talk", Flags = 1 };
        talkMerge.References["lines"] =
        [
            new FcsReference("5011818-Radiant Ancient Hive.mod", 0, 0, 0),
            new FcsReference("5011824-Radiant Ancient Hive.mod", 0, 0, 0),
        ];
        var seeMerge = new FcsRecord { StringId = "43329-rebirth.mod", RecordType = FcsRecordType.Dialogue, Name = "hive shopkeep sees", Flags = 1 };
        seeMerge.References["lines"] = [new FcsReference("5011835-Radiant Ancient Hive.mod", 0, 0, 0)];
        mod.Records.AddRange([talkMerge, seeMerge]);
        return mod;
    }

    static FcsFile BuildPrimordialPraetorianPatch()
    {
        var mod = new FcsFile { Author = "PrimP", Description = "Primordial Praetorian", NextId = 100 };
        var p = new FcsRecord { StringId = "10-Radiant Primordial Hive - Praetorian Patch.mod", RecordType = FcsRecordType.Race, Name = "Primordial Hive Praetorian" };
        p.Bools["playable"] = true;
        p.Floats["swim speed mult"] = 1.0f;
        p.Ints["extra attack slots"] = 2;
        p.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        p.Filenames["male mesh"] = "prae.mesh";
        p.Filenames["editor limits"] = "prae.xml";
        mod.Records.Add(p);
        return mod;
    }
}
