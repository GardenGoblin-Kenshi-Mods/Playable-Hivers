using System.Numerics;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Xunit;

namespace PlayableHivers.Tests;

/// <summary>Verifies the Fogmen Queen scenario start record, squad composition, Fog Islands position, and starting stats.</summary>
public sealed class FogmenQueenStartTests
{
    const string StartId = "67-PlayableHivers.mod";
    const string SquadId = "66-PlayableHivers.mod";
    const string StartQueenId = "64-PlayableHivers.mod";
    const string StartPraetorianId = "65-PlayableHivers.mod";
    const string WorkerDroneId = "22-PlayableHivers.mod";
    const string BirthQueenId = "17-PlayableHivers.mod";
    const string BirthPraetorianId = "23-PlayableHivers.mod";

    [Fact]
    public void FogmenQueenStartSpawnsExpectedSquadStatsAndFogIslandsPosition()
    {
        var modPath = ResolvePackagedModPath();
        if (modPath is null) return;

        var order = new LoadOrder();
        order.Entries.Add(new LoadOrderEntry("PlayableHivers.mod", modPath));
        var db = GameDatabase.Load(order);

        var startRecord = db.Find(StartId);
        Assert.NotNull(startRecord);
        var start = NewGameStart.From(startRecord);

        Assert.Equal("Deadhive Queen", start.Name);
        Assert.True(start.ForceStartPos);
        Assert.Equal(new Vector2(-71560f, -40153f), start.StartPosition);
        Assert.Equal(0, start.Money);
        Assert.Contains(start.Research, r => r.Id == ResearchGate.DefaultStartId);
        Assert.Contains(start.Research, r => r.Id == "47-PlayableHivers.mod");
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
        Assert.Equal(StartPraetorianId, plan.Members[1].RecordId);
        Assert.Equal(3, plan.Members.Count(m => m.RecordId == WorkerDroneId));

        var bodyFactory = new BodyFactory(db);

        var queenRecord = db.Find(StartQueenId)!;
        var queenRace = db.Find("41-PlayableHivers.mod")!;
        var (_, queenStats, _) = bodyFactory.Create(queenRace, queenRecord, worldSeed: 42, characterKey: 1);

        var praetorianRecord = db.Find(StartPraetorianId)!;
        var praetorianRace = db.Find("42031-rebirth.mod")!;
        var (_, praetorianStats, _) = bodyFactory.Create(praetorianRace, praetorianRecord, worldSeed: 42, characterKey: 2);

        var droneRecord = db.Find(WorkerDroneId)!;
        var droneRace = db.Find("42027-rebirth.mod")!;
        var (_, droneStats, _) = bodyFactory.Create(droneRace, droneRecord, worldSeed: 42, characterKey: 3);

        foreach (var stat in StatsInfo.RecordStats)
        {
            float queenValue = queenStats[stat];
            float praetorianValue = praetorianStats[stat];
            float droneValue = droneStats[stat];

            Assert.InRange(queenValue, 10f, 19.99f);
            Assert.InRange(praetorianValue, 30f, 39.99f);
            Assert.Equal(1f, droneValue);
        }

        // Birth templates must remain untouched at base stats (scaled only by each race's innate strength mult).
        var (_, birthQueenStats, _) = bodyFactory.Create(queenRace, db.Find(BirthQueenId)!, worldSeed: 42, characterKey: 4);
        var (_, birthPraetorianStats, _) = bodyFactory.Create(praetorianRace, db.Find(BirthPraetorianId)!, worldSeed: 42, characterKey: 5);
        Assert.Equal(queenRace.GetFloat("strength", 1f), birthQueenStats[StatsEnumerated.Strength], precision: 3);
        Assert.Equal(praetorianRace.GetFloat("strength", 1f), birthPraetorianStats[StatsEnumerated.Strength], precision: 3);
    }

    static string? ResolvePackagedModPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && dir is not null; depth++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "out", "PlayableHivers", "PlayableHivers.mod");
            if (File.Exists(candidate)) return candidate;
        }

        return null;
    }
}
