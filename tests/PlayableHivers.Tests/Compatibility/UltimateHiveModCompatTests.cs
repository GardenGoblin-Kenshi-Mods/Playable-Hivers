using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD tests for <c>Ultimate Hive Mod</c> (<c>Ultimate Hive Mod.mod</c>, Workshop <c>3178825357</c>)
/// propagation across weather immunities, Hive Queen regeneration/physiology, Hive stat rebalance,
/// slot unlocks, Queen natural armour, and opt-out restoration of external Hive baselines.
/// </summary>
[Collection("HarmonyTests")]
public sealed class UltimateHiveModCompatTests
{
    const string HiverExoskeletonId = "1532525-Hiver Shell Experiment.mod";
    const string HiverShellId = "1532526-Hiver Shell Experiment.mod";

    [Fact]
    public void UhmWeatherQueenRegenStatsSlotsAndNaturalArmourPropagateWhenEnabled()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildRichVanillaBase()));
        var db = harness.Load(
            ("gamedata.base", BuildRichVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", BuildHivesExpandedMod()),
            ("Pearl Hive.mod", BuildPearlMod()),
            ("Radiant Ancient Hive.mod", BuildPrimordialMod()),
            ("Dark Hive.mod", BuildDarkMod()),
            ("Ultimate Hive Mod.mod", BuildUhmMod()));

        CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);

        // 1. Per-Hive Weather Immunities (wholesale including Western, Southern, Queens, Praetorians & External Hives)
        Assert.True(RaceData.From(db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!, db).ImmuneTo(WeatherAffecting.Gas));
        Assert.True(RaceData.From(db.Find(HiverRaceRegistry.SouthernWorkerId)!, db).ImmuneTo(WeatherAffecting.Burning));
        Assert.True(RaceData.From(db.Find(HiverRaceRegistry.SouthernSoldierId)!, db).ImmuneTo(WeatherAffecting.Burning));
        Assert.True(RaceData.From(db.Find(HiverRaceRegistry.SouthernPrinceId)!, db).ImmuneTo(WeatherAffecting.Burning));
        Assert.True(RaceData.From(db.Find(HiverRaceRegistry.SouthernPraetorianId)!, db).ImmuneTo(WeatherAffecting.Burning));
        Assert.True(RaceData.From(db.Find(HiverRaceRegistry.WesternPraetorianId)!, db).ImmuneTo(WeatherAffecting.Gas));

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var qData = RaceData.From(db.Find(queenId)!, db);
            Assert.True(qData.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(qData.ImmuneTo(WeatherAffecting.Gas));
            Assert.True(qData.ImmuneTo(WeatherAffecting.Burning));
            Assert.True(qData.ImmuneTo(WeatherAffecting.DustStorm));
        }

        Assert.True(RaceData.From(db.Find("5007275-Dark Hive.mod")!, db).ImmuneTo(WeatherAffecting.DustStorm));
        Assert.True(RaceData.From(db.Find("5007304-Radiant Ancient Hive.mod")!, db).ImmuneTo(WeatherAffecting.Gas));
        Assert.True(RaceData.From(db.Find("5007304-Radiant Ancient Hive.mod")!, db).ImmuneTo(WeatherAffecting.Burning));

        // 2. Hive Queen Regeneration, Stats & Natural Armour
        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var q = db.Find(queenId)!;
            Assert.True(q.GetBool("self healing"));
            Assert.Equal(100f, q.GetFloat("max blood"));
            Assert.Equal(100f, q.GetFloat("min blood"));
            Assert.Equal(1.0f, q.GetFloat("strength"));
            Assert.Equal(1.2f, q.GetFloat("vision range mult"));
            Assert.False(q.GetBool("no shirts", true));
            Assert.Contains(q.GetReferences("natural armour"), r => r.TargetStringId == HiverExoskeletonId);
            Assert.Contains(q.GetReferences("natural armour"), r => r.TargetStringId == HiverShellId);
            var qData = RaceData.From(q, db);
            Assert.Contains(qData.Anatomy, a => a.Part.StringId == "32-gamedata.quack" && a.BaseHp == 100f);
            Assert.Contains(qData.Anatomy, a => a.Part.StringId == "101-gamedata.quack" && a.BaseHp == 100f);
        }

        // 3. Western, Southern & Deadhive Stat Rebalance
        var westWorker = db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!;
        Assert.Equal(1.6f, westWorker.GetFloat("heal rate"));

        var southSoldier = db.Find(HiverRaceRegistry.SouthernSoldierId)!;
        Assert.Equal(2.5f, southSoldier.GetFloat("heal rate"));
        Assert.Equal(0.4f, southSoldier.GetFloat("bleed rate"));
        Assert.Equal(65f, southSoldier.GetFloat("max blood"));
        Assert.Equal(12203624, southSoldier.GetInt("blood colour"));

        var deadWorker = db.Find(HiverRaceRegistry.DeadhiveWorkerId)!;
        Assert.Equal(0.4f, deadWorker.GetFloat("hunger rate"));
        Assert.Equal(1.2f, deadWorker.GetFloat("heal rate"));
        Assert.Equal(150, deadWorker.GetInt("speed max skill"));

        var deadSoldierData = RaceData.From(db.Find(HiverRaceRegistry.DeadhiveSoldierId)!, db);
        Assert.Contains(deadSoldierData.Anatomy, a => a.Part.StringId == "32-gamedata.quack" && a.BaseHp == 150f);

        // 4. Equipment policy: UHM provides Hiver Shell -> Soldiers/Praetorians have no hats = false so they can wear Hiver Shell;
        //    all non-Queens have no shirts = false; Queens mirror 57335's no shirts = false.
        Assert.False(db.Find(HiverRaceRegistry.SouthernSoldierId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveSoldierId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!.GetBool("no shirts", true));
        Assert.False(db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetBool("no shirts", true));
    }

    [Fact]
    public void UhmTogglesWhenTurnedOffRestoreVanillaAndExternalSourceBaselines()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildRichVanillaBase()));
        var db = harness.Load(
            ("gamedata.base", BuildRichVanillaBase()),
            ("PlayableHivers.mod", CompatTestHarness.BuildPlayableHiversStub()),
            ("Hiver_Expansion.mod", BuildHivesExpandedMod()),
            ("Pearl Hive.mod", BuildPearlMod()),
            ("Radiant Ancient Hive.mod", BuildPrimordialMod()),
            ("Dark Hive.mod", BuildDarkMod()),
            ("Ultimate Hive Mod.mod", BuildUhmMod()));

        var settings = new Dictionary<string, bool>
        {
            ["UseUhmWeatherImmunities"] = false,
            ["UseUhmHiveRebalance"] = false,
            ["ApplyHiverQueenNaturalArmour"] = false,
            ["UseUhmPraetorianHealth"] = false,
        };

        CompatTestHarness.RunDataPhase(db, useUhmPraetorianHealth: false, userSettings: settings, cleanBase: cleanBase);

        // All vanilla Hives (including Western!) cleanly revert to BaseGameData when toggles are Off.
        var westWorkerData = RaceData.From(db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!, db);
        Assert.False(westWorkerData.ImmuneTo(WeatherAffecting.Gas));
        Assert.Equal(1.0f, westWorkerData.HealRate);

        var southWorkerData = RaceData.From(db.Find(HiverRaceRegistry.SouthernWorkerId)!, db);
        Assert.False(southWorkerData.ImmuneTo(WeatherAffecting.Burning));
        Assert.Equal(1.0f, southWorkerData.HealRate);

        var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
        Assert.False(westQueen.GetBool("self healing"));
        Assert.Equal(50f, westQueen.GetFloat("max blood"));
        Assert.Empty(westQueen.GetReferences("natural armour"));
        Assert.False(RaceData.From(westQueen, db).ImmuneTo(WeatherAffecting.Gas));

        // Praetorians keep no hats = false while Hiver Shell is loaded and revert non-UHM weather.
        var westPrae = db.Find(HiverRaceRegistry.WesternPraetorianId)!;
        Assert.False(westPrae.GetBool("no hats", true));
        Assert.False(RaceData.From(westPrae, db).ImmuneTo(WeatherAffecting.Gas));

        // External Hive records restore their own source-mod baselines cleanly!
        var darkPrae = db.Find("5007285-Dark Hive.mod")!;
        Assert.True(darkPrae.GetBool("self healing"), "Dark Praetorian should restore self healing = true when UHM rebalance is Off");
        Assert.False(RaceData.From(darkPrae, db).ImmuneTo(WeatherAffecting.DustStorm));

        var pearlWorker = db.Find("5007282-Pearl Hive.mod")!;
        Assert.Equal(4.0f, pearlWorker.GetFloat("heal rate"));
        Assert.Equal(0.15f, pearlWorker.GetFloat("bleed rate"));
        Assert.True(RaceData.From(pearlWorker, db).ImmuneTo(WeatherAffecting.DustStorm), "Pearl's own native DustStorm immunity must survive UHM opt-out");

        var primWorker = db.Find("5007304-Radiant Ancient Hive.mod")!;
        Assert.Equal(1.0f, primWorker.GetFloat("heal rate"));
        Assert.False(RaceData.From(primWorker, db).ImmuneTo(WeatherAffecting.Gas));
        Assert.False(RaceData.From(primWorker, db).ImmuneTo(WeatherAffecting.Burning));

        var primQueen = db.Find("5011714-Radiant Ancient Hive.mod")!;
        Assert.False(primQueen.GetBool("self healing"));
        Assert.Equal(50f, primQueen.GetFloat("max blood"));
    }

    static FcsFile BuildRichVanillaBase()
    {
        var mod = CompatTestHarness.BuildVanillaBase();
        foreach (string partId in new[]
        {
            "32-gamedata.quack", "101-gamedata.quack", "100-gamedata.quack",
            "28-gamedata.quack", "29-gamedata.quack", "30-gamedata.quack", "31-gamedata.quack",
        })
        {
            mod.Records.Add(new FcsRecord { StringId = partId, RecordType = FcsRecordType.LocationalDamage, Name = partId });
        }

        foreach (var rec in mod.Records.Where(r => r.RecordType == FcsRecordType.Race))
        {
            rec.Floats["heal rate"] = 1.0f;
            rec.Floats["bleed rate"] = 0.2f;
            rec.Floats["min blood"] = 50f;
            rec.Floats["max blood"] = 50f;
            rec.Floats["strength"] = 0.8f;
            rec.Floats["dexterity"] = 1.0f;
            rec.Floats["vision range mult"] = 1.0f;
            rec.Floats["combat move speed mult"] = 1.0f;
            rec.Ints["speed min skill"] = 70;
            rec.Ints["speed max skill"] = 130;
            rec.Ints["blood colour"] = 8388608;
            rec.References["combat anatomy"] =
            [
                new FcsReference("32-gamedata.quack", 80, 75, 0),
                new FcsReference("101-gamedata.quack", 140, 75, 0),
                new FcsReference("100-gamedata.quack", 60, 75, 0),
                new FcsReference("28-gamedata.quack", 80, 75, 0),
                new FcsReference("29-gamedata.quack", 40, 75, 0),
                new FcsReference("30-gamedata.quack", 80, 75, 0),
                new FcsReference("31-gamedata.quack", 80, 75, 0),
            ];
        }

        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaSouthernSoldierId).Bools["no hats"] = true;
        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveSoldierId).Bools["no hats"] = true;
        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveWorkerId).Bools["no shirts"] = true;
        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveSoldierId).Bools["no shirts"] = true;
        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhivePrinceId).Bools["no shirts"] = true;
        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveWorkerId).Floats["hunger rate"] = 1.0f;
        mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaHiveQueenId).Bools["no shirts"] = true;
        return mod;
    }

    static FcsFile BuildHivesExpandedMod()
    {
        var mod = new FcsFile { Author = "HE", Description = "Hiver_Expansion", NextId = 1535300 };
        foreach (var (id, name, headHp) in new[]
        {
            (HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", 600),
            (HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South Hive", 600),
            (HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian ", 400),
        })
        {
            var p = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            p.Bools["no hats"] = true;
            p.Bools["no shirts"] = true;
            p.Floats["heal rate"] = 1.0f;
            p.Floats["strength"] = 1.1f;
            p.Floats["hunger rate"] = 3.0f;
            p.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
            p.Filenames["male mesh"] = "prae.mesh";
            p.Filenames["editor limits"] = "prae.xml";
            p.References["combat anatomy"] =
            [
                new FcsReference("32-gamedata.quack", 80, headHp, 0),
                new FcsReference("101-gamedata.quack", 140, 400, 0),
                new FcsReference("100-gamedata.quack", 60, 350, 0),
                new FcsReference("28-gamedata.quack", 80, 200, 0),
                new FcsReference("29-gamedata.quack", 40, 200, 0),
                new FcsReference("30-gamedata.quack", 80, 350, 0),
                new FcsReference("31-gamedata.quack", 80, 350, 0),
            ];
            mod.Records.Add(p);
        }

        return mod;
    }

    static FcsFile BuildPearlMod()
    {
        var mod = new FcsFile { Author = "Pearl", Description = "Pearl Hive", NextId = 5008000 };
        var group = new FcsRecord { StringId = "5007288-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        foreach (var (id, name, heal) in new[]
        {
            ("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone", 4.0f),
            ("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone", 5.0f),
            ("5007287-Pearl Hive.mod", "Pearl Hive Prince", 5.0f),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Floats["heal rate"] = heal;
            r.Floats["bleed rate"] = 0.15f;
            r.Floats["hunger rate"] = 0.6f;
            r.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
            r.Ints["weather immunity1"] = (int)WeatherAffecting.DustStorm;
            r.Filenames["male mesh"] = "stick.mesh";
            r.Filenames["editor limits"] = "limits.xml";
            r.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 110, 0)];
            mod.Records.Add(r);
            group.References.TryAdd("races", []);
            group.References["races"].Add(new FcsReference(id, 0, 0, 0));
        }

        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildPrimordialMod()
    {
        var mod = new FcsFile { Author = "Radiant", Description = "Primordial Hive", NextId = 5012000 };
        var group = new FcsRecord { StringId = "5007296-Radiant Ancient Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Primordial Hive" };
        foreach (var (id, name, hunger) in new[]
        {
            ("5007304-Radiant Ancient Hive.mod", "Primordial Hive Worker Drone", 0.5f),
            ("5007301-Radiant Ancient Hive.mod", "Primordial Hive Soldier Drone", 0.5f),
            ("5007305-Radiant Ancient Hive.mod", "Primordial Hive Prince", 0.5f),
            ("5011714-Radiant Ancient Hive.mod", "Primordial Hive Queen", 2.0f),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Bools["self healing"] = false;
            r.Floats["heal rate"] = 1.0f;
            r.Floats["hunger rate"] = hunger;
            r.Floats["min blood"] = 50f;
            r.Floats["max blood"] = 50f;
            r.Floats["swim speed mult"] = 3.0f;
            r.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
            r.Filenames["male mesh"] = "stick.mesh";
            r.Filenames["editor limits"] = "limits.xml";
            r.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 100, 0)];
            mod.Records.Add(r);
            group.References.TryAdd("races", []);
            group.References["races"].Add(new FcsReference(id, 0, 0, 0));
        }

        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildDarkMod()
    {
        var mod = new FcsFile { Author = "Dark", Description = "Dark Hive", NextId = 5008000 };
        var group = new FcsRecord { StringId = "5007277-Dark Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        foreach (var (id, name, selfHeal, headHp) in new[]
        {
            ("5007275-Dark Hive.mod", "Dark Hive Worker Drone", false, 100),
            ("5007284-Dark Hive.mod", "Dark Hive Soldier Drone", false, 125),
            ("5007271-Dark Hive.mod", "Dark Hive Prince", false, 100),
            ("5007287-Dark Hive.mod", "Dark Hive DQuen", true, 175),
            ("5007285-Dark Hive.mod", "Dark Hive Praetorian", true, 500),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Bools["self healing"] = selfHeal;
            r.Floats["heal rate"] = 1.0f;
            r.Floats["hunger rate"] = 0.8f;
            r.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
            r.Filenames["male mesh"] = "stick.mesh";
            r.Filenames["editor limits"] = "limits.xml";
            r.References["combat anatomy"] =
            [
                new FcsReference("32-gamedata.quack", 80, headHp, 0),
                new FcsReference("101-gamedata.quack", 140, 400, 0),
                new FcsReference("100-gamedata.quack", 60, 350, 0),
                new FcsReference("28-gamedata.quack", 80, 300, 0),
                new FcsReference("29-gamedata.quack", 40, 300, 0),
                new FcsReference("30-gamedata.quack", 80, 200, 0),
                new FcsReference("31-gamedata.quack", 80, 200, 0),
            ];
            mod.Records.Add(r);
            group.References.TryAdd("races", []);
            group.References["races"].Add(new FcsReference(id, 0, 0, 0));
        }

        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildUhmMod()
    {
        var mod = new FcsFile { Author = "UHM", Description = "Ultimate Hive Mod", NextId = 800 };
        var exo = new FcsRecord { StringId = HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton" };
        exo.Ints["slot"] = 8;
        mod.Records.Add(exo);
        var shell = new FcsRecord { StringId = HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = 3;
        mod.Records.Add(shell);

        // UHM Hive Queen
        var q = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        q.Bools["no shirts"] = false;
        q.Bools["self healing"] = true;
        q.Floats["max blood"] = 100f;
        q.Floats["min blood"] = 100f;
        q.Floats["strength"] = 1.0f;
        q.Floats["vision range mult"] = 1.2f;
        q.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        q.Ints["weather immunity2"] = (int)WeatherAffecting.Burning;
        q.Ints["weather immunity3"] = (int)WeatherAffecting.DustStorm;
        q.References["combat anatomy"] =
        [
            new FcsReference("32-gamedata.quack", 80, 100, 0),
            new FcsReference("101-gamedata.quack", 140, 100, 0),
            new FcsReference("100-gamedata.quack", 60, 100, 0),
        ];
        q.References["natural armour"] =
        [
            new FcsReference(HiverExoskeletonId, 0, 0, 0),
            new FcsReference(HiverShellId, 0, 0, 0),
        ];
        mod.Records.Add(q);

        // UHM Western Hive edit (to verify wholesale Western coverage + BaseGameData opt-out reversal)
        var westWorker = new FcsRecord { StringId = HiveLineageRegistry.VanillaHiveWorkerId, RecordType = FcsRecordType.Race, Name = "Hive Worker Drone", Flags = 1 };
        westWorker.Floats["heal rate"] = 1.6f;
        westWorker.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        mod.Records.Add(westWorker);

        // UHM Southern Hive edits
        foreach (var (id, heal, blood, noHats) in new[]
        {
            (HiverRaceRegistry.VanillaSouthernWorkerId, 1.8f, 50f, false),
            (HiverRaceRegistry.VanillaSouthernSoldierId, 2.5f, 65f, true),
            (HiverRaceRegistry.VanillaSouthernPrinceId, 2.0f, 50f, false),
        })
        {
            var s = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = "South", Flags = 1 };
            s.Floats["heal rate"] = heal;
            s.Floats["bleed rate"] = 0.4f;
            s.Floats["max blood"] = blood;
            s.Floats["min blood"] = blood;
            s.Ints["blood colour"] = 12203624;
            s.Ints["weather immunity1"] = (int)WeatherAffecting.Burning;
            if (noHats)
                s.Bools["no hats"] = false;
            s.References["combat anatomy"] = [new FcsReference("101-gamedata.quack", 120, 75, 0)];
            mod.Records.Add(s);
        }

        // UHM Deadhive edits
        foreach (var (id, hunger, heal, maxSpd, headHp, noHats) in new[]
        {
            (HiverRaceRegistry.VanillaDeadhiveWorkerId, 0.4f, 1.2f, 150, 75, false),
            (HiverRaceRegistry.VanillaDeadhiveSoldierId, 0.5f, 2.0f, 140, 150, true),
            (HiverRaceRegistry.VanillaDeadhivePrinceId, 0.4f, 1.5f, 150, 75, false),
        })
        {
            var d = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = "Dead", Flags = 1 };
            d.Bools["no shirts"] = false;
            if (noHats)
                d.Bools["no hats"] = false;
            d.Floats["hunger rate"] = hunger;
            d.Floats["heal rate"] = heal;
            d.Floats["bleed rate"] = 0.3f;
            d.Ints["speed max skill"] = maxSpd;
            d.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, headHp, 0), new FcsReference("101-gamedata.quack", 120, 75, 0)];
            mod.Records.Add(d);
        }

        // UHM Praetorians
        var westPrae = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedWesternPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian", Flags = 1 };
        westPrae.Bools["no hats"] = false;
        westPrae.Bools["no shirts"] = false;
        westPrae.Floats["heal rate"] = 2.0f;
        westPrae.Floats["strength"] = 1.25f;
        westPrae.Floats["hunger rate"] = 2.5f;
        westPrae.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        westPrae.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 300, 0)];
        mod.Records.Add(westPrae);

        var southPrae = new FcsRecord { StringId = HiverRaceRegistry.HivesExpandedSouthernPraetorianId, RecordType = FcsRecordType.Race, Name = "Hive Praetorian South Hive", Flags = 1 };
        southPrae.Bools["no hats"] = false;
        southPrae.Bools["no shirts"] = false;
        southPrae.Ints["weather immunity1"] = (int)WeatherAffecting.Burning;
        southPrae.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 300, 0)];
        mod.Records.Add(southPrae);

        // UHM cross-mod edits to Dark, Pearl, Primordial
        var uhmDarkWorker = new FcsRecord { StringId = "5007275-Dark Hive.mod", RecordType = FcsRecordType.Race, Name = "Dark Hive Worker Drone", Flags = 1 };
        uhmDarkWorker.Ints["weather immunity1"] = (int)WeatherAffecting.DustStorm;
        mod.Records.Add(uhmDarkWorker);

        var uhmDarkPrae = new FcsRecord { StringId = "5007285-Dark Hive.mod", RecordType = FcsRecordType.Race, Name = "Dark Hive Praetorian", Flags = 1 };
        uhmDarkPrae.Bools["self healing"] = false;
        uhmDarkPrae.Bools["no hats"] = false;
        uhmDarkPrae.Bools["no shirts"] = false;
        uhmDarkPrae.Ints["weather immunity1"] = (int)WeatherAffecting.DustStorm;
        uhmDarkPrae.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 350, 0)];
        mod.Records.Add(uhmDarkPrae);

        var uhmPearlWorker = new FcsRecord { StringId = "5007282-Pearl Hive.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Worker Drone", Flags = 1 };
        uhmPearlWorker.Floats["heal rate"] = 2.0f;
        uhmPearlWorker.Floats["bleed rate"] = 0.3f;
        mod.Records.Add(uhmPearlWorker);

        var uhmPrimWorker = new FcsRecord { StringId = "5007304-Radiant Ancient Hive.mod", RecordType = FcsRecordType.Race, Name = "Primordial Hive Worker Drone", Flags = 1 };
        uhmPrimWorker.Floats["heal rate"] = 2.0f;
        uhmPrimWorker.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        uhmPrimWorker.Ints["weather immunity2"] = (int)WeatherAffecting.Burning;
        mod.Records.Add(uhmPrimWorker);

        var uhmPrimQueen = new FcsRecord { StringId = "5011714-Radiant Ancient Hive.mod", RecordType = FcsRecordType.Race, Name = "Primordial Hive Queen", Flags = 1 };
        uhmPrimQueen.Bools["self healing"] = true;
        uhmPrimQueen.Floats["heal rate"] = 3.0f;
        uhmPrimQueen.Floats["max blood"] = 100f;
        uhmPrimQueen.Floats["min blood"] = 100f;
        uhmPrimQueen.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        uhmPrimQueen.Ints["weather immunity2"] = (int)WeatherAffecting.Burning;
        mod.Records.Add(uhmPrimQueen);

        return mod;
    }

    [Fact]
    public void UseUhmWeatherImmunitiesOffPreservesUweWesternSoldierGasImmunity()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var uhm = BuildUhmMod();

        // Real UWE grants Gas immunity to Hive Soldier Drone (18961-gamedata.base).
        var uwe = new FcsFile { Author = "UWE", Description = "Universal Wasteland Expansion", NextId = 5090000 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        var uweWestSoldier = new FcsRecord
        {
            StringId = HiveLineageRegistry.VanillaHiveSoldierId,
            RecordType = FcsRecordType.Race,
            Name = "Hive Soldier Drone",
            Flags = 1,
        };
        uweWestSoldier.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        uwe.Records.Add(uweWestSoldier);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("Universal Wasteland Expansion.mod", uwe),
            ("Ultimate Hive Mod.mod", uhm),
            ("PlayableHivers.mod", ph));
        var baseDb = harness.Load(("gamedata.base", vanilla));

        CompatTestHarness.RunDataPhase(
            db,
            cleanBase: baseDb,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUweGasImmunity)] = true,
                [nameof(HiveSettings.UseUhmWeatherImmunities)] = false,
            });

        // UHM's Western Worker Gas immunity is reverted, while UWE's active Western Soldier Gas immunity stays intact.
        Assert.False(RaceData.From(db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!, db).ImmuneTo(WeatherAffecting.Gas));
        Assert.True(RaceData.From(db.Find(HiveLineageRegistry.VanillaHiveSoldierId)!, db).ImmuneTo(WeatherAffecting.Gas));
    }
}
