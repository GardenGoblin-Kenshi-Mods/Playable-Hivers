using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Bodies;
using Meitou.Data.Gameplay.Construction;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility.Workshop;

/// <summary>
/// Exhaustive real-Workshop mod-options coverage verifying every data-phase compatibility/companion toggle
/// (all 19 On &amp; Off), every external Hive master disable switch (all 13), every per-Hive raw-foods diet
/// toggle (all 16), live runtime toggles (PlayableQueens, PlayablePraetorians, CustomStarts, AllHiversTestStart,
/// StarterHiveBuildingsResearch, AcidImmunity, StandardizeHiverRaceNames), and <see cref="HiveSettings.ApplyAvailability"/>
/// visibility &amp; no-clamping contracts against real downloaded Steam Workshop <c>.mod</c> binaries.
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "WorkshopCompat")]
public sealed class RealWorkshopModOptionsTests
{
    [Fact]
    public void QueenRetextureUnlockedSubracesJhmAndPraetorianFixTogglesRespectOnAndOffStates()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "QueenRetexture",
            "UnlockedSubraces",
            "JustAHiverMod",
            "HivesExpanded",
            "PraetorianFix");

        // 1. QueenRetexture: UseAlternateQueenMeshes & UseQueenRetextureStatsAndTraits (On vs Off).
        using (var patches = new HarmonyTestScope("ph-opt-qr"))
        {
            LoadOrderEntry[] qrEntries = [resolved["QueenRetexture"].ToLoadOrderEntry(), env.FreshPlayableHiversEntry];

            var dbOn = env.LoadWithBaseGame(qrEntries);
            var runOn = CompatTestHarness.RunDataPhase(dbOn, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "QR-On");

            var dbOff = env.LoadWithBaseGame(qrEntries);
            var runOff = CompatTestHarness.RunDataPhase(
                dbOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.UseAlternateQueenMeshes)] = false,
                    [nameof(HiveSettings.UseQueenRetextureStatsAndTraits)] = false,
                },
                cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "QR-Off");

            var qrSouthSource = dbOn.Find(HiverRaceRegistry.QueenRetextureSouthernQueenId)!;
            var westQueenOn = dbOn.Find(HiverRaceRegistry.WesternQueenId)!;
            var southQueenOn = dbOn.Find(HiverRaceRegistry.SouthernQueenId)!;
            var southQueenOff = dbOff.Find(HiverRaceRegistry.SouthernQueenId)!;

            Assert.Equal(qrSouthSource.GetPath("body texture male"), southQueenOn.GetPath("body texture male"));
            Assert.Equal(westQueenOn.GetPath("body texture male"), southQueenOff.GetPath("body texture male"));
            Assert.NotEqual(southQueenOn.GetPath("body texture male"), southQueenOff.GetPath("body texture male"));
            Assert.Equal(1.5f, southQueenOn.GetFloat("hunger rate"), precision: 2);
            Assert.Equal(3.0f, southQueenOff.GetFloat("hunger rate"), precision: 2);
        }

        // 2. UnlockedSubraces: UseUnlockedSubracesRoboticQueen (Off default vs On opt-in).
        using (var patches = new HarmonyTestScope("ph-opt-us"))
        {
            LoadOrderEntry[] usEntries = [resolved["UnlockedSubraces"].ToLoadOrderEntry(), env.FreshPlayableHiversEntry];

            var dbOff = env.LoadWithBaseGame(usEntries);
            var runOff = CompatTestHarness.RunDataPhase(dbOff, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "US-Off");
            var defaultQueen = RaceData.From(dbOff.Find(HiverRaceRegistry.WesternQueenId)!, dbOff);
            Assert.True(defaultQueen.IsRobot);
            Assert.True(defaultQueen.HungerRate > 0f);

            var dbOrganic = env.LoadWithBaseGame(usEntries);
            var runOrganic = CompatTestHarness.RunDataPhase(
                dbOrganic,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.OrganicQueens)] = true,
                },
                cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOrganic, "US-OrganicQueensOn");
            var organicQueen = RaceData.From(dbOrganic.Find(HiverRaceRegistry.WesternQueenId)!, dbOrganic);
            Assert.False(organicQueen.IsRobot);
            Assert.True(organicQueen.HungerRate > 0f);

            var dbOn = env.LoadWithBaseGame(usEntries);
            var runOn = CompatTestHarness.RunDataPhase(
                dbOn,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.UseUnlockedSubracesRoboticQueen)] = true,
                },
                cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "US-On");
            var roboticQueen = RaceData.From(dbOn.Find(HiverRaceRegistry.WesternQueenId)!, dbOn);
            Assert.True(roboticQueen.IsRobot);
            Assert.Equal(0f, roboticQueen.HungerRate, precision: 2);
        }

        // 3. JustAHiverMod: ApplyHiverQueenNaturalArmour (On vs Off).
        using (var patches = new HarmonyTestScope("ph-opt-jhm"))
        {
            LoadOrderEntry[] jhmEntries = [resolved["JustAHiverMod"].ToLoadOrderEntry(), env.FreshPlayableHiversEntry];

            var dbOn = env.LoadWithBaseGame(jhmEntries);
            var runOn = CompatTestHarness.RunDataPhase(dbOn, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "JHM-On");
            var armourOn = dbOn.Find(HiverRaceRegistry.WesternQueenId)!.GetReferences("natural armour").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
            Assert.Contains(CompatRaceMechanics.HiverExoskeletonId, armourOn);
            Assert.Contains(CompatRaceMechanics.HiverShellId, armourOn);

            var dbOff = env.LoadWithBaseGame(jhmEntries);
            var runOff = CompatTestHarness.RunDataPhase(
                dbOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.ApplyHiverQueenNaturalArmour)] = false,
                },
                cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "JHM-Off");
            var armourOff = dbOff.Find(HiverRaceRegistry.WesternQueenId)!.GetReferences("natural armour").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain(CompatRaceMechanics.HiverExoskeletonId, armourOff);
            Assert.DoesNotContain(CompatRaceMechanics.HiverShellId, armourOff);
        }

        // 4. PraetorianFix: ApplyPraetorianFixBodyMorph (On vs Off).
        using (var patches = new HarmonyTestScope("ph-opt-prae-fix"))
        {
            LoadOrderEntry[] praeEntries =
            [
                resolved["HivesExpanded"].ToLoadOrderEntry(),
                resolved["PraetorianFix"].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
            ];

            var dbOn = env.LoadWithBaseGame(praeEntries);
            var runOn = CompatTestHarness.RunDataPhase(dbOn, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "PraeFix-On");
            Assert.Contains("fixed_prae.bod2", dbOn.Find(HivesExpanded.WesternPraetorianSpawnCharId)!.GetPath("body"), StringComparison.OrdinalIgnoreCase);

            var dbOff = env.LoadWithBaseGame(praeEntries);
            var runOff = CompatTestHarness.RunDataPhase(
                dbOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.ApplyPraetorianFixBodyMorph)] = false,
                },
                cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "PraeFix-Off");
            Assert.DoesNotContain("fixed_prae.bod2", dbOff.Find(HivesExpanded.WesternPraetorianSpawnCharId)!.GetPath("body"), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void UhmAndCompanionAndBuildingTogglesRespectOnAndOffStates()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "UltimateHiveMod",
            "HivesExpanded",
            "DarkHive",
            "PearlHive",
            "PearlQueenPatch",
            "PearlPraetorian",
            "RadiantPrimordialHive",
            "RadiantPrimordialPraetorian",
            "HiveBuildings",
            "HoserHiveBuildings");
        var cleanBase = env.CleanBaseDatabase!;

        // 1. UHM: UseUhmWeatherImmunities, UseUhmHiveRebalance, UseUhmPraetorianHealth, ApplyHiverQueenNaturalArmour.
        LoadOrderEntry[] uhmEntries =
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["DarkHive"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["RadiantPrimordialHive"].ToLoadOrderEntry(),
            resolved["RadiantPrimordialPraetorian"].ToLoadOrderEntry(),
            resolved["UltimateHiveMod"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];

        using (var patches = new HarmonyTestScope("ph-opt-uhm-all-on"))
        {
            var dbOn = env.LoadWithBaseGame(uhmEntries);
            var runOn = CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "UHM-AllOn");

            var westWorkerOn = RaceData.From(dbOn.Find(CompatTestHarness.VanillaHiveWorkerId)!, dbOn);
            var southWorkerOn = RaceData.From(dbOn.Find(HiverRaceRegistry.SouthernWorkerId)!, dbOn);
            var cleanSouthWorkerRef = RaceData.From(cleanBase.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!, cleanBase);
            var westQueenRecordOn = dbOn.Find(HiverRaceRegistry.WesternQueenId)!;
            var westQueenOn = RaceData.From(westQueenRecordOn, dbOn);
            var darkWorkerOn = RaceData.From(dbOn.Find("5007275-Dark Hive.mod")!, dbOn);
            var westPraeOn = RaceData.From(dbOn.Find(HiverRaceRegistry.WesternPraetorianId)!, dbOn);

            Assert.True(westWorkerOn.ImmuneTo(WeatherAffecting.Gas));
            Assert.True(southWorkerOn.ImmuneTo(WeatherAffecting.Burning));
            Assert.NotEqual(cleanSouthWorkerRef.HealRate, southWorkerOn.HealRate);
            Assert.True(westQueenOn.SelfHealing);
            Assert.True(westQueenOn.ImmuneTo(WeatherAffecting.Gas));
            Assert.True(westQueenOn.ImmuneTo(WeatherAffecting.Burning));
            Assert.True(westQueenOn.ImmuneTo(WeatherAffecting.DustStorm));
            Assert.Contains(westQueenRecordOn.GetReferences("natural armour"), r => r.TargetStringId == CompatRaceMechanics.HiverExoskeletonId);
            Assert.Contains(dbOn.Find("5007287-Dark Hive.mod")!.GetReferences("natural armour"), r => r.TargetStringId == CompatRaceMechanics.HiverExoskeletonId);
            Assert.True(darkWorkerOn.ImmuneTo(WeatherAffecting.DustStorm));
            var primPraeOn = RaceData.From(dbOn.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!, dbOn);
            Assert.True(primPraeOn.ImmuneTo(WeatherAffecting.Gas));
            Assert.True(primPraeOn.ImmuneTo(WeatherAffecting.Burning));
            Assert.Equal(300f, westPraeOn.Anatomy.First(a => a.Part.StringId == "32-gamedata.quack").BaseHp, precision: 1);
            Assert.Equal(250f, westPraeOn.Anatomy.First(a => a.Part.StringId == "101-gamedata.quack").BaseHp, precision: 1);
        }

        using (var patches = new HarmonyTestScope("ph-opt-uhm-all-off"))
        {
            var dbOff = env.LoadWithBaseGame(uhmEntries);
            var runOff = CompatTestHarness.RunDataPhase(
                dbOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.UseUhmWeatherImmunities)] = false,
                    [nameof(HiveSettings.UseUhmHiveRebalance)] = false,
                    [nameof(HiveSettings.UseUhmPraetorianHealth)] = false,
                    [nameof(HiveSettings.ApplyHiverQueenNaturalArmour)] = false,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "UHM-AllOff");

            var westWorkerOff = RaceData.From(dbOff.Find(CompatTestHarness.VanillaHiveWorkerId)!, dbOff);
            var southWorkerOff = RaceData.From(dbOff.Find(HiverRaceRegistry.SouthernWorkerId)!, dbOff);
            var westQueenRecordOff = dbOff.Find(HiverRaceRegistry.WesternQueenId)!;
            var westQueenOff = RaceData.From(westQueenRecordOff, dbOff);
            var westPraeOff = RaceData.From(dbOff.Find(HiverRaceRegistry.WesternPraetorianId)!, dbOff);
            var darkPraeOff = RaceData.From(dbOff.Find("5007285-Dark Hive.mod")!, dbOff);
            var cleanSouthWorker = RaceData.From(cleanBase.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!, cleanBase);

            Assert.False(westWorkerOff.ImmuneTo(WeatherAffecting.Gas));
            Assert.False(southWorkerOff.ImmuneTo(WeatherAffecting.Burning));
            Assert.False(westQueenOff.SelfHealing);
            Assert.False(westQueenOff.ImmuneTo(WeatherAffecting.Gas));
            Assert.DoesNotContain(westQueenRecordOff.GetReferences("natural armour"), r => r.TargetStringId == CompatRaceMechanics.HiverExoskeletonId);
            var darkQueenRecordOff = dbOff.Find("5007287-Dark Hive.mod")!;
            Assert.DoesNotContain(darkQueenRecordOff.GetReferences("natural armour"), r => r.TargetStringId == CompatRaceMechanics.HiverExoskeletonId);
            var darkQueenOff = RaceData.From(darkQueenRecordOff, dbOff);
            Assert.Equal(3.0f, darkQueenOff.HealRate, precision: 2);
            Assert.Equal(0.15f, darkQueenOff.BleedRate, precision: 2);
            Assert.Equal(1.35f, darkQueenOff.CombatMoveSpeedMult, precision: 2);
            Assert.Equal(1.0f, darkQueenOff.VisionRangeMult, precision: 2);
            Assert.Equal(80f, darkQueenOff.SpeedMinSkill, precision: 1);
            Assert.Equal(135f, darkQueenOff.SpeedMaxSkill, precision: 1);
            var primPraeOff = RaceData.From(dbOff.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!, dbOff);
            Assert.False(primPraeOff.ImmuneTo(WeatherAffecting.Gas));
            Assert.False(primPraeOff.ImmuneTo(WeatherAffecting.Burning));
            Assert.Equal(cleanSouthWorker.MinBlood, southWorkerOff.MinBlood, precision: 2);
            Assert.Equal(cleanSouthWorker.MaxBlood, southWorkerOff.MaxBlood, precision: 2);
            Assert.Equal(cleanSouthWorker.HealRate, southWorkerOff.HealRate, precision: 2);
            Assert.Equal(600f, westPraeOff.Anatomy.First(a => a.Part.StringId == "32-gamedata.quack").BaseHp, precision: 1);
            Assert.Equal(400f, westPraeOff.Anatomy.First(a => a.Part.StringId == "101-gamedata.quack").BaseHp, precision: 1);
            Assert.Equal(500f, darkPraeOff.Anatomy.First(a => a.Part.StringId == "32-gamedata.quack").BaseHp, precision: 1);
        }

        // 2. Companion trait propagation toggles: PropagatePearlTraitsToCompanions & PropagatePrimordialSwimToPraetorian.
        using (var patches = new HarmonyTestScope("ph-opt-companions"))
        {
            LoadOrderEntry[] compEntries =
            [
                resolved["PearlHive"].ToLoadOrderEntry(),
                resolved["PearlQueenPatch"].ToLoadOrderEntry(),
                resolved["PearlPraetorian"].ToLoadOrderEntry(),
                resolved["RadiantPrimordialHive"].ToLoadOrderEntry(),
                resolved["RadiantPrimordialPraetorian"].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
            ];

            var dbOn = env.LoadWithBaseGame(compEntries);
            var runOn = CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "Companions-On");

            var dbOff = env.LoadWithBaseGame(compEntries);
            var runOff = CompatTestHarness.RunDataPhase(
                dbOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.PropagatePearlTraitsToCompanions)] = false,
                    [nameof(HiveSettings.PropagatePrimordialSwimToPraetorian)] = false,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "Companions-Off");

            var pearlQueenOn = RaceData.From(dbOn.Find("10-Pearl queen patch.mod")!, dbOn);
            var pearlQueenOff = RaceData.From(dbOff.Find("10-Pearl queen patch.mod")!, dbOff);
            Assert.True(pearlQueenOn.ImmuneTo(WeatherAffecting.DustStorm));
            Assert.Equal(4.0f, pearlQueenOn.HealRate, precision: 2);
            Assert.False(pearlQueenOff.ImmuneTo(WeatherAffecting.DustStorm));
            Assert.NotEqual(4.0f, pearlQueenOff.HealRate);

            var primPraeOn = RaceData.From(dbOn.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!, dbOn);
            var primPraeOff = RaceData.From(dbOff.Find("10-Radiant Primordial Hive - Praetorian Patch.mod")!, dbOff);
            Assert.Equal(3.0f, primPraeOn.SwimSpeedMult, precision: 2);
            Assert.NotEqual(3.0f, primPraeOff.SwimSpeedMult);
        }

        // 3. Building mod toggles: IncludeHiveBuildingsModInHiveTech & IncludeHoserHiveBuildingsInHiveTech (On vs Off).
        using (var patches = new HarmonyTestScope("ph-opt-buildings"))
        {
            LoadOrderEntry[] bldEntries =
            [
                resolved["HiveBuildings"].ToLoadOrderEntry(),
                resolved["HoserHiveBuildings"].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
            ];

            var dbOn = env.LoadWithBaseGame(bldEntries);
            var runOn = CompatTestHarness.RunDataPhase(dbOn, cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "Buildings-On");
            var onBuildings = dbOn.Find(HiveBlueprintIds.ResearchId)!
                .GetReferences("enable buildings")
                .Select(r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);
            Assert.Contains("4999258-HiveBuildings.mod", onBuildings);
            Assert.Contains("5007294-Hoser_Hive_Buildings.mod", onBuildings);

            var dbOff = env.LoadWithBaseGame(bldEntries);
            var runOff = CompatTestHarness.RunDataPhase(
                dbOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.IncludeHiveBuildingsModInHiveTech)] = false,
                    [nameof(HiveSettings.IncludeHoserHiveBuildingsInHiveTech)] = false,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "Buildings-Off");

            var offBuildings = dbOff.Find(HiveBlueprintIds.ResearchId)!
                .GetReferences("enable buildings")
                .Select(r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain("4999258-HiveBuildings.mod", offBuildings);
            Assert.DoesNotContain("5007294-Hoser_Hive_Buildings.mod", offBuildings);
        }
    }

    [Fact]
    public void UweAllSevenCompatibilityTogglesAndSymmetricUhmOverhaulCombinationsRespectOnAndOffStates()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "HivesExpanded",
            "PearlHive",
            "PearlPraetorian",
            "UniversalWastelandExpansion",
            "UltimateHiveMod");
        var cleanBase = env.CleanBaseDatabase!;

        LoadOrderEntry[] uweEntries =
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["PearlPraetorian"].ToLoadOrderEntry(),
            resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];

        // 1. Default On (ExtendUweMechanicsToExternalHives = true): UWE features active on vanilla/UWE Hivers AND extended to Pearl.
        using (var patches = new HarmonyTestScope("ph-opt-uwe-default"))
        {
            var dbDefault = env.LoadWithBaseGame(uweEntries);
            var runDefault = CompatTestHarness.RunDataPhase(dbDefault, cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runDefault, "UWE-Default");

            var southSoldier = dbDefault.Find(HiverRaceRegistry.SouthernSoldierId)!;
            var southWorkerDefault = RaceData.From(dbDefault.Find(HiverRaceRegistry.SouthernWorkerId)!, dbDefault);
            var cleanSouthWorkerRef = RaceData.From(cleanBase.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!, cleanBase);
            var westQueen = dbDefault.Find(HiverRaceRegistry.WesternQueenId)!;
            var westPrae = dbDefault.Find(HiverRaceRegistry.WesternPraetorianId)!;
            var pearlWorker = dbDefault.Find("5007282-Pearl Hive.mod")!;
            var pearlPrae = dbDefault.Find("10-Pearl Hive Praetorian.mod")!;

            Assert.NotEqual(cleanSouthWorkerRef.MinBlood, southWorkerDefault.MinBlood);
            Assert.Contains(southSoldier.GetReferences("fists lv1"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.Contains(southSoldier.GetReferences("fists lv100"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.Contains(westQueen.GetReferences("fists lv1"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.True(RaceData.From(southSoldier, dbDefault).ImmuneTo(WeatherAffecting.Gas));
            Assert.Equal(2, westPrae.GetInt("extra attack slots"));
            Assert.Contains(westQueen.GetReferences("animation files"), r => r.TargetStringId == UniversalWastelandExpansionCompat.LeisureAnimationFileId);
            Assert.True(HiveLineageRegistry.ForDatabase(dbDefault).IsHiveStart(UniversalWastelandExpansionCompat.UweSouthernExileStartId));

            // ExtendUweMechanicsToExternalHives is ON by default -> Pearl receives FISTS- hiver, Leisure anims, and 2 attack slots.
            Assert.Contains(pearlWorker.GetReferences("fists lv1"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.Contains(pearlWorker.GetReferences("fists lv100"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.Contains(pearlWorker.GetReferences("animation files"), r => r.TargetStringId == UniversalWastelandExpansionCompat.LeisureAnimationFileId);
            Assert.Equal(2, pearlPrae.GetInt("extra attack slots"));
        }

        // 2. ExtendUweMechanicsToExternalHives = false -> Pearl stays untouched.
        using (var patches = new HarmonyTestScope("ph-opt-uwe-no-extend"))
        {
            var dbNoExtend = env.LoadWithBaseGame(uweEntries);
            var runNoExtend = CompatTestHarness.RunDataPhase(
                dbNoExtend,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.ExtendUweMechanicsToExternalHives)] = false,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runNoExtend, "UWE-NoExtend");

            var pearlWorker = dbNoExtend.Find("5007282-Pearl Hive.mod")!;
            var pearlPrae = dbNoExtend.Find("10-Pearl Hive Praetorian.mod")!;
            Assert.DoesNotContain(pearlWorker.GetReferences("fists lv1"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.NotEqual(2, pearlPrae.GetInt("extra attack slots"));
        }

        // 3. All 6 UWE feature toggles OFF in BOTH [UWE, PH] and [PH, UWE] orders:
        //    fists, gas, rebalance, attack slots, cosmetics/AI, and trade/faction hooks (incl. 6 shop lines & Wrath of the Fog)
        //    are cleanly stripped/restored while universal Hiver invariants (incl. Deadhive RaceGroupOf parity!) still hold.
        foreach (bool phFirst in new[] { false, true })
        {
            using var patches = new HarmonyTestScope($"ph-opt-uwe-all-off-{phFirst}");
            LoadOrderEntry[] allOffEntries = phFirst
                ? [env.FreshPlayableHiversEntry, .. uweEntries.Take(uweEntries.Length - 1)]
                : uweEntries;
            var dbAllOff = env.LoadWithBaseGame(allOffEntries);
            var runAllOff = CompatTestHarness.RunDataPhase(
                dbAllOff,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.UseUweHiverFists)] = false,
                    [nameof(HiveSettings.UseUweGasImmunity)] = false,
                    [nameof(HiveSettings.UseUweHiveRebalance)] = false,
                    [nameof(HiveSettings.UseUwePraetorianAttackSlots)] = false,
                    [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
                    [nameof(HiveSettings.UseUweTradeAndFactionHooks)] = false,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runAllOff, $"UWE-AllOff-phFirst={phFirst}");

            var lineagesAllOff = HiveLineageRegistry.ForDatabase(dbAllOff);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(dbAllOff, lineagesAllOff, $"UWE-AllOff-phFirst={phFirst}");

            var southSoldier = dbAllOff.Find(HiverRaceRegistry.SouthernSoldierId)!;
            var southWorker = dbAllOff.Find(HiverRaceRegistry.SouthernWorkerId)!;
            var westQueen = dbAllOff.Find(HiverRaceRegistry.WesternQueenId)!;
            var westPrae = dbAllOff.Find(HiverRaceRegistry.WesternPraetorianId)!;
            var cleanSouthWorker = RaceData.From(cleanBase.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!, cleanBase);

            Assert.DoesNotContain(southSoldier.GetReferences("fists lv1"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.DoesNotContain(southSoldier.GetReferences("fists lv100"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.DoesNotContain(westQueen.GetReferences("fists lv1"), r => r.TargetStringId == UniversalWastelandExpansionCompat.FistsHiverWeaponId);
            Assert.False(RaceData.From(southSoldier, dbAllOff).ImmuneTo(WeatherAffecting.Gas));
            Assert.Equal(0, westPrae.GetInt("extra attack slots"));
            Assert.DoesNotContain(westQueen.GetReferences("animation files"), r => r.TargetStringId == UniversalWastelandExpansionCompat.LeisureAnimationFileId);
            Assert.False(lineagesAllOff.IsHiveStart(UniversalWastelandExpansionCompat.UweSouthernExileStartId));
            Assert.False(lineagesAllOff.IsHiveStart(HiveLineageRegistry.UweWrathOfTheFogStartId));
            foreach (string shopLineId in UniversalWastelandExpansionCompat.UweHiveShopRejectLineIds)
            {
                Assert.DoesNotContain(
                    dbAllOff.Find(shopLineId)!.GetReferences("conditions"),
                    c => string.Equals(c.TargetStringId, "50-PlayableHivers.mod", StringComparison.Ordinal));
            }

            var restoredWorker = RaceData.From(southWorker, dbAllOff);
            Assert.Equal(cleanSouthWorker.MinBlood, restoredWorker.MinBlood, precision: 2);
            Assert.Equal(cleanSouthWorker.MaxBlood, restoredWorker.MaxBlood, precision: 2);
            Assert.Equal(cleanSouthWorker.VisionRangeMult, restoredWorker.VisionRangeMult, precision: 2);
        }

        // 4. Symmetric overhaul opt-outs on non-Queen vanilla races:
        //    (a) UseUweHiveRebalance=false, UseUhmHiveRebalance=true preserves UHM's non-Queen rebalance (not reverted to cleanBase).
        //    (b) UseUhmHiveRebalance=false, UseUweHiveRebalance=true preserves UWE's non-Queen rebalance (not reverted to cleanBase).
        LoadOrderEntry[] bothOverhauls =
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
            resolved["UltimateHiveMod"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];
        var cleanSouth = RaceData.From(cleanBase.Find(HiverRaceRegistry.VanillaSouthernWorkerId)!, cleanBase);

        using (var patches = new HarmonyTestScope("ph-opt-uwe-off-uhm-on"))
        {
            var dbSymA = env.LoadWithBaseGame(bothOverhauls);
            var runSymA = CompatTestHarness.RunDataPhase(
                dbSymA,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.UseUweHiveRebalance)] = false,
                    [nameof(HiveSettings.UseUhmHiveRebalance)] = true,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runSymA, "UWE-Off-UHM-On");

            var southWorkerA = RaceData.From(dbSymA.Find(HiverRaceRegistry.SouthernWorkerId)!, dbSymA);
            Assert.NotEqual(cleanSouth.HealRate, southWorkerA.HealRate);
            Assert.True(RaceData.From(dbSymA.Find(HiverRaceRegistry.WesternQueenId)!, dbSymA).SelfHealing);
        }

        using (var patches = new HarmonyTestScope("ph-opt-uhm-off-uwe-on"))
        {
            var dbSymB = env.LoadWithBaseGame(bothOverhauls);
            var runSymB = CompatTestHarness.RunDataPhase(
                dbSymB,
                userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
                {
                    [nameof(HiveSettings.UseUweHiveRebalance)] = true,
                    [nameof(HiveSettings.UseUhmHiveRebalance)] = false,
                },
                cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runSymB, "UHM-Off-UWE-On");

            var southWorkerB = RaceData.From(dbSymB.Find(HiverRaceRegistry.SouthernWorkerId)!, dbSymB);
            Assert.Equal(35f, southWorkerB.MinBlood, precision: 2);
            Assert.NotEqual(cleanSouth.MinBlood, southWorkerB.MinBlood);
            Assert.False(RaceData.From(dbSymB.Find(HiverRaceRegistry.WesternQueenId)!, dbSymB).SelfHealing);
        }
    }

    public static TheoryData<HiveId, string> ExternalHiveDisableCases() => new()
    {
        { HiveId.Pearl, "PearlHive" },
        { HiveId.Primordial, "RadiantPrimordialHive" },
        { HiveId.Northern, "NorthernHiveRace" },
        { HiveId.Dark, "DarkHive" },
        { HiveId.Veil, "VeilHive" },
        { HiveId.Eastern, "UltimateHiveMod" },
        { HiveId.Ashland, "HiveLife" },
        { HiveId.Feral, "HiveLife" },
        { HiveId.Sandstorm, "HiveLife" },
        { HiveId.Swampland, "HiveLife" },
        { HiveId.Ashen, "AshenHive" },
        { HiveId.Visceral, "VisceralHive" },
        { HiveId.Midland, "UniversalWastelandExpansion" },
    };

    [Theory]
    [MemberData(nameof(ExternalHiveDisableCases))]
    public void ExternalHiveMasterDisableSwitchLeavesHiveLoadedButDisabledAndPreservesSiblings(
        HiveId targetHive,
        string workshopModKey)
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(workshopModKey);
        Assert.True(HiveLineageRegistry.TryGetExternalSpec(targetHive, out var spec));

        using var patches = new HarmonyTestScope($"ph-opt-disable-{targetHive}");
        var db = env.LoadWithBaseGame(
        [
            resolved[workshopModKey].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ]);

        var run = CompatTestHarness.RunDataPhase(
            db,
            userSettings: new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                [spec!.EnableSettingProperty] = false,
            },
            cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"Disable-{targetHive}");

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.True(lineages.IsHiveLoaded(targetHive), $"Expected {targetHive} to remain marked Loaded when disabled.");
        Assert.False(lineages.IsHiveEnabled(targetHive), $"Expected {targetHive} to be Disabled when {spec.EnableSettingProperty}=false.");
        Assert.Null(db.Find(spec.SpawnWorkerCharId));
        Assert.DoesNotContain(
            db.Find(CompatTestHarness.HiveExileStartId)!.GetReferences("force race"),
            r => string.Equals(r.TargetStringId, spec.SourceWorkerId, StringComparison.Ordinal));

        // Partial multi-Hive mod disable: disabling one HiveLife Hive must keep the other 3 HiveLife Hives enabled.
        if (string.Equals(workshopModKey, "HiveLife", StringComparison.Ordinal))
        {
            foreach (var sibling in new[] { HiveId.Ashland, HiveId.Feral, HiveId.Sandstorm, HiveId.Swampland })
            {
                if (sibling != targetHive)
                    Assert.True(lineages.IsHiveEnabled(sibling), $"Sibling HiveLife Hive '{sibling}' should remain enabled when '{targetHive}' is disabled.");
            }
        }

        // ApplyAvailability exposes the sub-group header without clamping unrelated persisted settings.
        var settings = new HiveSettings
        {
            UseAlternateQueenMeshes = false,
            IncludeHiveBuildingsModInHiveTech = false,
        };
        settings.ApplyAvailability(
            lineages,
            hasQueenRetexture: QueenRetexture.IsPresent(db),
            hasUnlockedSubraces: UnlockedSubraces.IsPresent(db),
            hasHivesExpanded: HivesExpanded.IsPresent(db));
        Assert.False(settings.UseAlternateQueenMeshes);
        Assert.False(settings.IncludeHiveBuildingsModInHiveTech);
    }

    public static TheoryData<HiveId, string?> AllSixteenHiveRawFoodsCases() => new()
    {
        { HiveId.Western, null },
        { HiveId.Southern, null },
        { HiveId.Deadhive, null },
        { HiveId.Pearl, "PearlHive" },
        { HiveId.Primordial, "RadiantPrimordialHive" },
        { HiveId.Northern, "NorthernHiveRace" },
        { HiveId.Dark, "DarkHive" },
        { HiveId.Veil, "VeilHive" },
        { HiveId.Eastern, "UltimateHiveMod" },
        { HiveId.Ashland, "HiveLife" },
        { HiveId.Feral, "HiveLife" },
        { HiveId.Sandstorm, "HiveLife" },
        { HiveId.Swampland, "HiveLife" },
        { HiveId.Ashen, "AshenHive" },
        { HiveId.Visceral, "VisceralHive" },
        { HiveId.Midland, "UniversalWastelandExpansion" },
    };

    [Theory]
    [MemberData(nameof(AllSixteenHiveRawFoodsCases))]
    public void PerHiveConsumeRawFoodsTogglePreservesPureFcsDefaultsWhenOffAndAddsAllRawFoodsWhenOn(
        HiveId targetHive,
        string? workshopModKey)
    {
        var env = WorkshopTestEnvironment.Current;
        var keys = workshopModKey is null
            ? new[] { "UniversalWastelandExpansion" }
            : string.Equals(workshopModKey, "UniversalWastelandExpansion", StringComparison.Ordinal)
                ? new[] { "UniversalWastelandExpansion" }
                : new[] { workshopModKey, "UniversalWastelandExpansion" };
        var resolved = env.RequireMods(keys);

        var entries = new List<LoadOrderEntry>();
        foreach (string key in keys)
            entries.Add(resolved[key].ToLoadOrderEntry());
        entries.Add(env.FreshPlayableHiversEntry);

        string settingProp = HiveLineageRegistry.ConsumeRawFoodsSettingProperty(targetHive);

        // Load a pre-EditData FCS-only snapshot to verify Off leaves every target-Hive race's FCS special food list verbatim.
        var fcsOnlyDb = env.LoadWithBaseGame(entries);

        using var patches = new HarmonyTestScope($"ph-opt-rawfoods-{targetHive}");
        var db = env.LoadWithBaseGame(entries);
        var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"RawFoodsOff-{targetHive}");

        var lineages = HiveLineageRegistry.ForDatabase(db);
        Assert.True(lineages.IsHiveEnabled(targetHive));

        var settings = new HiveSettings();
        typeof(HiveSettings).GetProperty(settingProp)!.SetValue(settings, false);
        var bridge = new SettingsBridge(settings);
        var modifierSystem = new HiverModifierSystem(db, bridge);
        using var testWorld = new MeitouTestWorld(modSystems: [modifierSystem]);

        var targetActors = new List<(string RaceId, SpawnedCharacter Actor)>();
        int idx = 0;
        foreach (string raceId in lineages.GetPlayableRaceIdsForHive(targetHive))
        {
            var actor = testWorld.SpawnPlayer(raceId, new System.Numerics.Vector3(idx++ * 2f, 0f, 0f), race: RaceData.From(db.Find(raceId)!, db));
            actor.Cold.Stats = new CharacterStats();
            targetActors.Add((raceId, actor));
        }

        var controlHive = targetHive == HiveId.Western ? HiveId.Southern : HiveId.Western;
        var controlActors = new List<(string RaceId, SpawnedCharacter Actor)>();
        foreach (string controlRaceId in lineages.GetPlayableRaceIdsForHive(controlHive))
        {
            var actor = testWorld.SpawnPlayer(controlRaceId, new System.Numerics.Vector3(idx++ * 2f, 0f, 0f), race: RaceData.From(db.Find(controlRaceId)!, db));
            actor.Cold.Stats = new CharacterStats();
            controlActors.Add((controlRaceId, actor));
        }

        modifierSystem.Ready(testWorld.World, fromSave: false);
        testWorld.RunTicks(1);

        // Target Hive (Off): every player character keeps its exact FCS-merged special food list untouched (no additions or removals).
        foreach (var (raceId, actor) in targetActors)
        {
            var expectedFcsFoods = RaceData.From(fcsOnlyDb.Find(raceId)!, fcsOnlyDb).SpecialFood
                .OrderBy(static id => id, StringComparer.Ordinal)
                .ToArray();
            var actualFoods = actor.Cold.Race!.SpecialFood
                .OrderBy(static id => id, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(expectedFcsFoods, actualFoods);
        }

        // Control Hive (Western when target != Western, else Southern; On by default) receives all vanilla & UWE raw foods live!
        foreach (var (_, actor) in controlActors)
        {
            var foods = actor.Cold.Race!.SpecialFood;
            Assert.Contains(CompatTestHarness.RawMeatId, foods);
            Assert.Contains(CompatTestHarness.FoulRawMeatId, foods);
            Assert.Contains(CompatTestHarness.HumanTeethId, foods);
            Assert.Contains("50514-Newwworld.mod", foods);
            Assert.Contains("50517-Newwworld.mod", foods);
        }
    }

    [Fact]
    public void LiveRuntimeTogglesAndApplyAvailabilityWorkEndToEndOnRealWorkshopStack()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "HivesExpanded",
            "PearlHive",
            "PearlQueenPatch",
            "PearlPraetorian",
            "UniversalWastelandExpansion",
            "UltimateHiveMod",
            "HiveBuildings");

        using var patches = new HarmonyTestScope("ph-opt-live-toggles");
        var db = env.LoadWithBaseGame(
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["PearlQueenPatch"].ToLoadOrderEntry(),
            resolved["PearlPraetorian"].ToLoadOrderEntry(),
            resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
            resolved["UltimateHiveMod"].ToLoadOrderEntry(),
            resolved["HiveBuildings"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ]);

        var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(run, "LiveToggles");

        var (settings, bridge, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);

        // 1. ApplyAvailability reflects exact loaded mods & castes.
        Assert.True(settings.HivesExpandedAvailable);
        Assert.True(settings.AnyPraetorianAvailable);
        Assert.True(settings.PearlAvailable);
        Assert.True(settings.PearlQueenAvailable);
        Assert.True(settings.PearlPraetorianAvailable);
        Assert.True(settings.UniversalWastelandExpansionAvailable);
        Assert.True(settings.UltimateHiveModAvailable);
        Assert.True(settings.HiveBuildingsAvailable);
        Assert.True(settings.DarkAvailable); // Bundled by Ultimate Hive Mod.mod
        Assert.False(settings.QueenRetextureAvailable);
        Assert.False(settings.HoserHiveBuildingsAvailable);
        Assert.False(settings.VeilAvailable);
        Assert.False(settings.AshenAvailable);
        Assert.False(settings.AshlandAvailable);

        // 2. PlayableQueens = false hides all Queens (built-in + Pearl + Midland) & Queen starts live; toggling true restores them.
        var allRacesOn = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, allRacesOn);
        Assert.Contains("10-Pearl queen patch.mod", allRacesOn);

        settings.PlayableQueens = false;
        var racesNoQueens = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, racesNoQueens);
        Assert.DoesNotContain(HiverRaceRegistry.SouthernQueenId, racesNoQueens);
        Assert.DoesNotContain(HiverRaceRegistry.DeadhiveQueenId, racesNoQueens);
        Assert.DoesNotContain("10-Pearl queen patch.mod", racesNoQueens);
        Assert.DoesNotContain(NewGameStart.LoadAll(db), s => s.Id == HiveCreationAndStartsRuntime.ExiledQueenStartId);
        Assert.DoesNotContain(NewGameStart.LoadAll(db), s => s.Id == HiveCreationAndStartsRuntime.DeadhiveQueenStartId);

        settings.PlayableQueens = true;
        Assert.Contains("10-Pearl queen patch.mod", PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId));

        // 3. PlayableHivesExpandedPraetorians = false hides all Praetorians (HE + Pearl + Midland) live; toggling true restores them.
        settings.PlayableHivesExpandedPraetorians = false;
        var racesNoPrae = PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternPraetorianId, racesNoPrae);
        Assert.DoesNotContain("10-Pearl Hive Praetorian.mod", racesNoPrae);
        Assert.DoesNotContain("5032400-Universal Wasteland Expansion.mod", racesNoPrae);
        settings.PlayableHivesExpandedPraetorians = true;
        Assert.Contains("10-Pearl Hive Praetorian.mod", PlayableRaces.Of(db).SelectMany(g => g.Races).Select(r => r.StringId));

        // 4. EnableCustomStarts & EnableAllHiversTestStart live start filtering.
        settings.EnableCustomStarts = false;
        var startsNoCustom = NewGameStart.LoadAll(db);
        Assert.DoesNotContain(startsNoCustom, s => s.Id == HiveCreationAndStartsRuntime.ExiledQueenStartId);
        Assert.DoesNotContain(startsNoCustom, s => s.Id == HiveCreationAndStartsRuntime.ExiledTroupeStartId);
        Assert.Contains(startsNoCustom, s => s.Id == CompatTestHarness.HiveExileStartId);
        settings.EnableCustomStarts = true;

        settings.EnableAllHiversTestStart = true;
        var startsWithTest = NewGameStart.LoadAll(db);
        Assert.Contains(startsWithTest, s => s.Id == AllHiversTestStart.StartId);
        var testStartRecord = db.Find(AllHiversTestStart.StartId)!;
        var testStartSquads = testStartRecord.GetReferences("squad").Select(r => r.TargetStringId).ToList();
        Assert.NotEmpty(testStartSquads);
        var testStartRaces = testStartSquads
            .SelectMany(sqId =>
            {
                var sq = db.Find(sqId)!;
                return sq.GetReferences("leader").Concat(sq.GetReferences("squad"));
            })
            .Select(r => db.Find(r.TargetStringId)!)
            .SelectMany(ch => ch.GetReferences("race").Select(rr => rr.TargetStringId))
            .ToHashSet(StringComparer.Ordinal);
        foreach (string activeRaceId in lineages.GetAllActivePlayableRaceIds())
            Assert.Contains(activeRaceId, testStartRaces);

        // 5. StarterHiveBuildingsResearch live toggle via HiverCompatNormalizationSystem (empty FCS Ref[research] -> _Default Start,
        //    and Hive Buildings unlocks on New Game whenever the finalized starting party includes a Hiver — even on non-Hiver starts).
        var allStarts = NewGameStart.LoadAll(db);
        var hiveExile = allStarts.Single(s => s.Id == CompatTestHarness.HiveExileStartId);
        var uweSouthExile = allStarts.Single(s => s.Id == UniversalWastelandExpansionCompat.UweSouthernExileStartId);

        Assert.Equal([ResearchGate.DefaultStartId], ResearchGate.StartResearch(db, hiveExile));
        Assert.DoesNotContain("1892-gamedata.base", ResearchGate.StartResearch(db, hiveExile));
        Assert.DoesNotContain("1892-gamedata.base", ResearchGate.StartResearch(db, uweSouthExile));

        var popData = Meitou.Simulation.Population.PopulationData.Create(db, []);
        settings.StarterHiveBuildingsResearch = true;
        var normHiver = new HiverCompatNormalizationSystem(popData, _ => { }, settings: bridge);
        using (var worldHiver = new MeitouTestWorld(modSystems: [normHiver]))
        {
            worldHiver.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldHiver.World.Player.InCreation = true;
            var member = worldHiver.SpawnPlayer("PearlNobody", System.Numerics.Vector3.Zero, race: new RaceData { StringId = "17-gamedata.quack", Name = "Greenlander" });
            normHiver.Ready(worldHiver.World, fromSave: false);
            member.Cold.Race = new RaceData { StringId = "5007282-Pearl Hive.mod", Name = "Pearl Hive Worker Drone" };
            worldHiver.World.Player.InCreation = false;
            normHiver.Inputs(worldHiver.World, [new Meitou.Simulation.Editing.FinishCreation { Tick = 1 }]);
            Assert.True(worldHiver.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        var normHuman = new HiverCompatNormalizationSystem(popData, _ => { }, settings: bridge);
        using (var worldHuman = new MeitouTestWorld(modSystems: [normHuman]))
        {
            worldHuman.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldHuman.SpawnPlayer("OnlyHuman", System.Numerics.Vector3.Zero, race: new RaceData { StringId = "17-gamedata.quack", Name = "Greenlander" });
            normHuman.Ready(worldHuman.World, fromSave: false);
            Assert.False(worldHuman.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }

        settings.StarterHiveBuildingsResearch = false;
        var normOff = new HiverCompatNormalizationSystem(popData, _ => { }, settings: bridge);
        using (var worldOff = new MeitouTestWorld(modSystems: [normOff]))
        {
            worldOff.World.Research.Set(db, [ResearchGate.DefaultStartId]);
            worldOff.SpawnPlayer("PearlOff", System.Numerics.Vector3.Zero, race: new RaceData { StringId = "5007282-Pearl Hive.mod", Name = "Pearl Hive Worker Drone" });
            normOff.Ready(worldOff.World, fromSave: false);
            Assert.False(worldOff.World.Research.IsDone(HiveBlueprintIds.ResearchId));
        }
        settings.StarterHiveBuildingsResearch = true;

        // 6. Per-Hive AcidImmunity live toggle via HiverModifierSystem (ModifierTable, player-only).
        var pearlWorkerData = RaceData.From(db.Find("5007282-Pearl Hive.mod")!, db);
        var southWorkerData = RaceData.From(db.Find(HiverRaceRegistry.SouthernWorkerId)!, db);
        var modifierSystem = new HiverModifierSystem(db, bridge);
        using (var modWorld = new MeitouTestWorld(modSystems: [modifierSystem]))
        {
            var pearlPlayer = modWorld.SpawnPlayer("Pearl", System.Numerics.Vector3.Zero, race: pearlWorkerData);
            pearlPlayer.Cold.Stats = new CharacterStats();
            var southPlayer = modWorld.SpawnPlayer("South", new System.Numerics.Vector3(2f, 0f, 0f), race: southWorkerData);
            southPlayer.Cold.Stats = new CharacterStats();
            var pearlWildNpc = modWorld.SpawnNpc("Wild Pearl", new System.Numerics.Vector3(10f, 0f, 0f));
            pearlWildNpc.Cold.Race = pearlWorkerData;
            pearlWildNpc.Cold.Stats = new CharacterStats();

            modifierSystem.Ready(modWorld.World, fromSave: false);
            modWorld.RunTicks(1);
            Assert.True(pearlPlayer.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(southPlayer.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));

            settings.PearlAcidImmunity = false;
            modWorld.RunTicks(2);
            Assert.False(pearlPlayer.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(southPlayer.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
            Assert.True(pearlWildNpc.Cold.Race!.ImmuneTo(WeatherAffecting.Acid));

            settings.PearlAcidImmunity = true;
            modWorld.RunTicks(2);
            Assert.True(pearlPlayer.Cold.Race.ImmuneTo(WeatherAffecting.Acid));
        }

        // 7. StandardizeHiverRaceNames live toggle via TryApplyToEditorBindings (On vs Off).
        var stdOnBindings = new Meitou.Data.Ui.UiBindings();
        stdOnBindings.Text["RaceText"] = "RawPearlGroup";
        stdOnBindings.Text["SubRaceText"] = "RawPearlQueen";
        settings.StandardizeHiverRaceNames = true;
        Assert.True(HiveCreationNameStandardizer.TryApplyToEditorBindings(
            stdOnBindings,
            Meitou.Simulation.Editing.EditKind.Creation,
            db,
            "10-Pearl queen patch.mod",
            bridge,
            PlayableHiversTranslator.English));
        Assert.Equal("Pearl Hive", stdOnBindings.Text["RaceText"]);
        Assert.Equal("Pearl Hive Queen", stdOnBindings.Text["SubRaceText"]);

        var stdOffBindings = new Meitou.Data.Ui.UiBindings();
        stdOffBindings.Text["RaceText"] = "RawPearlGroup";
        stdOffBindings.Text["SubRaceText"] = "RawPearlQueen";
        settings.StandardizeHiverRaceNames = false;
        Assert.False(HiveCreationNameStandardizer.TryApplyToEditorBindings(
            stdOffBindings,
            Meitou.Simulation.Editing.EditKind.Creation,
            db,
            "10-Pearl queen patch.mod",
            bridge,
            PlayableHiversTranslator.English));
        Assert.Equal("RawPearlGroup", stdOffBindings.Text["RaceText"]);
        Assert.Equal("RawPearlQueen", stdOffBindings.Text["SubRaceText"]);
        settings.StandardizeHiverRaceNames = true;
    }

    [Fact]
    public void SweepFixesHoldOnRealWorkshopMods()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "AnimationCollectionPack",
            "UltimateHiveMod",
            "QueenRetexture",
            "HiveLife",
            "DarkHive",
            "PearlHive",
            "PearlQueenPatch",
            "PearlPraetorian",
            "VisceralHive");

        // 1. Standalone UHM (no HE/UWE): registers 1535109/1535117/1535116, preserves Northern Titan 275 HP,
        //    and includes UHM-unlocked Pearl Hive Executor (5007342) in playable lists.
        {
            var dbUhm = env.LoadWithBaseGame([resolved["UltimateHiveMod"].ToLoadOrderEntry(), env.FreshPlayableHiversEntry]);
            var runUhm = CompatTestHarness.RunDataPhase(dbUhm, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runUhm, "StandaloneUhmSweep");

            Assert.True(HivesExpanded.IsPresent(dbUhm));
            var lineages = HiveLineageRegistry.ForDatabase(dbUhm);
            Assert.True(lineages.HasPraetorian(HiveId.Western));
            Assert.True(lineages.HasPraetorian(HiveId.Southern));
            Assert.True(lineages.HasPraetorian(HiveId.Deadhive));
            Assert.Equal("Dead Hive Praetorian", dbUhm.Find(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId)!.Name);
            Assert.Contains(HiveLineageRegistry.PearlExecutorRaceId, lineages.GetAllActivePlayableRaceIds());
            Assert.Equal((int)StatsEnumerated.HiveMedic, dbUhm.Find("5007287-Dark Hive.mod")!.GetInt("heal stat", -1));

            var titanAnatomy = dbUhm.Find("22-Ultimate Hive Mod.mod")!.GetReferences("combat anatomy").ToDictionary(r => r.TargetStringId, r => r.Values.Value1);
            Assert.All(titanAnatomy.Values, hp => Assert.Equal(275, hp));
        }

        // 2. ACP + UHM + QueenRetexture + HiveLife + Pearl + Visceral: ACP armor overrides Off (default) vs On,
        //    QUEENIE! gated with DC 400002 + DC 400000, HiveLife Ashland/Swampland/Sandstorm recruitment, Pearl start.
        LoadOrderEntry[] combined =
        [
            resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
            resolved["UltimateHiveMod"].ToLoadOrderEntry(),
            resolved["QueenRetexture"].ToLoadOrderEntry(),
            resolved["HiveLife"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["PearlQueenPatch"].ToLoadOrderEntry(),
            resolved["PearlPraetorian"].ToLoadOrderEntry(),
            resolved["VisceralHive"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ];

        {
            var dbOff = env.LoadWithBaseGame(combined);
            var runOff = CompatTestHarness.RunDataPhase(dbOff, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOff, "AcpOverridesOff");

            var westQueen = dbOff.Find(HiverRaceRegistry.WesternQueenId)!;
            var viscQueen = dbOff.Find("99-Ashen_Hive.mod")!;
            var prince = dbOff.Find(HiveLineageRegistry.VanillaHivePrinceId)!;

            // Default Off: ACP overrides reverted
            Assert.False(RaceLimiter.Allows(dbOff.Find("88-Ultimate Hive Mod.mod")!, prince));
            Assert.False(RaceLimiter.Allows(dbOff.Find("88-Ultimate Hive Mod.mod")!, westQueen));
            Assert.False(RaceLimiter.Allows(dbOff.Find("1535110-Hiver_Expansion.mod")!, westQueen));
            Assert.False(RaceLimiter.Allows(dbOff.Find("1535110-Hiver_Expansion.mod")!, viscQueen));
            Assert.False(RaceLimiter.Allows(dbOff.Find("1535112-Hiver_Expansion.mod")!, westQueen));
            // Queens unlock head slot only for explicit Queen/AllHiver headgear (Hiver Shell here), staying excluded from human Zukin.
            Assert.False(RaceLimiter.Allows(dbOff.Find("2228-chris_r.mod")!, westQueen));
            Assert.False(RaceLimiter.Allows(dbOff.Find("2228-chris_r.mod")!, viscQueen));

            // QueenRetexture QUEENIE! gated to Queen caste + trade allowed
            var queenie = dbOff.Find("4999116-QueenRetexture.mod")!;
            Assert.Contains(queenie.GetReferences("conditions"), r => r.TargetStringId == DialogueCompat.TargetIsHiveQueenConditionId && r.Values.Value0 == 1);
            Assert.Contains(queenie.GetReferences("conditions"), r => r.TargetStringId == "50-PlayableHivers.mod" && r.Values.Value0 == 0);
            Assert.Contains(queenie.GetReferences("target race"), r => r.TargetStringId == HiverRaceRegistry.WesternQueenId);

            // HiveLife Ashland/Swampland/Sandstorm generic recruitment attached
            Assert.Contains(dbOff.Find("5007390-ashketchumfrompallettown.mod")!.GetReferences("dialogue"), r => r.TargetStringId == "79-PlayableHivers.mod");
            Assert.Contains(dbOff.Find("5007385-shrek.mod")!.GetReferences("dialogue"), r => r.TargetStringId == "79-PlayableHivers.mod");
            Assert.Contains(dbOff.Find("5007329-this sucks.mod")!.GetReferences("dialogue"), r => r.TargetStringId == "79-PlayableHivers.mod");

            // Pearl Hive Wanderers includes Pearl Queen & Pearl Praetorian
            var pearlForceRaces = dbOff.Find("5007294-Pearl Hive.mod")!.GetReferences("force race").Select(r => r.TargetStringId).ToHashSet();
            Assert.Contains("10-Pearl queen patch.mod", pearlForceRaces);
            Assert.Contains("10-Pearl Hive Praetorian.mod", pearlForceRaces);
        }

        {
            var dbOn = env.LoadWithBaseGame(combined);
            var runOn = CompatTestHarness.RunDataPhase(
                dbOn,
                userSettings: new Dictionary<string, bool> { [nameof(HiveSettings.UseAcpArmourOverrides)] = true },
                cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runOn, "AcpOverridesOn");

            var westQueen = dbOn.Find(HiverRaceRegistry.WesternQueenId)!;
            var viscQueen = dbOn.Find("99-Ashen_Hive.mod")!;
            var prince = dbOn.Find(HiveLineageRegistry.VanillaHivePrinceId)!;

            // Opt-in On: ACP overrides preserved and extended uniformly to Visceral Queen (99)
            Assert.True(RaceLimiter.Allows(dbOn.Find("88-Ultimate Hive Mod.mod")!, prince));
            Assert.True(RaceLimiter.Allows(dbOn.Find("88-Ultimate Hive Mod.mod")!, viscQueen));
            Assert.True(RaceLimiter.Allows(dbOn.Find("1535110-Hiver_Expansion.mod")!, westQueen));
            Assert.True(RaceLimiter.Allows(dbOn.Find("1535110-Hiver_Expansion.mod")!, viscQueen));
            Assert.True(RaceLimiter.Allows(dbOn.Find("1535112-Hiver_Expansion.mod")!, viscQueen));
            Assert.False(RaceLimiter.Allows(dbOn.Find("2228-chris_r.mod")!, westQueen));
            Assert.False(RaceLimiter.Allows(dbOn.Find("2228-chris_r.mod")!, viscQueen));
        }
    }
}
