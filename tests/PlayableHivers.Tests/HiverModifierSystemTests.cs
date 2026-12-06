using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Simulation.Bodies;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>
/// Tests for <see cref="HiverModifierSystem"/> (player-only per-character Acid immunity, raw-food diet,
/// and Queen run-speed uplift), robotic Queens with hunger, legacy v0.1.1 save race migration,
/// conditional Hive building costs, and load-order-independent Western Hive race-group cleanup.
/// </summary>
public sealed class HiverModifierSystemTests
{
    [Fact]
    public void ModifierSystemAppliesPlayerOnlyAcidRawFoodAndQueenSpeedWithoutTouchingNpcs()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        var settings = new HiveSettings
        {
            DeadhiveAcidImmunity = true,
            DeadhiveConsumeRawFoods = true,
            WesternAcidImmunity = true,
            WesternConsumeRawFoods = true,
        };
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        var baseDeadhive = new RaceData
        {
            StringId = HiverRaceRegistry.VanillaDeadhiveWorkerId,
            Name = "Deadhive Worker",
            WeatherImmunity = [],
            SpecialFood = new HashSet<string>(StringComparer.Ordinal),
        };
        var baseQueen = new RaceData
        {
            StringId = HiverRaceRegistry.VanillaHiveQueenId,
            Name = "Hive Queen",
            IsRobot = true,
            HungerRate = 3f,
            SpeedMinSkill = 20,
            SpeedMaxSkill = 30,
            WeatherImmunity = [WeatherAffecting.Acid],
            SpecialFood = new HashSet<string>(StringComparer.Ordinal),
        };

        var playerFogman = testWorld.SpawnPlayer("Player Fogman", Vector3.Zero, race: baseDeadhive);
        playerFogman.Cold.Stats = new CharacterStats();
        var npcFogman = testWorld.SpawnNpc("Wild Fogman", new Vector3(5f, 0f, 0f));
        npcFogman.Cold.Race = baseDeadhive;
        npcFogman.Cold.Stats = new CharacterStats();

        var playerQueen = testWorld.SpawnPlayer("Player Queen", new Vector3(2f, 0f, 0f), race: baseQueen);
        playerQueen.Cold.Stats = new CharacterStats();
        var npcQueen = testWorld.SpawnNpc("Wild Queen", new Vector3(8f, 0f, 0f));
        npcQueen.Cold.Race = baseQueen;
        npcQueen.Cold.Stats = new CharacterStats();

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        // Player Fogman gets Acid immunity + Raw Meat; wild NPC Fogman stays untouched.
        Assert.True(playerFogman.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.Contains(CompatRaceMechanics.RawMeatId, playerFogman.Cold.Race.SpecialFood);
        Assert.False(npcFogman.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
        Assert.DoesNotContain(CompatRaceMechanics.RawMeatId, npcFogman.Cold.Race.SpecialFood);

        // Player Queen stays robotic with hunger enabled AND gets 3x run speed (60..90); wild NPC Queen stays 20..30.
        Assert.True(playerQueen.Cold.Race!.IsRobot);
        Assert.Equal(3f, playerQueen.Cold.Race.HungerRate, precision: 2);
        Assert.Equal(60f, playerQueen.Cold.Race.SpeedMinSkill, precision: 1);
        Assert.Equal(90f, playerQueen.Cold.Race.SpeedMaxSkill, precision: 1);
        Assert.Equal(20f, npcQueen.Cold.Race!.SpeedMinSkill, precision: 1);
        Assert.Equal(30f, npcQueen.Cold.Race.SpeedMaxSkill, precision: 1);

        // Toggling Acid immunity & raw foods Off updates player Fogman live without touching wild NPCs.
        settings.DeadhiveAcidImmunity = false;
        settings.DeadhiveConsumeRawFoods = false;
        testWorld.RunTicks(2);
        Assert.False(playerFogman.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        Assert.DoesNotContain(CompatRaceMechanics.RawMeatId, playerFogman.Cold.Race.SpecialFood);
    }

    [Theory]
    [InlineData("33-PlayableHivers.mod", "57335-Newwworld.mod")]
    [InlineData("34-PlayableHivers.mod", "57772-Newwworld.mod")]
    [InlineData("35-PlayableHivers.mod", "57771-Newwworld.mod")]
    [InlineData("36-PlayableHivers.mod", "57770-Newwworld.mod")]
    [InlineData("38-PlayableHivers.mod", "42027-rebirth.mod")]
    [InlineData("39-PlayableHivers.mod", "42031-rebirth.mod")]
    [InlineData("40-PlayableHivers.mod", "18915-small_changes_otto.mod")]
    public void SavedHiverRecoverySilentlyMigratesLegacy011ClonedRaceIdsOntoBaseRaces(
        string legacyRaceId,
        string expectedBaseRaceId)
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("gamedata.base", CompatTestHarness.BuildVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        var appearance = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "app-1", Name = "app" };
        appearance.References["race"] = [new FcsReference(legacyRaceId, 100, 0, 0)];
        var gameState = new FcsRecord { RecordType = FcsRecordType.Character, StringId = "gs-1", Name = "Legacy Hiver" };
        var instance = new FcsInstance { Id = "inst-1" };
        var platoon = new SavePlatoon(new FcsRecord { Name = "Player" }, file: null);
        var saved = new SaveCharacter(platoon, instance)
        {
            GameState = gameState,
            RecordId = "12-PlayableHivers.mod",
            Appearance = appearance,
        };

        bool migrated = SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(saved, db);
        Assert.True(migrated);
        Assert.Equal(expectedBaseRaceId, saved.Appearance!.References["race"][0].TargetStringId);
        // Silent migration does not trigger the "removed mod" warning counter.
        Assert.Equal(0, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());
    }

    [Fact]
    public void EditLateDataPricesOnlyUnpricedHiveBuildingsAndStripsCrossGroupLeaksInAnyLoadOrder()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var unpricedHut = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "40599-Newwworld.mod", Name = "Hive Commune Hut" };
        var pricedThrone = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "62859-Newwworld.mod", Name = "Hive Queen Throne" };
        vanilla.Records.Add(unpricedHut);
        vanilla.Records.Add(pricedThrone);

        // Another mod loaded AFTER PlayableHivers prices the Throne at 42 and leaks Deadhive Worker into Western Hive.
        var thirdParty = new FcsFile { Author = "Other", Description = "Custom costs + Faces+ leak", NextId = 10 };
        var customThrone = new FcsRecord { RecordType = FcsRecordType.Building, StringId = "62859-Newwworld.mod", Name = "Hive Queen Throne", Flags = 1 };
        customThrone.Ints["build materials"] = 42;
        thirdParty.Records.Add(customThrone);

        var leakyWesternGroup = new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = CompatTestHarness.WesternHiveGroupId, Name = "Hive", Flags = 1 };
        leakyWesternGroup.References["races"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        thirdParty.Records.Add(leakyWesternGroup);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("ThirdParty.mod", thirdParty));

        var result = CompatTestHarness.RunDataPhase(db);
        Assert.Empty(result.Errors);

        Assert.Equal(16, db.Find("40599-Newwworld.mod")!.GetInt("build materials", 0));
        Assert.Equal(42, db.Find("62859-Newwworld.mod")!.GetInt("build materials", 0));
        Assert.DoesNotContain(
            db.Find(CompatTestHarness.WesternHiveGroupId)!.GetReferences("races"),
            r => r.TargetStringId == HiverRaceRegistry.VanillaDeadhiveWorkerId);
    }
}
