using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Red-Green TDD tests for <c>Universal Wasteland Expansion</c> (<c>Universal Wasteland Expansion.mod</c>,
/// Workshop <c>2142406806</c>) race mechanic propagation, per-mechanic toggles, optional external Hive
/// extension (<c>ExtendUweMechanicsToExternalHives</c>, default On), and campaign/faction/dialogue/start hooks.
/// </summary>
[Collection("HarmonyTests")]
public sealed class UniversalWastelandExpansionCompatTests
{
    const string UweFistsId = "5037670-Universal Wasteland Expansion.mod";
    const string GrandFishId = "50514-Newwworld.mod";
    const string ThinfishId = "50517-Newwworld.mod";
    const string LeisureAnimId = "14-CBT Leisure Objects and Furniture.mod";
    const string BedEscapeGoalId = "12607-gamedata.base";
    const string UweExtraHeadId = "5099001-Universal Wasteland Expansion.mod";
    const string UweDeadhiveHeadId = "5099002-Universal Wasteland Expansion.mod";
    const string UweBodyMaskPath = @".\data\character\skins\stick_person\stick_people_body_mask.dds";
    const string UweSouthernExileStartId = "5037173-Universal Wasteland Expansion.mod";
    const string UweDeadhiveGroupId = "5022194-Universal Wasteland Expansion.mod";
    const string UweSavageHiveFactionId = "2759716-Hiver Expansion.mod";

    static readonly string[] UweShopRejectLineIds =
    [
        "5061232-Universal Wasteland Expansion.mod",
        "5007731-Universal Wasteland Expansion.mod",
        "2757377-Hiver Bars.mod",
        "2757384-Hiver Bars.mod",
        "5055880-Universal Wasteland Expansion.mod",
        "5064611-Universal Wasteland Expansion.mod",
    ];

    [Fact]
    public void UweMechanicsPropagateOntoPlayableHiversWhenEnabledByDefault()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildRichVanillaBase()));
        var db = harness.Load(
            ("gamedata.base", BuildRichVanillaBase()),
            ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            ("Universal Wasteland Expansion.mod", BuildUweMod()));

        CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);

        // 1. FISTS- hiver propagated wholesale onto Western, Southern, Deadhive, explicit Queens, Praetorians, Northern & Midland
        foreach (string raceId in new[]
        {
            HiveLineageRegistry.VanillaHiveWorkerId,
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernWorkerId,
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.SouthernPrinceId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            HiverRaceRegistry.WesternPraetorianId,
            "1531909-Northern Hivers.mod",
            "1533845-Midland Hivers.mod",
        })
        {
            var race = db.Find(raceId)!;
            Assert.Contains(race.GetReferences("fists lv1"), r => r.TargetStringId == UweFistsId);
            Assert.Contains(race.GetReferences("fists lv100"), r => r.TargetStringId == UweFistsId);
        }

        // 2. Standardized base PH raw foods (default On via HiverModifierSystem): all player Hives receive UWE raw fish + Human Teeth live
        var uweModifierSystem = new HiverModifierSystem(db, new SettingsBridge(new HiveSettings()));
        using (var modWorld = new Harness.MeitouTestWorld(modSystems: [uweModifierSystem]))
        {
            string[] checkRaces =
            [
                HiverRaceRegistry.SouthernWorkerId,
                HiverRaceRegistry.SouthernSoldierId,
                HiverRaceRegistry.SouthernPrinceId,
                HiverRaceRegistry.DeadhiveWorkerId,
            ];
            var spawned = new List<Harness.SpawnedCharacter>();
            for (int i = 0; i < checkRaces.Length; i++)
            {
                var actor = modWorld.SpawnPlayer(checkRaces[i], new System.Numerics.Vector3(i * 2f, 0f, 0f), race: RaceData.From(db.Find(checkRaces[i])!, db));
                actor.Cold.Stats = new Meitou.Simulation.Bodies.CharacterStats();
                spawned.Add(actor);
            }

            uweModifierSystem.Ready(modWorld.World, fromSave: false);
            modWorld.RunTicks(1);
            foreach (var actor in spawned)
            {
                Assert.Contains(GrandFishId, actor.Cold.Race!.SpecialFood);
                Assert.Contains(ThinfishId, actor.Cold.Race.SpecialFood);
                Assert.Contains(CompatTestHarness.HumanTeethId, actor.Cold.Race.SpecialFood);
            }
        }

        // 3. Gas immunity (WeatherAffecting.Gas = 4) on Southern Soldier & Deadhive non-Queens, Acid preserved
        foreach (string gasRaceId in new[]
        {
            HiverRaceRegistry.SouthernSoldierId,
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
        })
        {
            var raceData = RaceData.From(db.Find(gasRaceId)!, db);
            Assert.True(raceData.ImmuneTo(WeatherAffecting.Acid), $"{gasRaceId} lost Acid immunity");
            Assert.True(raceData.ImmuneTo(WeatherAffecting.Gas), $"{gasRaceId} missing UWE Gas immunity");
        }

        // 4. Stat / blood / anatomy / Deadhive hunger / shirt unlocks on direct Southern/Deadhive races & Queens
        var southWorker = RaceData.From(db.Find(HiverRaceRegistry.SouthernWorkerId)!, db);
        Assert.Equal(35f, southWorker.MinBlood);
        Assert.Equal(70f, southWorker.MaxBlood);
        Assert.Equal(1.0f, southWorker.VisionRangeMult);
        Assert.Contains(southWorker.Anatomy, a => a.Part.StringId == "32-gamedata.quack" && a.HitWeight == 60 && a.BaseHp == 120f);

        var deadWorker = RaceData.From(db.Find(HiverRaceRegistry.DeadhiveWorkerId)!, db);
        Assert.Equal(0.5f, deadWorker.HungerRate);
        Assert.False(deadWorker.NoShirts);

        var westQueen = RaceData.From(db.Find(HiverRaceRegistry.WesternQueenId)!, db);
        Assert.Equal(3.0f, westQueen.VisionRangeMult);
        Assert.False(westQueen.NoShirts);

        // 5. Praetorian extra attack slots = 2
        Assert.Equal(2, db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetInt("extra attack slots"));
        Assert.Equal(2, db.Find(HiverRaceRegistry.SouthernPraetorianId)!.GetInt("extra attack slots"));
        Assert.Equal(2, db.Find(HiverRaceRegistry.DeadhivePraetorianId)!.GetInt("extra attack slots"));
        Assert.Equal(2, db.Find("5032400-Universal Wasteland Expansion.mod")!.GetInt("extra attack slots"));

        // 6. Cosmetics, Leisure anims, bed-escape AI on direct Southern/Deadhive races & Queens
        var southSoldierRec = db.Find(HiverRaceRegistry.SouthernSoldierId)!;
        Assert.Contains(southSoldierRec.GetReferences("heads male"), r => r.TargetStringId == UweExtraHeadId);
        Assert.Equal(UweBodyMaskPath, southSoldierRec.GetPath("body mask male"));
        Assert.Contains(southSoldierRec.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.Contains(southSoldierRec.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);

        var deadSoldierRec = db.Find(HiverRaceRegistry.DeadhiveSoldierId)!;
        Assert.Contains(deadSoldierRec.GetReferences("heads male"), r => r.TargetStringId == UweDeadhiveHeadId);
        Assert.Contains(deadSoldierRec.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.Contains(deadSoldierRec.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);
    }

    [Fact]
    public void UweTogglesWhenTurnedOffRestoreVanillaAndStripClonedUweMechanics()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildRichVanillaBase()));
        var db = harness.Load(
            ("gamedata.base", BuildRichVanillaBase()),
            ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            ("Universal Wasteland Expansion.mod", BuildUweMod()));

        var settings = new Dictionary<string, bool>
        {
            ["UseUweHiverFists"] = false,
            [nameof(HiveSettings.WesternConsumeRawFoods)] = false,
            [nameof(HiveSettings.SouthernConsumeRawFoods)] = false,
            ["UseUweGasImmunity"] = false,
            ["UseUweHiveRebalance"] = false,
            ["UseUwePraetorianAttackSlots"] = false,
            ["UseUweHiverCosmeticsAndAi"] = false,
            ["UseUweTradeAndFactionHooks"] = false,
        };

        CompatTestHarness.RunDataPhase(db, userSettings: settings, cleanBase: cleanBase);

        // All vanilla Hivers (including Western!) cleanly revert to BaseGameData when toggles are Off
        var westWorker = db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!;
        Assert.DoesNotContain(westWorker.GetReferences("fists lv1"), r => r.TargetStringId == UweFistsId);
        Assert.Equal(50f, westWorker.GetFloat("min blood"));
        Assert.DoesNotContain(westWorker.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.DoesNotContain(westWorker.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);

        var southWorker = db.Find(HiverRaceRegistry.SouthernWorkerId)!;
        Assert.DoesNotContain(southWorker.GetReferences("fists lv1"), r => r.TargetStringId == UweFistsId);
        // When SouthernConsumeRawFoods is Off, Playable Hivers leaves FCS special food untouched (respecting UWE's FCS edit
        // on Southern Worker while NOT propagating GrandFish onto Southern Queen).
        Assert.Contains(southWorker.GetReferences("special food"), r => r.TargetStringId == GrandFishId);
        Assert.DoesNotContain(db.Find(HiverRaceRegistry.SouthernQueenId)!.GetReferences("special food"), r => r.TargetStringId == GrandFishId);
        Assert.Equal(50f, southWorker.GetFloat("min blood"));
        Assert.DoesNotContain(southWorker.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.DoesNotContain(southWorker.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);
        Assert.DoesNotContain(southWorker.GetReferences("heads male"), r => r.TargetStringId == UweExtraHeadId);

        var southSoldierData = RaceData.From(db.Find(HiverRaceRegistry.SouthernSoldierId)!, db);
        Assert.False(southSoldierData.ImmuneTo(WeatherAffecting.Gas));

        var deadWorker = db.Find(HiverRaceRegistry.DeadhiveWorkerId)!;
        Assert.Equal(1.0f, deadWorker.GetFloat("hunger rate"));

        // Praetorians & Midland strip UWE-opted-out mechanics directly
        var westPrae = db.Find(HiverRaceRegistry.WesternPraetorianId)!;
        Assert.DoesNotContain(westPrae.GetReferences("fists lv1"), r => r.TargetStringId == UweFistsId);
        // WesternConsumeRawFoods=false leaves UWE's FCS edit on Western Praetorian untouched while Western Queen gets no fish.
        Assert.Contains(westPrae.GetReferences("special food"), r => r.TargetStringId == GrandFishId);
        Assert.DoesNotContain(db.Find(HiverRaceRegistry.WesternQueenId)!.GetReferences("special food"), r => r.TargetStringId == GrandFishId);
        Assert.Equal(0, westPrae.GetInt("extra attack slots"));
        Assert.DoesNotContain(westPrae.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.DoesNotContain(westPrae.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);

        var deadPraeData = RaceData.From(db.Find(HiverRaceRegistry.DeadhivePraetorianId)!, db);
        Assert.False(deadPraeData.ImmuneTo(WeatherAffecting.Gas));

        // UWE shop rejections are NOT gated when UseUweTradeAndFactionHooks is Off
        foreach (string lineId in UweShopRejectLineIds)
            Assert.DoesNotContain(db.Find(lineId)!.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod");
    }

    [Fact]
    public void ExtendUweMechanicsToExternalHivesDefaultsTrueAndSkipsExternalHivesWhenOptedOff()
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildRichVanillaBase()));

        // Default On: Pearl Hive receives universal UWE mechanics while preserving Pearl's DustStorm + heal rate
        var dbOn = harness.Load(
            ("gamedata.base", BuildRichVanillaBase()),
            ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            ("Pearl Hive.mod", BuildMinimalPearlMod()),
            ("Pearl Hive Praetorian.mod", BuildMinimalPearlPraetorianMod()),
            ("Universal Wasteland Expansion.mod", BuildUweMod()));

        CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);

        var pearlWorkerOn = dbOn.Find("5007282-Pearl Hive.mod")!;
        var pearlPraeOn = dbOn.Find("10-Pearl Hive Praetorian.mod")!;
        Assert.Contains(pearlWorkerOn.GetReferences("fists lv1"), r => r.TargetStringId == UweFistsId);
        Assert.Contains(pearlWorkerOn.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.Contains(pearlWorkerOn.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);
        Assert.Equal(2, pearlPraeOn.GetInt("extra attack slots"));
        // Pearl's signature lineage stats stay intact
        Assert.Equal(4.0f, pearlWorkerOn.GetFloat("heal rate"));
        Assert.True(RaceData.From(pearlWorkerOn, dbOn).ImmuneTo(WeatherAffecting.DustStorm));

        // Opted Off: Pearl Hive does NOT receive UWE universal mechanics
        var dbOff = harness.Load(
            ("gamedata.base", BuildRichVanillaBase()),
            ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            ("Pearl Hive.mod", BuildMinimalPearlMod()),
            ("Pearl Hive Praetorian.mod", BuildMinimalPearlPraetorianMod()),
            ("Universal Wasteland Expansion.mod", BuildUweMod()));

        CompatTestHarness.RunDataPhase(
            dbOff,
            userSettings: new Dictionary<string, bool> { ["ExtendUweMechanicsToExternalHives"] = false },
            cleanBase: cleanBase);

        var pearlWorkerOff = dbOff.Find("5007282-Pearl Hive.mod")!;
        var pearlPraeOff = dbOff.Find("10-Pearl Hive Praetorian.mod")!;
        Assert.DoesNotContain(pearlWorkerOff.GetReferences("fists lv1"), r => r.TargetStringId == UweFistsId);
        Assert.DoesNotContain(pearlWorkerOff.GetReferences("animation files"), r => r.TargetStringId == LeisureAnimId);
        Assert.DoesNotContain(pearlWorkerOff.GetReferences("AI Goals"), r => r.TargetStringId == BedEscapeGoalId);
        Assert.Equal(0, pearlPraeOff.GetInt("extra attack slots"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UweTradeWrathOfTheFogStartAndSavageHiveHooksWorkInBothLoadOrders(bool phBeforeUwe)
    {
        using var harness = new CompatTestHarness();
        var cleanBase = harness.Load(("gamedata.base", BuildRichVanillaBase()));

        var mods = phBeforeUwe
            ? new[]
            {
                ("gamedata.base", BuildRichVanillaBase()),
                ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
                ("Universal Wasteland Expansion.mod", BuildUweMod()),
            }
            : new[]
            {
                ("gamedata.base", BuildRichVanillaBase()),
                ("Universal Wasteland Expansion.mod", BuildUweMod()),
                ("PlayableHivers.mod", BuildPlayableHiversWithRejectCond()),
            };

        var db = harness.Load(mods);
        CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
        HiveLineageRegistry.BindRuntime(HiveLineageRegistry.ForDatabase(db));

        // 1. All 6 UWE Hive trader rejection lines are gated with DC 400000 (50-PlayableHivers.mod)
        foreach (string lineId in UweShopRejectLineIds)
            Assert.Contains(db.Find(lineId)!.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod");

        // 2. The Southern Hive Exile start is registered as a Hive start for starter research
        Assert.True(HiveLineageRegistry.ForDatabase(db).IsHiveStart(UweSouthernExileStartId));

        // 3. Wrath of the Fog DC 65 (IS_SAME_RACE) parity: PH Deadhive & NPC Deadhive resolve to identical RaceGroup
        var dlgDb = new DialogueDatabase(db);
        var phDeadWorkerGroup = dlgDb.RaceGroupOf(HiverRaceRegistry.DeadhiveWorkerId);
        var npcDeadWorkerGroup = dlgDb.RaceGroupOf(HiverRaceRegistry.VanillaDeadhiveWorkerId);
        Assert.NotNull(phDeadWorkerGroup);
        Assert.NotNull(npcDeadWorkerGroup);
        Assert.Equal(npcDeadWorkerGroup.Value.Group, phDeadWorkerGroup.Value.Group);

        // Character creation shows zero duplicates, hides UWE's duplicate Deadhive group,
        // and exposes Deadhive Worker once inside PH's canonical Deadhive group.
        var creationGroups = HiveCreationAndStartsRuntime.FilterCreationGroups(db, PlayableRaces.Of(db), bridge: null);
        Assert.DoesNotContain(creationGroups, g => g.Group.StringId == UweDeadhiveGroupId);
        Assert.Single(creationGroups.SelectMany(g => g.Races), r => r.StringId == HiverRaceRegistry.DeadhiveWorkerId);

        // 4. Savage Hive rogue faction is excluded from TryGetNpcHive even when carrying Midland/Western races
        var relations = FactionRelations.Build(db);
        int savageIndex = relations.IndexOf(UweSavageHiveFactionId);
        Assert.True(savageIndex >= 0);
        Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, savageIndex, "1533844-Midland Hivers.mod", out _));
        Assert.False(HiveLineageRegistry.TryGetNpcHive(relations, savageIndex, CompatTestHarness.VanillaHiveWorkerId, out _));
    }

    static FcsFile BuildRichVanillaBase()
    {
        var mod = CompatTestHarness.BuildVanillaBase();

        // Body part LocationalDamage records so RaceData.From reads Anatomy cleanly
        foreach (string partId in new[]
        {
            "32-gamedata.quack", "101-gamedata.quack", "100-gamedata.quack",
            "28-gamedata.quack", "29-gamedata.quack", "30-gamedata.quack", "31-gamedata.quack",
        })
        {
            mod.Records.Add(new FcsRecord { StringId = partId, RecordType = FcsRecordType.LocationalDamage, Name = partId });
        }

        mod.Records.Add(new FcsRecord { StringId = GrandFishId, RecordType = FcsRecordType.Item, Name = "Grand Fish" });
        mod.Records.Add(new FcsRecord { StringId = ThinfishId, RecordType = FcsRecordType.Item, Name = "Thinfish" });
        mod.Records.Add(new FcsRecord { StringId = BedEscapeGoalId, RecordType = FcsRecordType.AiTask, Name = "get out of bed when in trouble" });

        // Enrich vanilla Southern/Deadhive/Queen records with vanilla anatomy, blood, hunger, and shirts
        foreach (var rec in mod.Records.Where(r => r.RecordType == FcsRecordType.Race))
        {
            rec.Floats["min blood"] = 50f;
            rec.Floats["max blood"] = 50f;
            rec.Floats["vision range mult"] = 0.5f;
            rec.Floats["heal rate"] = 1.0f;
            rec.Floats["bleed rate"] = 0.3f;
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

        var deadWorker = mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveWorkerId);
        deadWorker.Floats["hunger rate"] = 1.0f;
        deadWorker.Bools["no shirts"] = true;
        var deadSoldier = mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhiveSoldierId);
        deadSoldier.Floats["hunger rate"] = 1.0f;
        deadSoldier.Bools["no shirts"] = true;
        deadSoldier.Bools["no hats"] = true;
        var deadPrince = mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaDeadhivePrinceId);
        deadPrince.Floats["hunger rate"] = 1.0f;
        deadPrince.Bools["no shirts"] = true;
        var southSoldier = mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaSouthernSoldierId);
        southSoldier.Bools["no hats"] = true;
        var queen = mod.Records.First(r => r.StringId == HiverRaceRegistry.VanillaHiveQueenId);
        queen.Bools["no shirts"] = true;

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

    static FcsFile BuildUweMod()
    {
        var mod = new FcsFile { Author = "TreadLightly77", Description = "UWE synthetic", NextId = 5100000 };

        mod.Records.Add(new FcsRecord { StringId = UweFistsId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        mod.Records.Add(new FcsRecord { StringId = LeisureAnimId, RecordType = FcsRecordType.AnimationFile, Name = "Leisure Objects" });
        mod.Records.Add(new FcsRecord { StringId = UweExtraHeadId, RecordType = FcsRecordType.Head, Name = "UWE Hive Head" });
        mod.Records.Add(new FcsRecord { StringId = UweDeadhiveHeadId, RecordType = FcsRecordType.Head, Name = "UWE Deadhive Head" });
        mod.Records.Add(new FcsRecord { StringId = UweSavageHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Savage Hive" });

        // UWE Western Hive edit (verifies wholesale post-merge coverage + BaseGameData opt-out reversal)
        var westWorker = new FcsRecord { StringId = HiveLineageRegistry.VanillaHiveWorkerId, RecordType = FcsRecordType.Race, Name = "Hive Worker Drone", Flags = 1 };
        westWorker.Floats["min blood"] = 35f;
        westWorker.Floats["max blood"] = 70f;
        westWorker.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        westWorker.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        westWorker.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
        westWorker.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
        mod.Records.Add(westWorker);

        // UWE Southern Hive edits
        var southWorker = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernWorkerId, RecordType = FcsRecordType.Race, Name = "Southern Hive Worker Drone", Flags = 1 };
        southWorker.Floats["min blood"] = 35f;
        southWorker.Floats["max blood"] = 70f;
        southWorker.Floats["vision range mult"] = 1.0f;
        southWorker.Filenames["body mask male"] = UweBodyMaskPath;
        southWorker.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        southWorker.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        southWorker.References["special food"] = [new FcsReference(GrandFishId, 0, 0, 0), new FcsReference(ThinfishId, 0, 0, 0)];
        southWorker.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 60, 120, 0), new FcsReference("101-gamedata.quack", 140, 90, 0)];
        southWorker.References["heads male"] = [new FcsReference(UweExtraHeadId, 0, 0, 0)];
        southWorker.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
        southWorker.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
        mod.Records.Add(southWorker);

        var southSoldier = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernSoldierId, RecordType = FcsRecordType.Race, Name = "Southern Hive Soldier Drone", Flags = 1 };
        southSoldier.Floats["min blood"] = 35f;
        southSoldier.Floats["max blood"] = 90f;
        southSoldier.Floats["vision range mult"] = 1.2f;
        southSoldier.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        southSoldier.Filenames["body mask male"] = UweBodyMaskPath;
        southSoldier.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        southSoldier.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        southSoldier.References["special food"] = [new FcsReference(GrandFishId, 0, 0, 0), new FcsReference(ThinfishId, 0, 0, 0), new FcsReference(CompatTestHarness.HumanTeethId, 0, 0, 0)];
        southSoldier.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 240, 0), new FcsReference("101-gamedata.quack", 140, 120, 0)];
        southSoldier.References["heads male"] = [new FcsReference(UweExtraHeadId, 0, 0, 0)];
        southSoldier.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
        southSoldier.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
        mod.Records.Add(southSoldier);

        var southPrince = new FcsRecord { StringId = HiverRaceRegistry.VanillaSouthernPrinceId, RecordType = FcsRecordType.Race, Name = "Southern Hive Prince", Flags = 1 };
        southPrince.Floats["min blood"] = 35f;
        southPrince.Floats["max blood"] = 75f;
        southPrince.Floats["vision range mult"] = 1.5f;
        southPrince.Filenames["body mask male"] = UweBodyMaskPath;
        southPrince.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        southPrince.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        southPrince.References["special food"] = [new FcsReference(GrandFishId, 0, 0, 0), new FcsReference(ThinfishId, 0, 0, 0), new FcsReference(CompatTestHarness.HumanTeethId, 0, 0, 0)];
        southPrince.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 40, 90, 0), new FcsReference("101-gamedata.quack", 140, 90, 0)];
        southPrince.References["heads male"] = [new FcsReference(UweExtraHeadId, 0, 0, 0)];
        southPrince.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
        southPrince.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
        mod.Records.Add(southPrince);

        // UWE Deadhive edits
        foreach (var (id, hunger, headHp) in new[]
        {
            (HiverRaceRegistry.VanillaDeadhiveWorkerId, 0.5f, 100),
            (HiverRaceRegistry.VanillaDeadhiveSoldierId, 0.6f, 140),
            (HiverRaceRegistry.VanillaDeadhivePrinceId, 0.5f, 80),
        })
        {
            var dead = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = "Deadhive", Flags = 1 };
            dead.Bools["no shirts"] = false;
            dead.Floats["hunger rate"] = hunger;
            dead.Floats["min blood"] = 35f;
            dead.Floats["max blood"] = 65f;
            dead.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
            dead.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
            dead.Filenames["body mask male"] = UweBodyMaskPath;
            dead.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
            dead.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
            dead.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, headHp, 0)];
            dead.References["heads male"] = [new FcsReference(UweDeadhiveHeadId, 0, 0, 0)];
            dead.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
            dead.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
            mod.Records.Add(dead);
        }

        // UWE Hive Queen edit
        var uweQueen = new FcsRecord { StringId = HiverRaceRegistry.VanillaHiveQueenId, RecordType = FcsRecordType.Race, Name = "Hive Queen", Flags = 1 };
        uweQueen.Bools["no shirts"] = false;
        uweQueen.Floats["vision range mult"] = 3.0f;
        uweQueen.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        uweQueen.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        uweQueen.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 90, 0), new FcsReference("101-gamedata.quack", 140, 90, 0)];
        uweQueen.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
        uweQueen.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
        mod.Records.Add(uweQueen);

        // UWE bundled Hives Expanded Praetorians + Midland + Northern
        foreach (var (id, name, hasGas) in new[]
        {
            (HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", false),
            (HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South Hive", false),
            (HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian ", true),
            ("5032400-Universal Wasteland Expansion.mod", "Midland Hive Praetorian", false),
            ("5032401-Universal Wasteland Expansion.mod", "Northern Hive Praetorian", false),
        })
        {
            var p = MakeUweRace(id, name, hasGas, extraAttackSlots: 2);
            mod.Records.Add(p);
        }

        mod.Records.Add(MakeUweRace("1533845-Midland Hivers.mod", "Midland Hive Worker Drone", false, 0));
        mod.Records.Add(MakeUweRace("1533844-Midland Hivers.mod", "Midland Hive Soldier Drone", true, 0));
        mod.Records.Add(MakeUweRace("1533843-Midland Hivers.mod", "Midland Hive Prince", false, 0));
        mod.Records.Add(MakeUweRace("1533847-Midland Hivers.mod", "Midland Hive Queen", false, 0));

        mod.Records.Add(MakeUweRace("1531909-Northern Hivers.mod", "Northern Hive Worker Drone", false, 0));
        mod.Records.Add(MakeUweRace("1531906-Northern Hivers.mod", "Northern Hive Soldier Drone", true, 0));
        mod.Records.Add(MakeUweRace("1531900-Northern Hivers.mod", "Northern Hive Prince", false, 0));
        mod.Records.Add(MakeUweRace("2759081-Hiver Expansion.mod", "Northern Hive Queen", false, 0));

        var midlandGroup = new FcsRecord { StringId = "5007824-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Midland Hive" };
        midlandGroup.References["races"] =
        [
            new FcsReference("1533845-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("1533844-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("1533843-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("1533847-Midland Hivers.mod", 0, 0, 0),
            new FcsReference("5032400-Universal Wasteland Expansion.mod", 0, 0, 0),
        ];
        mod.Records.Add(midlandGroup);

        var northernGroup = new FcsRecord { StringId = "5007825-Universal Wasteland Expansion.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        northernGroup.References["races"] =
        [
            new FcsReference("1531909-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531906-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("1531900-Northern Hivers.mod", 0, 0, 0),
            new FcsReference("2759081-Hiver Expansion.mod", 0, 0, 0),
            new FcsReference("5032401-Universal Wasteland Expansion.mod", 0, 0, 0),
        ];
        mod.Records.Add(northernGroup);

        var deadGroup = new FcsRecord { StringId = UweDeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Deadhive" };
        deadGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, 0, 0, 0),
        ];
        mod.Records.Add(deadGroup);

        // UWE Southern Hive Exile start
        var southExile = new FcsRecord { StringId = UweSouthernExileStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "The Southern Hive Exile" };
        southExile.References["force race"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
        ];
        mod.Records.Add(southExile);

        // UWE Hive shopkeeper rejection lines
        foreach (string lineId in UweShopRejectLineIds)
        {
            var line = new FcsRecord { StringId = lineId, RecordType = FcsRecordType.DialogueLine, Name = "UWE Hive no trade" };
            line.Strings["text0"] = "You are lost! No trade for lost ones!!";
            line.References["target race"] =
            [
                new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            ];
            mod.Records.Add(line);
        }

        return mod;
    }

    static FcsRecord MakeUweRace(string id, string name, bool hasGas, int extraAttackSlots)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = true;
        r.Floats["hunger rate"] = extraAttackSlots > 0 ? 3.0f : 0.5f;
        r.Floats["min blood"] = 35f;
        r.Floats["max blood"] = 80f;
        r.Ints["speed min skill"] = 70;
        r.Ints["speed max skill"] = 140;
        r.Ints["extra attack slots"] = extraAttackSlots;
        r.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        if (hasGas)
            r.Ints["weather immunity1"] = (int)WeatherAffecting.Gas;
        r.Filenames["male mesh"] = "stick.mesh";
        r.Filenames["editor limits"] = "limits.xml";
        r.References["fists lv1"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        r.References["fists lv100"] = [new FcsReference(UweFistsId, 0, 0, 0)];
        r.References["special food"] = [new FcsReference(GrandFishId, 0, 0, 0), new FcsReference(ThinfishId, 0, 0, 0)];
        r.References["animation files"] = [new FcsReference(LeisureAnimId, 0, 0, 0)];
        r.References["AI Goals"] = [new FcsReference(BedEscapeGoalId, 1, 100, 0)];
        r.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, extraAttackSlots > 0 ? 600 : 100, 0)];
        return r;
    }

    static FcsFile BuildMinimalPearlMod()
    {
        var mod = new FcsFile { Author = "Pearl", Description = "Pearl Hive", NextId = 5008000 };
        var group = new FcsRecord { StringId = "5007288-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        foreach (var (id, name) in new[]
        {
            ("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone"),
            ("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone"),
            ("5007287-Pearl Hive.mod", "Pearl Hive Prince"),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Floats["heal rate"] = 4.0f;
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

    static FcsFile BuildMinimalPearlPraetorianMod()
    {
        var mod = new FcsFile { Author = "PearlPrae", Description = "Pearl Hive Praetorian", NextId = 100 };
        var p = new FcsRecord { StringId = "10-Pearl Hive Praetorian.mod", RecordType = FcsRecordType.Race, Name = "Pearl Hive Praetorian" };
        p.Bools["playable"] = true;
        p.Floats["heal rate"] = 1.0f;
        p.Floats["bleed rate"] = 0.3f;
        p.Floats["hunger rate"] = 3.0f;
        p.Ints["extra attack slots"] = 0;
        p.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
        p.Filenames["male mesh"] = "prae.mesh";
        p.Filenames["editor limits"] = "prae.xml";
        p.References["combat anatomy"] = [new FcsReference("32-gamedata.quack", 80, 600, 0)];
        mod.Records.Add(p);
        return mod;
    }
}
