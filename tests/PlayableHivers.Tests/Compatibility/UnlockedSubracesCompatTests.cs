using System.Numerics;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

[Collection("HarmonyTests")]
public sealed class UnlockedSubracesCompatTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnlockedSubracesIgnoresDuplicatesAppliesAdditiveHumanTeethAndDefaultsToOrganicQueenAcrossBothLoadOrders(bool usBeforePh)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var us = CompatTestHarness.BuildUnlockedSubracesMod();

        var db = usBeforePh
            ? harness.Load(("vanilla.mod", vanilla), ("UnlockedSubraces.mod", us), ("PlayableHivers.mod", ph))
            : harness.Load(("vanilla.mod", vanilla), ("PlayableHivers.mod", ph), ("UnlockedSubraces.mod", us));

        // Defaults: base PH raw foods (including Human Teeth) = On, conflicting Robotic Queen = Off.
        var run = CompatTestHarness.RunDataPhase(
            db,
            allowRawMeatDiet: true,
            unlockedSubracesRoboticQueen: false);
        Assert.Empty(run.Errors);
        Assert.True(UnlockedSubraces.IsPresent(db));

        // Additive Human Teeth propagated ONLY onto PH playable Southern & Deadhive Workers/Soldiers.
        foreach (string id in new[]
        {
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
        })
        {
            var food = db.Find(id)!.GetReferences("special food").Select(r => r.TargetStringId).ToList();
            Assert.Contains(CompatTestHarness.HumanTeethId, food);
            Assert.Contains(CompatTestHarness.RawMeatId, food);
            Assert.Contains(CompatTestHarness.FoulRawMeatId, food);
        }

        // Default PH Queens are robotic hunger-enabled (is robot = true, hunger rate = 3.0), ignoring US's zero-hunger robotic Queen override.
        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var queen = db.Find(queenId)!;
            Assert.True(queen.GetBool("is robot", false));
            Assert.Equal(3.0f, queen.GetFloat("hunger rate", 0f), precision: 2);
        }

        // Visibility filter hides US competing Queen (1535114) and Dead Hive group (1535111), preserves Skeleton MkII.
        var settings = new HiveSettings { PlayableQueens = true, UnlockedSubracesAvailable = true };
        using (var patches = new HarmonyTestScope("ph-us-test"))
        {
            HiveCreationAndStartsRuntime.Bind(new SettingsBridge(settings));
            patches.Patch(
                PlayableQueensRaceFilterPatch.TargetMethod(),
                postfix: new HarmonyMethod(typeof(PlayableQueensRaceFilterPatch), "Postfix"));

            var groups = PlayableRaces.Of(db);
            var groupIds = groups.Select(g => g.Group.StringId).ToHashSet(StringComparer.Ordinal);
            var raceIds = groups.SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);

            Assert.DoesNotContain(UnlockedSubraces.DeadhiveGroupId, groupIds);
            Assert.DoesNotContain(UnlockedSubraces.CompetingQueenId, raceIds);
            Assert.Contains(HiverRaceRegistry.WesternQueenId, raceIds);
            Assert.Contains("1535112-UnlockRaces.mod", groupIds);
            Assert.Contains(CompatTestHarness.VanillaSkeletonMk2Id, raceIds);
        }

        // Idempotent second run.
        var secondRun = CompatTestHarness.RunDataPhase(
            db,
            allowRawMeatDiet: true,
            unlockedSubracesRoboticQueen: false);
        Assert.Empty(secondRun.Errors);
    }

    [Fact]
    public void UnlockedSubracesTogglesControlHumanTeethOptOutAndRoboticQueenOptIn()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("UnlockedSubraces.mod", CompatTestHarness.BuildUnlockedSubracesMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));

        // Opt-out of raw foods (including Human Teeth) via base PH per-Hive settings, opt-in to Unlocked Subraces robotic Queen.
        var userSettings = new Dictionary<string, bool>
        {
            [nameof(HiveSettings.SouthernConsumeRawFoods)] = false,
            [nameof(HiveSettings.DeadhiveConsumeRawFoods)] = false,
        };
        var run = CompatTestHarness.RunDataPhase(
            db,
            allowRawMeatDiet: true,
            unlockedSubracesRoboticQueen: true,
            userSettings: userSettings);
        Assert.Empty(run.Errors);

        // Off leaves FCS special food untouched according to load order (Unlocked Subraces' Worker/Soldier
        // Human Teeth FCS edits remain intact, while Playable Hivers does not add Human Teeth to Princes/Queens).
        foreach (string id in new[]
        {
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
        })
        {
            var food = db.Find(id)!.GetReferences("special food").Select(r => r.TargetStringId).ToList();
            Assert.Contains(CompatTestHarness.HumanTeethId, food);
        }

        foreach (string untouchedId in new[]
        {
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var food = db.Find(untouchedId)!.GetReferences("special food").Select(r => r.TargetStringId).ToList();
            Assert.DoesNotContain(CompatTestHarness.HumanTeethId, food);
        }

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var queen = db.Find(queenId)!;
            Assert.True(queen.GetBool("is robot", false));
            Assert.Equal(0f, queen.GetFloat("hunger rate", -1f), precision: 2);
            Assert.Equal(50, queen.GetInt("speed min skill", 0));
            Assert.Equal(100, queen.GetInt("speed max skill", 0));
        }
    }

    [Fact]
    public void WorldReadyNormalizesSavedUnlockedSubracesQueenToPlayableWesternQueen()
    {
        using var harness = new CompatTestHarness();
        var db = harness.Load(
            ("vanilla.mod", CompatTestHarness.BuildVanillaBase()),
            ("UnlockedSubraces.mod", CompatTestHarness.BuildUnlockedSubracesMod()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()));
        CompatTestHarness.RunDataPhase(db);

        var popData = PopulationData.Create(db, []);
        var normalizer = new HiverCompatNormalizationSystem(popData, _ => { });
        using var testWorld = new MeitouTestWorld(modSystems: [normalizer]);

        var savedUsQueen = testWorld.SpawnPlayer(
            "US Queen",
            Vector3.Zero,
            race: new RaceData { StringId = UnlockedSubraces.CompetingQueenId, Name = "Hive Queen", IsRobot = true });
        savedUsQueen.Cold.Medical!.Hunger = 0f;

        normalizer.Ready(testWorld.World, fromSave: true);

        Assert.Equal(HiverRaceRegistry.WesternQueenId, savedUsQueen.Cold.Race?.StringId);
        Assert.True(savedUsQueen.Cold.Race!.IsRobot);
        Assert.Equal(3.0f, savedUsQueen.Cold.Race.HungerRate, precision: 2);
        Assert.Equal(2.5f, savedUsQueen.Cold.Medical.Hunger, precision: 2);
        Assert.True(savedUsQueen.Cold.LookEdited);
    }
}
