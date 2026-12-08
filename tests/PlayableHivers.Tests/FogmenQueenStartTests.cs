using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using PlayableHivers.Packaging;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>Verifies the Fogmen Queen scenario start record, squad composition, Fog Islands position, and starting stats.</summary>
public sealed class FogmenQueenStartTests
{
    const string StartId = "67-PlayableHivers.mod";
    const string SquadId = "66-PlayableHivers.mod";
    const string FogPrinceStartId = "81-PlayableHivers.mod";
    const string FogPrinceSquadId = "80-PlayableHivers.mod";
    const string PrinceCharId = "24-PlayableHivers.mod";
    const string StartQueenId = "64-PlayableHivers.mod";
    const string StartSoldierId = "65-PlayableHivers.mod";
    const string WorkerDroneId = "22-PlayableHivers.mod";
    const string BirthQueenId = "17-PlayableHivers.mod";
    const string BirthSoldierId = "23-PlayableHivers.mod";

    [Fact]
    public void FogmenQueenStartSpawnsExpectedSquadStatsAndFogIslandsPosition()
    {
        var db = LoadGeneratedModDatabase();

        var startRecord = db.Find(StartId);
        Assert.NotNull(startRecord);
        var start = NewGameStart.From(startRecord);

        Assert.Equal("Deadhive Queen", start.Name);
        Assert.Equal(
            "Deadhive Queen, Deadhive Soldier, and three Deadhive Workers starting in the Fog Islands. Is it lore-friendly? Not at all, but it's fun. With default mod settings, you start hostile to civilized Kenshi yet friendly with, and capable of recruiting, fellow Fogmen. Likewise you can feed your Queen the residents of Kenshi as she births a new hive to cover the continent.",
            start.Description);

        var exiledQueenRecord = db.Find("15-PlayableHivers.mod");
        Assert.NotNull(exiledQueenRecord);
        Assert.Equal(
            "Cast out from your brood with a single attendant drone and abandoned to the wastes. Build a new hive or perish.",
            NewGameStart.From(exiledQueenRecord).Description);
        Assert.True(start.ForceStartPos);
        Assert.Equal(new Vector2(-71560f, -40153f), start.StartPosition);
        Assert.Equal(0, start.Money);
        Assert.Empty(start.Research);
        Assert.Equal(
            ["42027-rebirth.mod", "42031-rebirth.mod", "18915-small_changes_otto.mod", "41-PlayableHivers.mod"],
            start.ForceRace.Select(r => r.Id).ToArray());
        Assert.Contains(start.Squad, s => s.Id == SquadId);

        var squadRecord = db.Find(SquadId);
        Assert.NotNull(squadRecord);
        var template = SquadTemplate.From(squadRecord);
        var plan = SquadFactory.Plan(db, template, multiplier: 3f, seed: 42, key: 1);

        Assert.Empty(plan.Problems);
        Assert.Equal(5, plan.Members.Count);
        Assert.Equal(StartQueenId, plan.Members[0].RecordId);
        Assert.Equal(SquadRole.Leader, plan.Members[0].Role);
        Assert.Equal(StartSoldierId, plan.Members[1].RecordId);
        Assert.Equal(3, plan.Members.Count(m => m.RecordId == WorkerDroneId));

        var bodyFactory = new BodyFactory(db);

        var queenRecord = db.Find(StartQueenId)!;
        var queenRace = db.Find("41-PlayableHivers.mod")!;
        var (_, queenStats, _) = bodyFactory.Create(queenRace, queenRecord, worldSeed: 42, characterKey: 1);

        var soldierRecord = db.Find(StartSoldierId)!;
        var soldierRace = db.Find("42031-rebirth.mod")!;
        var (_, soldierStats, _) = bodyFactory.Create(soldierRace, soldierRecord, worldSeed: 42, characterKey: 2);

        var droneRecord = db.Find(WorkerDroneId)!;
        var droneRace = db.Find("42027-rebirth.mod")!;
        var (_, droneStats, _) = bodyFactory.Create(droneRace, droneRecord, worldSeed: 42, characterKey: 3);

        foreach (var stat in StatsInfo.RecordStats)
        {
            float queenValue = queenStats[stat];
            float soldierValue = soldierStats[stat];
            float droneValue = droneStats[stat];

            Assert.InRange(queenValue, 10f, 19.99f);
            Assert.InRange(soldierValue, 30f, 39.99f);
            Assert.Equal(1f, droneValue);
        }

        // Birth templates must remain untouched at base stats (scaled only by each race's innate strength mult).
        var (_, birthQueenStats, _) = bodyFactory.Create(queenRace, db.Find(BirthQueenId)!, worldSeed: 42, characterKey: 4);
        var (_, birthSoldierStats, _) = bodyFactory.Create(soldierRace, db.Find(BirthSoldierId)!, worldSeed: 42, characterKey: 5);
        Assert.Equal(queenRace.GetFloat("strength", 1f), birthQueenStats[StatsEnumerated.Strength], precision: 3);
        Assert.Equal(soldierRace.GetFloat("strength", 1f), birthSoldierStats[StatsEnumerated.Strength], precision: 3);
    }

    [Fact]
    public void FogPrinceStartSpawnsPrinceAndThreeWorkersInFogIslands()
    {
        var db = LoadGeneratedModDatabase();

        var startRecord = db.Find(FogPrinceStartId);
        Assert.NotNull(startRecord);
        var start = NewGameStart.From(startRecord);

        Assert.Equal("Fog Prince", start.Name);
        Assert.Equal("A Deadhive Prince and three Deadhive Workers starting in the Fog Islands.", start.Description);
        Assert.True(start.ForceStartPos);
        Assert.Equal(new Vector2(-71560f, -40153f), start.StartPosition);
        Assert.Equal(0, start.Money);
        Assert.Empty(start.Research);
        Assert.Equal(
            ["42027-rebirth.mod", "42031-rebirth.mod", "18915-small_changes_otto.mod", "41-PlayableHivers.mod"],
            start.ForceRace.Select(r => r.Id).ToArray());
        Assert.Contains(start.Squad, s => s.Id == FogPrinceSquadId);

        var squadRecord = db.Find(FogPrinceSquadId);
        Assert.NotNull(squadRecord);
        var template = SquadTemplate.From(squadRecord);
        var plan = SquadFactory.Plan(db, template, multiplier: 3f, seed: 42, key: 1);

        Assert.Empty(plan.Problems);
        Assert.Equal(4, plan.Members.Count);
        Assert.Equal(PrinceCharId, plan.Members[0].RecordId);
        Assert.Equal(SquadRole.Leader, plan.Members[0].Role);
        Assert.Equal(3, plan.Members.Count(m => m.RecordId == WorkerDroneId));
    }

    [Fact]
    public void HiveBuildingsResearchIncludesOnlyCommuneHutAndQueenThrone()
    {
        var db = LoadGeneratedModDatabase();

        var tech = db.Find("47-PlayableHivers.mod");
        Assert.NotNull(tech);
        Assert.Equal(
            "Organic hive dwellings and fittings: commune hut and queen throne.",
            tech.GetString("description"));

        var enabledBuildings = tech.GetReferences("enable buildings")
            .Select(r => r.TargetStringId)
            .ToArray();
        Assert.Equal(
            [
                "40599-Newwworld.mod",
                "62859-Newwworld.mod",
            ],
            enabledBuildings);
        Assert.DoesNotContain("96344-Dialogue.mod", enabledBuildings);
        Assert.DoesNotContain("40615-Newwworld.mod", enabledBuildings);
        Assert.DoesNotContain("40618-Newwworld.mod", enabledBuildings);
        Assert.DoesNotContain("40619-Newwworld.mod", enabledBuildings);

        Assert.Null(db.Find("96344-Dialogue.mod"));
        Assert.Null(db.Find("40615-Newwworld.mod"));
        Assert.Null(db.Find("40618-Newwworld.mod"));
        Assert.Null(db.Find("40619-Newwworld.mod"));
        // 40599 & 62859 are no longer statically overridden in PlayableHivers.mod so third-party
        // building mods keep their own costs/materials; BuildingModsCompat prices unpriced bases in EditLateData.
        Assert.Null(db.Find("40599-Newwworld.mod"));
        Assert.Null(db.Find("62859-Newwworld.mod"));
    }

    static GameDatabase LoadGeneratedModDatabase()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"ph-start-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            string modPath = Path.Combine(tempDir, "PlayableHivers.mod");
            FcsWriter.WriteFile(PlayableHiversModBuilder.Build(), modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("PlayableHivers.mod", modPath));
            return GameDatabase.Load(order);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
        }
    }
}
