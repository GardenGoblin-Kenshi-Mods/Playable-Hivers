using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Save;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using PlayableHivers.Packaging;
using PlayableHivers.Tests.Compatibility;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Verifies the <c>direct-base-races</c> architecture:
/// <list type="bullet">
///   <item>Direct in-place edits on the 6 vanilla Southern/Deadhive races (zero stat/bleed divergence).</item>
///   <item>Explicit Queen definitions (<c>33</c>, <c>37</c>, <c>41-PlayableHivers.mod</c>) keeping NPC boss Queens untouched.</item>
///   <item>Direct in-place edits on <c>Hives Expanded</c> Praetorians and external Hive mods (zero cloned race IDs).</item>
///   <item>One-way legacy save recovery from retired <c>34</c>–<c>40</c>, <c>68</c>–<c>70</c>, and <c>100</c>–<c>229</c> IDs.</item>
/// </list>
/// </summary>
[Collection("HarmonyTests")]
public sealed class DirectBaseRacesTests
{
    [Fact]
    public void VanillaNonQueensAreEditedDirectlyWithoutStatDivergenceWhileBossQueenRemainsUntouched()
    {
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var southPrince = baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaSouthernPrinceId);
        southPrince.Floats["bleed rate"] = 0.25f;
        southPrince.Floats["heal rate"] = 1.75f;

        var db = new GameDatabase();
        db.Apply(baseMod, "gamedata.base");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        // Retired cloned non-Queen IDs do not exist.
        Assert.Null(db.Find(HiverRaceRegistry.LegacySouthernPrinceId));
        Assert.Null(db.Find(HiverRaceRegistry.LegacyDeadhiveSoldierId));

        // Vanilla Southern Prince is directly playable with zero stat divergence.
        var liveSouthPrince = db.Find(HiverRaceRegistry.VanillaSouthernPrinceId);
        Assert.NotNull(liveSouthPrince);
        Assert.True(liveSouthPrince.GetBool("playable", false));
        Assert.Equal(0.25f, liveSouthPrince.GetFloat("bleed rate", 0f));
        Assert.Equal(1.75f, liveSouthPrince.GetFloat("heal rate", 0f));
        Assert.Contains(
            (int)WeatherAffecting.Acid,
            liveSouthPrince.Ints.Where(static pair => pair.Key.StartsWith("weather immunity", StringComparison.Ordinal))
                .Select(static pair => pair.Value));

        // Vanilla NPC boss Queen (57335) stays robotic & unplayable while explicit playable Queens (33/37/41) default to robotic hunger-enabled (OrganicQueens = Off).
        var bossQueen = db.Find(HiverRaceRegistry.VanillaHiveQueenId);
        Assert.NotNull(bossQueen);
        Assert.False(bossQueen.GetBool("playable", true));
        Assert.True(bossQueen.GetBool("is robot", false));

        foreach (string queenId in new[] { HiverRaceRegistry.WesternQueenId, HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.DeadhiveQueenId })
        {
            var queen = db.Find(queenId);
            Assert.NotNull(queen);
            Assert.True(queen.GetBool("playable", false));
            Assert.True(queen.GetBool("is robot", false));
            Assert.Equal(3.0f, queen.GetFloat("hunger rate", 0f), precision: 2);
        }

        // Character creation offers vanilla Southern & Deadhive non-Queens directly alongside explicit Queens, without duplicates.
        var groups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        var offeredIds = groups.SelectMany(static g => g.Races).Select(static r => r.StringId).ToList();
        Assert.Contains(HiverRaceRegistry.VanillaSouthernPrinceId, offeredIds);
        Assert.Contains(HiverRaceRegistry.VanillaDeadhiveSoldierId, offeredIds);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, offeredIds);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, offeredIds);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, offeredIds);
        Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, offeredIds);
    }

    [Fact]
    public void HivesExpandedAndExternalHiveCompatAlterExternalRecordsDirectlyWithoutCloning()
    {
        var pearlMod = new FcsFile { Author = "Dudodlak", Description = "Pearl Hive", NextId = 5007400 };
        var pearlWorker = new FcsRecord { StringId = "5007282-Pearl Hive.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Worker Drone" };
        pearlWorker.Bools["playable"] = false;
        pearlWorker.Floats["heal rate"] = 4.0f;
        pearlWorker.Filenames["male mesh"] = "data/character/meshes/pearl.mesh";
        pearlWorker.Filenames["editor limits"] = "data/character/hive.limits";
        pearlMod.Records.Add(pearlWorker);

        var pearlGroup = new FcsRecord { StringId = "5007288-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        pearlGroup.References["races"] = [new FcsReference("5007282-Pearl Hive.mod", 0, 0, 0)];
        pearlMod.Records.Add(pearlGroup);

        var db = new GameDatabase();
        db.Apply(CompatTestHarness.BuildVanillaBase(), "gamedata.base");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");
        db.Apply(CompatTestHarness.BuildHivesExpandedMod(), HivesExpanded.ModFileName);
        db.Apply(pearlMod, "Pearl Hive.mod");

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        // Zero cloned race IDs created for Hives Expanded or Pearl Hive.
        Assert.Null(db.Find(HiverRaceRegistry.LegacyWesternPraetorianId));
        Assert.Null(db.Find("100-PlayableHivers.mod"));

        // Direct in-place edits applied onto original external IDs.
        var westernPrae = db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId);
        Assert.NotNull(westernPrae);
        Assert.True(westernPrae.GetBool("playable", false));
        Assert.True(westernPrae.GetBool("no hats", false));

        var livePearlWorker = db.Find("5007282-Pearl Hive.mod");
        Assert.NotNull(livePearlWorker);
        Assert.True(livePearlWorker.GetBool("playable", false));
        Assert.Equal(4.0f, livePearlWorker.GetFloat("heal rate", 0f));
    }

    [Fact]
    public void LegacyClonedSaveRaceIdsRecoverOntoDirectVanillaAndExternalIds()
    {
        var db = new GameDatabase();
        db.Apply(CompatTestHarness.BuildVanillaBase(), "gamedata.base");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");
        CompatTestHarness.RunDataPhase(db);

        var appearance = new FcsRecord { StringId = "app-1", RecordType = FcsRecordType.Character, Name = "app" };
        appearance.References["race"] = [new FcsReference(HiverRaceRegistry.LegacySouthernPrinceId, 0, 0, 0)];
        var gameState = new FcsRecord { StringId = "gs-1", RecordType = FcsRecordType.Character, Name = "OldSouthPrince" };
        var platoon = new SavePlatoon(new FcsRecord { Name = "Player" }, file: null);
        var legacySouthPrince = new SaveCharacter(platoon, new FcsInstance { Id = "inst-1" })
        {
            GameState = gameState,
            RecordId = "20-PlayableHivers.mod",
            Appearance = appearance,
        };

        Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(legacySouthPrince, db));
        Assert.Equal(HiverRaceRegistry.VanillaSouthernPrinceId, appearance.References["race"][0].TargetStringId);
    }

    [Fact]
    public void UweRebalanceAndCosmeticsOptOutReversesRaceAttributesUsingBaseGameDataWithoutTouchingEquipmentOrUnrelatedHeads()
    {
        var cleanBaseFile = CompatTestHarness.BuildVanillaBase();
        var cleanSouthPrince = cleanBaseFile.Records.First(r => r.StringId == HiverRaceRegistry.VanillaSouthernPrinceId);
        cleanSouthPrince.Floats["min blood"] = 50f;
        cleanSouthPrince.Floats["max blood"] = 50f;
        cleanSouthPrince.Floats["vision range mult"] = 1.0f;
        cleanSouthPrince.Filenames["body mask male"] = "vanilla_mask.dds";
        cleanSouthPrince.References["heads male"] = [new FcsReference("vanilla-head", 100, 0, 0)];
        cleanSouthPrince.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 75, 0)];

        var cleanDeadWorker = cleanBaseFile.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveWorkerId);
        cleanDeadWorker.Floats["hunger rate"] = 0.5f;
        cleanDeadWorker.Bools["no shirts"] = true;

        var cleanBaseDb = new GameDatabase();
        cleanBaseDb.Apply(cleanBaseFile, "gamedata.base");

        // UWE modifies Southern Prince & Deadhive Worker directly (stats, blood, vision, anatomy, shirt slot, heads, body mask).
        var uweMod = new FcsFile { Author = "UWE", Description = "Synthetic UWE", NextId = 5040000 };
        uweMod.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        uweMod.Records.Add(new FcsRecord { StringId = "uwe-head-1", RecordType = FcsRecordType.Head, Name = "UWE South Head" });

        var uweSouthPrince = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernPrinceId, RecordType = FcsRecordType.Race, Name = "Hive Prince South", Flags = 1 };
        uweSouthPrince.Floats["min blood"] = 90f;
        uweSouthPrince.Floats["max blood"] = 90f;
        uweSouthPrince.Floats["vision range mult"] = 1.4f;
        uweSouthPrince.Filenames["body mask male"] = "uwe_mask.dds";
        uweSouthPrince.References["heads male"] = [new FcsReference("uwe-head-1", 100, 0, 0)];
        uweSouthPrince.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 120, 0)];
        uweMod.Records.Add(uweSouthPrince);

        var uweDeadWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId, RecordType = FcsRecordType.Race, Name = "Deadhive Worker", Flags = 1 };
        uweDeadWorker.Floats["hunger rate"] = 1.25f;
        uweDeadWorker.Bools["no shirts"] = false; // Equipment wearing — should NOT be reverted!
        uweMod.Records.Add(uweDeadWorker);

        // Unrelated cosmetic mod adds its own head onto Southern Prince.
        var cosmeticMod = new FcsFile { Author = "Cosmetic", Description = "Extra Heads", NextId = 10 };
        cosmeticMod.Records.Add(new FcsRecord { StringId = "third-party-head", RecordType = FcsRecordType.Head, Name = "Third-Party Head" });
        var cosmeticPatch = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernPrinceId, RecordType = FcsRecordType.Race, Name = "Hive Prince South", Flags = 1 };
        cosmeticPatch.References["heads male"] = [new FcsReference("third-party-head", 100, 0, 0)];
        cosmeticMod.Records.Add(cosmeticPatch);

        var db = new GameDatabase();
        db.Apply(cleanBaseFile, "gamedata.base");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");
        db.Apply(uweMod, UniversalWastelandExpansionCompat.ModFileName);
        db.Apply(cosmeticMod, "ExtraHeads.mod");

        var settings = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.UseUweHiveRebalance)] = false,
            [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
        };
        var result = CompatTestHarness.RunDataPhase(db, userSettings: settings, cleanBase: cleanBaseDb);
        Assert.Empty(result.Errors);

        var liveSouthPrince = db.Find(HiverRaceRegistry.VanillaSouthernPrinceId)!;
        Assert.Equal(50f, liveSouthPrince.GetFloat("min blood", 0f));
        Assert.Equal(50f, liveSouthPrince.GetFloat("max blood", 0f));
        Assert.Equal(1.0f, liveSouthPrince.GetFloat("vision range mult", 0f));
        Assert.Equal("vanilla_mask.dds", liveSouthPrince.GetPath("body mask male"));
        Assert.Equal(75, liveSouthPrince.GetReferences("combat anatomy").First(r => r.TargetStringId == "32-gamedata.quack").Values.Value1);

        // UWE head removed surgically, while vanilla and unrelated third-party heads stay intact!
        var maleHeadIds = liveSouthPrince.GetReferences("heads male").Select(static r => r.TargetStringId).ToList();
        Assert.Contains("vanilla-head", maleHeadIds);
        Assert.Contains("third-party-head", maleHeadIds);
        Assert.DoesNotContain("uwe-head-1", maleHeadIds);

        // Deadhive Worker hunger rate reverted to vanilla, while equipment wearing (no shirts = false) is NOT touched!
        var liveDeadWorker = db.Find(HiverRaceRegistry.VanillaDeadhiveWorkerId)!;
        Assert.Equal(0.5f, liveDeadWorker.GetFloat("hunger rate", 0f));
        Assert.False(liveDeadWorker.GetBool("no shirts", true));
    }

    [Fact]
    public void UhmRebalanceAndWeatherOptOutReversesVanillaRaceAttributesUsingBaseGameData()
    {
        var cleanBaseFile = CompatTestHarness.BuildVanillaBase();
        var cleanSouthSoldier = cleanBaseFile.Records.First(r => r.StringId == HiverRaceRegistry.VanillaSouthernSoldierId);
        cleanSouthSoldier.Floats["heal rate"] = 1.0f;
        cleanSouthSoldier.Floats["bleed rate"] = 0.3f;
        cleanSouthSoldier.Floats["strength"] = 1.2f;
        cleanSouthSoldier.Ints["speed max skill"] = 140;
        cleanSouthSoldier.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;

        var cleanBaseDb = new GameDatabase();
        cleanBaseDb.Apply(cleanBaseFile, "gamedata.base");

        var uhmMod = new FcsFile { Author = "UHM", Description = "Synthetic UHM", NextId = 100 };
        var easternWorker = new FcsRecord { StringId = "24-Ultimate Hive Mod.mod", RecordType = FcsRecordType.Race, Name = "Eastern Worker" };
        easternWorker.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        easternWorker.Filenames["editor limits"] = "data/character/hive.limits";
        uhmMod.Records.Add(easternWorker);
        var uhmSouthSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "Hive Soldier South", Flags = 1 };
        uhmSouthSoldier.Floats["heal rate"] = 2.5f;
        uhmSouthSoldier.Floats["bleed rate"] = 0.1f;
        uhmSouthSoldier.Floats["strength"] = 1.6f;
        uhmSouthSoldier.Ints["speed max skill"] = 165;
        uhmSouthSoldier.Ints["weather immunity1"] = (int)WeatherAffecting.Burning;
        uhmMod.Records.Add(uhmSouthSoldier);

        var db = new GameDatabase();
        db.Apply(cleanBaseFile, "gamedata.base");
        db.Apply(CompatTestHarness.BuildPlayableHiversStub(), "PlayableHivers.mod");
        db.Apply(uhmMod, UltimateHiveModCompat.ModFileName);

        var settings = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.UseUhmHiveRebalance)] = false,
            [nameof(HiveSettings.UseUhmWeatherImmunities)] = false,
        };
        var result = CompatTestHarness.RunDataPhase(db, userSettings: settings, cleanBase: cleanBaseDb);
        Assert.Empty(result.Errors);

        var liveSouthSoldier = db.Find(HiverRaceRegistry.VanillaSouthernSoldierId)!;
        Assert.Equal(1.0f, liveSouthSoldier.GetFloat("heal rate", 0f));
        Assert.Equal(0.3f, liveSouthSoldier.GetFloat("bleed rate", 0f));
        Assert.Equal(1.2f, liveSouthSoldier.GetFloat("strength", 0f));
        Assert.Equal(140, liveSouthSoldier.GetInt("speed max skill", 0));

        var immunities = liveSouthSoldier.Ints
            .Where(static pair => pair.Key.StartsWith("weather immunity", StringComparison.Ordinal))
            .Select(static pair => (WeatherAffecting)pair.Value)
            .ToList();
        Assert.Contains(WeatherAffecting.Acid, immunities);
        Assert.DoesNotContain(WeatherAffecting.Burning, immunities);
    }

    [Fact]
    public void DeadhiveQueenMatchesDeadhivePrinceBloodColourInDirectAndBackfillPaths()
    {
        const int deadhivePrinceBloodColour = 14990386;
        const int defaultQueenBloodColour = 8388608;

        // 1. Production PlayableHivers.mod path: Deadhive Queen matches Deadhive Prince blood colour definition.
        var baseMod = CompatTestHarness.BuildVanillaBase();
        var vanillaQueen = baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaHiveQueenId);
        vanillaQueen.Ints["blood colour"] = defaultQueenBloodColour;
        vanillaQueen.Ints["blood horizontal"] = 1;
        vanillaQueen.Floats["blood vertical"] = 0.15f;

        var vanillaDeadhivePrince = baseMod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhivePrinceId);
        vanillaDeadhivePrince.Ints["blood colour"] = deadhivePrinceBloodColour;
        vanillaDeadhivePrince.Ints["blood horizontal"] = 1;
        vanillaDeadhivePrince.Floats["blood vertical"] = 0.15f;

        var db = new GameDatabase();
        db.Apply(baseMod, "gamedata.base");
        db.Apply(PlayableHiversModBuilder.Build(), "PlayableHivers.mod");

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        var deadQueen = db.Find(HiverRaceRegistry.DeadhiveQueenId)!;
        var deadPrince = db.Find(HiverRaceRegistry.VanillaDeadhivePrinceId)!;
        var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
        var southQueen = db.Find(HiverRaceRegistry.SouthernQueenId)!;

        Assert.Equal(deadPrince.GetInt("blood colour"), deadQueen.GetInt("blood colour"));
        Assert.Equal(deadhivePrinceBloodColour, deadQueen.GetInt("blood colour"));
        Assert.Equal(deadPrince.GetInt("blood horizontal"), deadQueen.GetInt("blood horizontal"));
        Assert.Equal(deadPrince.GetFloat("blood vertical"), deadQueen.GetFloat("blood vertical"));
        Assert.Equal(RaceData.From(deadPrince, db).BloodColour, RaceData.From(deadQueen, db).BloodColour);
        Assert.Equal((uint)deadhivePrinceBloodColour, RaceData.From(deadQueen, db).BloodColour);
        Assert.Equal(defaultQueenBloodColour, westQueen.GetInt("blood colour"));
        Assert.Equal(defaultQueenBloodColour, southQueen.GetInt("blood colour"));

        // 2. Backfill path: stubbed Deadhive Queen without meshes/heads still inherits Deadhive Prince blood colour.
        var stubMod = CompatTestHarness.BuildPlayableHiversStub();
        var stubDeadQueen = stubMod.Records.First(r => r.StringId == HiverRaceRegistry.DeadhiveQueenId);
        stubDeadQueen.Filenames.Remove("male mesh");
        stubDeadQueen.References.Remove("heads female");
        stubDeadQueen.Ints.Remove("blood colour");

        var backfillDb = new GameDatabase();
        backfillDb.Apply(baseMod, "gamedata.base");
        backfillDb.Apply(stubMod, "PlayableHivers.mod");

        var backfillResult = CompatTestHarness.RunDataPhase(backfillDb);
        Assert.Empty(backfillResult.Errors);

        var backfilledDeadQueen = backfillDb.Find(HiverRaceRegistry.DeadhiveQueenId)!;
        Assert.Equal(deadhivePrinceBloodColour, backfilledDeadQueen.GetInt("blood colour"));
        Assert.Equal(1, backfilledDeadQueen.GetInt("blood horizontal"));
        Assert.Equal(0.15f, backfilledDeadQueen.GetFloat("blood vertical"));
    }
}
