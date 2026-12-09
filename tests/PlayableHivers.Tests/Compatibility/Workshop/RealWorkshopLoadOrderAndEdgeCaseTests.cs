using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility.Workshop;

/// <summary>
/// High-value adversarial multi-mod real-Workshop load-order and edge-case scenarios exercising real binary
/// <c>.mod</c> files with real Harmony patches, live <see cref="SettingsBridge"/>, and deep field-level
/// <see cref="DatabaseParitySnapshot"/> parity:
/// <list type="bullet">
///   <item>ACP / Juryrigged phantom-stub isolation, <c>[PH, ACP]</c>, <c>ACP -> UWE/UHM</c>, and misorder detection.</item>
///   <item>Interleaved <c>UWE</c>/<c>UHM</c>/<c>PH</c> 5-order deep parity and <c>UWE</c>-without-<c>HivesExpanded</c> bundled Praetorian fallback.</item>
///   <item>Companion patches loaded BEFORE parent mods and orphan companion patches loaded ALONE.</item>
///   <item>3-way &amp; 2-way Northern chains, Pearl with &amp; without Praetorian patch (Executor retention), case-sensitive Ashen vs Visceral in both orders, and HiveBuildings edge cases.</item>
///   <item>Mid-campaign removal recovery with real phantom stubs AND active-mod negative controls.</item>
///   <item>Dialogue recruitment guards protecting real Workshop unique/named/trader/diplomat NPCs.</item>
///   <item>27-mod mega-stack deep parity (early vs late PH) AND clean 25-mod single-unlocker mega-stack full-group reachability for every active Hiver race.</item>
/// </list>
/// </summary>
[Collection("HarmonyTests")]
[Trait("Category", "WorkshopCompat")]
public sealed class RealWorkshopLoadOrderAndEdgeCaseTests
{
    const string GenericHiveRecruitDialogueId = "79-PlayableHivers.mod";

    [Fact]
    public void AcpAndJuryriggedIsolatePhantomStubsExposeAllQueensInWanderingTraderAndWarnOnMisorder()
    {
        var env = WorkshopTestEnvironment.Current;
        var stack = WorkshopTestEnvironment.GetStack("AcpJuryriggedCore");
        var resolved = env.RequireMods([.. stack.RequiredMods, "DarkHive", "UniversalWastelandExpansion", "UltimateHiveMod"]);

        // 1. ACP + Juryrigged + PlayableHivers ALONE: zero false positives despite ~1,882 real ACP phantom stubs.
        using (var patches = new HarmonyTestScope("ph-workshop-acp-solo"))
        {
            var dbSolo = env.LoadWithBaseGame(
            [
                resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
                resolved["JuryriggedAllRaces"].ToLoadOrderEntry(),
            ]);

            var runSolo = CompatTestHarness.RunDataPhase(dbSolo, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runSolo, "ACP-Solo");

            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, dbSolo);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(dbSolo, lineages, "ACP-Solo");

            Assert.False(QueenRetexture.IsPresent(dbSolo));
            Assert.False(HivesExpanded.IsPresent(dbSolo));
            Assert.False(BuildingModsCompat.IsHiveBuildingsPresent(dbSolo));
            foreach (var spec in HiveLineageRegistry.ExternalSpecs)
                Assert.False(lineages.IsHiveEnabled(spec.Hive), $"ACP/Juryrigged falsely enabled '{spec.Hive}'.");

            // Explicit PH Queens inherit real ACP animation files from vanilla 57335-Newwworld.mod.
            var vanillaQueenAnims = dbSolo.Find(HiverRaceRegistry.VanillaHiveQueenId)!
                .GetReferences("animation files")
                .Select(r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);
            Assert.NotEmpty(vanillaQueenAnims);
            foreach (string queenId in new[]
            {
                HiverRaceRegistry.WesternQueenId,
                HiverRaceRegistry.SouthernQueenId,
                HiverRaceRegistry.DeadhiveQueenId,
            })
            {
                var queenAnims = dbSolo.Find(queenId)!.GetReferences("animation files").Select(r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
                Assert.True(vanillaQueenAnims.IsSubsetOf(queenAnims), $"Queen {queenId} missed inherited ACP animations.");
            }

            // Real Harmony-patched PlayableRaces.Of(dbSolo): preserves non-Hiver unlocks (Cannibal) with zero Hiver duplicates.
            var filteredSolo = PlayableRaces.Of(dbSolo);
            var soloRaces = filteredSolo.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
            Assert.Equal(soloRaces.Count, soloRaces.Distinct(StringComparer.Ordinal).Count());
            Assert.Contains("17946-stick_people.mod", soloRaces);
        }

        // 2. [PlayableHivers, ACP] and ACP -> UWE / UHM -> PH stay clean and valid.
        using (var patches = new HarmonyTestScope("ph-workshop-ph-before-acp"))
        {
            var dbPhBeforeAcp = env.LoadWithBaseGame(
            [
                env.FreshPlayableHiversEntry,
                resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
            ]);
            var run = CompatTestHarness.RunDataPhase(dbPhBeforeAcp, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, "PH-before-ACP");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, dbPhBeforeAcp);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(dbPhBeforeAcp, lineages, "PH-before-ACP");
        }

        foreach (string overhaulKey in new[] { "UniversalWastelandExpansion", "UltimateHiveMod" })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-acp-{overhaulKey}");
            var db = env.LoadWithBaseGame(
            [
                resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
                resolved[overhaulKey].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
            ]);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"ACP-{overhaulKey}");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"ACP-{overhaulKey}");
        }

        // 3. Full ACP + QueenRetexture + HiveProsthetics + HivesExpanded + JHM + PH + Juryrigged across both QR orders.
        //    Uses REAL patched PlayableRaces.Of(db, forceRace) (correct production order!) and deep DatabaseParitySnapshot.
        DatabaseParitySnapshot? snapshotQrBefore = null;
        DatabaseParitySnapshot? snapshotQrAfter = null;
        HashSet<string>? wanderingTraderRacesQrBefore = null;
        HashSet<string>? wanderingTraderRacesQrAfter = null;

        foreach (bool qrBeforePh in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-acp-qr-{qrBeforePh}");
            var entries = new List<LoadOrderEntry> { resolved["AnimationCollectionPack"].ToLoadOrderEntry() };
            if (qrBeforePh)
            {
                entries.Add(resolved["QueenRetexture"].ToLoadOrderEntry());
                entries.Add(resolved["HiveProsthetics"].ToLoadOrderEntry());
                entries.Add(resolved["HivesExpanded"].ToLoadOrderEntry());
                entries.Add(resolved["JustAHiverMod"].ToLoadOrderEntry());
                entries.Add(env.FreshPlayableHiversEntry);
            }
            else
            {
                entries.Add(resolved["HiveProsthetics"].ToLoadOrderEntry());
                entries.Add(resolved["HivesExpanded"].ToLoadOrderEntry());
                entries.Add(resolved["JustAHiverMod"].ToLoadOrderEntry());
                entries.Add(env.FreshPlayableHiversEntry);
                entries.Add(resolved["QueenRetexture"].ToLoadOrderEntry());
            }

            entries.Add(resolved["JuryriggedAllRaces"].ToLoadOrderEntry());

            var db = env.LoadWithBaseGame(entries);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"ACP-QR-{qrBeforePh}");

            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"ACP-QR-{qrBeforePh}");

            // Wandering Trader (1994-gamedata.base): real patched PlayableRaces.Of(db, forceRace) exposes all 3 Queens without duplicates.
            var wanderingTrader = db.Find("1994-gamedata.base")!;
            var forceRace = wanderingTrader.GetReferences("force race").Select(r => r.TargetStringId).ToArray();
            var filtered = PlayableRaces.Of(db, forceRace);

            Assert.DoesNotContain(filtered, g => string.Equals(g.Group.StringId, "1535103-QueenRetexture.mod", StringComparison.Ordinal));
            var allRaceIds = filtered.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
            Assert.Equal(allRaceIds.Count, allRaceIds.Distinct(StringComparer.Ordinal).Count());

            var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(filtered);
            Assert.Equal(reachable, WorkshopTestEnvironment.SimulateEditorReachableRaceIdsBackward(filtered));
            Assert.Contains(HiverRaceRegistry.WesternQueenId, reachable);
            Assert.Contains(HiverRaceRegistry.SouthernQueenId, reachable);
            Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, reachable);

            // Real Hiver Shell (1532526) unlocks Soldier headgear while keeping vanilla normal helmets excluded.
            var hiverShell = db.Find(CompatRaceMechanics.HiverShellId)!;
            var vanillaHelmet = db.Find(WorkshopParityAssertions.RealHumanHelmetId)!;
            var southernSoldier = db.Find(HiverRaceRegistry.SouthernSoldierId)!;
            Assert.True(RaceLimiter.Allows(hiverShell, southernSoldier));
            Assert.False(RaceLimiter.Allows(vanillaHelmet, southernSoldier));

            var snapshot = WorkshopParityAssertions.CaptureSnapshot(db, lineages);
            if (qrBeforePh)
            {
                snapshotQrBefore = snapshot;
                wanderingTraderRacesQrBefore = reachable;
            }
            else
            {
                snapshotQrAfter = snapshot;
                wanderingTraderRacesQrAfter = reachable;
            }
        }

        WorkshopParityAssertions.AssertSnapshotsEqual(snapshotQrBefore!, snapshotQrAfter!, "ACP+QR Before vs After PH");
        Assert.Equal(wanderingTraderRacesQrBefore, wanderingTraderRacesQrAfter);

        // 4. Deliberate misorders: race mods (HE + DarkHive, or QueenRetexture -> PH) loaded ABOVE ACP trigger actionable errors & warnings.
        foreach (var (label, misorderedEntries) in new (string, LoadOrderEntry[])[]
        {
            (
                "HE+Dark-before-ACP",
                [
                    resolved["HivesExpanded"].ToLoadOrderEntry(),
                    resolved["DarkHive"].ToLoadOrderEntry(),
                    resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
                    env.FreshPlayableHiversEntry,
                ]),
            (
                "QR-PH-before-ACP",
                [
                    resolved["QueenRetexture"].ToLoadOrderEntry(),
                    env.FreshPlayableHiversEntry,
                    resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
                ]),
        })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-acp-misorder-{label}");
            var dbMisordered = env.LoadWithBaseGame(misorderedEntries);
            var runMisordered = CompatTestHarness.RunDataPhase(dbMisordered, cleanBase: env.CleanBaseDatabase);
            Assert.Contains(runMisordered.Errors, e => e.Contains("Animation - Collection Pack.mod", StringComparison.Ordinal));
            Assert.Contains(
                HiveLineageRegistry.ForDatabase(dbMisordered).GetIncompatibleWarnings(),
                w => w.Contains("Animation - Collection Pack.mod", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void UweAndUhmOverhaulPairMaintainsDeepParityAcrossFiveInterleavedOrdersAndWithoutHivesExpanded()
    {
        var env = WorkshopTestEnvironment.Current;
        var stack = WorkshopTestEnvironment.GetStack("UweUhmOverhaulPair");
        var resolved = env.RequireMods([.. stack.RequiredMods]);
        var cleanBase = env.CleanBaseDatabase!;

        var he = resolved["HivesExpanded"].ToLoadOrderEntry();
        var jhm = resolved["JustAHiverMod"].ToLoadOrderEntry();
        var pf = resolved["PraetorianFix"].ToLoadOrderEntry();
        var uwe = resolved["UniversalWastelandExpansion"].ToLoadOrderEntry();
        var uhm = resolved["UltimateHiveMod"].ToLoadOrderEntry();
        var ph = env.FreshPlayableHiversEntry;

        // 1. Five interleaved load orders:
        //    - Same third-party overhaul order (UWE->UHM) with PH at bottom, middle, or top -> exact deep DatabaseParitySnapshot equality!
        //    - Reversed overhaul order (UHM->UWE) with PH at bottom or middle -> exact deep parity with each other, plus identical
        //      Playable Hivers invariants (EnabledHives, ReachableCreationRaces, BirthTemplates, EquipmentMatrix, DialogueGroups,
        //      UHM Praetorian HP, and UWE extra attack slots) against UWE->UHM (direct stat rebalance respects Kenshi's last-overhaul-wins order).
        var uweFirstOrders = new (string Label, LoadOrderEntry[] Entries)[]
        {
            ("UWE-UHM-PH", [he, jhm, pf, uwe, uhm, ph]),
            ("UWE-PH-UHM", [he, jhm, pf, uwe, ph, uhm]),
            ("PH-first-UWE-UHM", [ph, he, jhm, pf, uwe, uhm]),
        };
        var uhmFirstOrders = new (string Label, LoadOrderEntry[] Entries)[]
        {
            ("UHM-UWE-PH", [he, jhm, pf, uhm, uwe, ph]),
            ("UHM-PH-UWE", [he, jhm, pf, uhm, ph, uwe]),
        };

        (DatabaseParitySnapshot Snapshot, HashSet<string> Reachable) RunUweUhmPermutation(string label, LoadOrderEntry[] entries)
        {
            using var patches = new HarmonyTestScope($"ph-workshop-uwe-uhm-{label}");
            var db = env.LoadWithBaseGame(entries);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"UWE+UHM:{label}");

            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"UWE+UHM:{label}");

            Assert.Equal(2, db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetInt("extra attack slots"));
            Assert.Equal(2, db.Find(HiverRaceRegistry.SouthernPraetorianId)!.GetInt("extra attack slots"));
            Assert.Equal(2, db.Find(HiverRaceRegistry.DeadhivePraetorianId)!.GetInt("extra attack slots"));

            var filtered = PlayableRaces.Of(db);
            var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(filtered);
            Assert.Equal(reachable, WorkshopTestEnvironment.SimulateEditorReachableRaceIdsBackward(filtered));

            return (WorkshopParityAssertions.CaptureSnapshot(db, lineages), reachable);
        }

        var uweFirstBase = RunUweUhmPermutation(uweFirstOrders[0].Label, uweFirstOrders[0].Entries);
        foreach (var (label, entries) in uweFirstOrders.Skip(1))
        {
            var cur = RunUweUhmPermutation(label, entries);
            WorkshopParityAssertions.AssertSnapshotsEqual(uweFirstBase.Snapshot, cur.Snapshot, $"UWE->UHM baseline vs {label}");
            Assert.Equal(uweFirstBase.Reachable, cur.Reachable);
        }

        var uhmFirstBase = RunUweUhmPermutation(uhmFirstOrders[0].Label, uhmFirstOrders[0].Entries);
        foreach (var (label, entries) in uhmFirstOrders.Skip(1))
        {
            var cur = RunUweUhmPermutation(label, entries);
            WorkshopParityAssertions.AssertSnapshotsEqual(uhmFirstBase.Snapshot, cur.Snapshot, $"UHM->UWE baseline vs {label}");
            Assert.Equal(uhmFirstBase.Reachable, cur.Reachable);
        }

        // Cross-overhaul order invariance on all Playable Hivers-owned invariants:
        Assert.Equal(uweFirstBase.Snapshot.EnabledHives, uhmFirstBase.Snapshot.EnabledHives);
        Assert.Equal(uweFirstBase.Reachable, uhmFirstBase.Reachable);
        Assert.Equal(uweFirstBase.Snapshot.BirthTemplates, uhmFirstBase.Snapshot.BirthTemplates);
        Assert.Equal(uweFirstBase.Snapshot.RaceGroups, uhmFirstBase.Snapshot.RaceGroups);
        Assert.Equal(uweFirstBase.Snapshot.HiveTechBuildings, uhmFirstBase.Snapshot.HiveTechBuildings);
        Assert.Equal(uweFirstBase.Snapshot.EquipmentMatrix, uhmFirstBase.Snapshot.EquipmentMatrix);
        Assert.Equal(uweFirstBase.Snapshot.DialogueGroups, uhmFirstBase.Snapshot.DialogueGroups);

        // 2. HivesExpanded ABSENT + UWE PRESENT + PraetorianFix + UHM (bundled UWE Praetorian fallback) in both overhaul orders.
        DatabaseParitySnapshot? noHeUweFirst = null;
        DatabaseParitySnapshot? noHeUhmFirst = null;

        foreach (bool uweFirst in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-uwe-no-he-{uweFirst}");
            LoadOrderEntry[] entries = uweFirst
                ? [uwe, pf, uhm, ph]
                : [uhm, uwe, pf, ph];

            var db = env.LoadWithBaseGame(entries);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"UWE-NoHE-uweFirst={uweFirst}");

            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"UWE-NoHE-uweFirst={uweFirst}");

            Assert.True(lineages.HasPraetorian(HiveId.Western));
            Assert.True(lineages.HasPraetorian(HiveId.Southern));
            Assert.True(lineages.HasPraetorian(HiveId.Deadhive));
            Assert.Equal(2, db.Find(HiverRaceRegistry.WesternPraetorianId)!.GetInt("extra attack slots"));
            Assert.Contains("fixed_prae.bod2", db.Find(HivesExpanded.WesternPraetorianSpawnCharId)!.GetPath("body"), StringComparison.OrdinalIgnoreCase);

            var snapshot = WorkshopParityAssertions.CaptureSnapshot(db, lineages);
            if (uweFirst)
                noHeUweFirst = snapshot;
            else
                noHeUhmFirst = snapshot;
        }

        Assert.Equal(noHeUweFirst!.EnabledHives, noHeUhmFirst!.EnabledHives);
        Assert.Equal(noHeUweFirst.BirthTemplates, noHeUhmFirst.BirthTemplates);
        Assert.Equal(noHeUweFirst.EquipmentMatrix, noHeUhmFirst.EquipmentMatrix);
        Assert.Equal(noHeUweFirst.DialogueGroups, noHeUhmFirst.DialogueGroups);
    }

    [Fact]
    public void CompanionPatchesBeforeParentAndOrphanCompanionsReconcileSafelyAndConsistently()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "HivesExpanded",
            "PraetorianFix",
            "PearlHive",
            "PearlQueenPatch",
            "PearlPraetorian",
            "NorthernHiveRace",
            "NorthernHivePraetorian",
            "VeilHive",
            "VeilHivePraetorian",
            "RadiantPrimordialHive",
            "RadiantPrimordialPraetorian");
        var ph = env.FreshPlayableHiversEntry;

        // 1. Companion patches loaded BEFORE their parent mod vs normal order (plus interleaved PH):
        var companionPairs = new (string Label, LoadOrderEntry[] Normal, LoadOrderEntry[] Reversed, LoadOrderEntry[] Interleaved)[]
        {
            (
                "PraetorianFix+HE",
                [resolved["HivesExpanded"].ToLoadOrderEntry(), resolved["PraetorianFix"].ToLoadOrderEntry(), ph],
                [resolved["PraetorianFix"].ToLoadOrderEntry(), resolved["HivesExpanded"].ToLoadOrderEntry(), ph],
                [resolved["HivesExpanded"].ToLoadOrderEntry(), ph, resolved["PraetorianFix"].ToLoadOrderEntry()]),
            (
                "PearlCompanions+Pearl",
                [resolved["PearlHive"].ToLoadOrderEntry(), resolved["PearlQueenPatch"].ToLoadOrderEntry(), resolved["PearlPraetorian"].ToLoadOrderEntry(), ph],
                [resolved["PearlQueenPatch"].ToLoadOrderEntry(), resolved["PearlPraetorian"].ToLoadOrderEntry(), resolved["PearlHive"].ToLoadOrderEntry(), ph],
                [resolved["PearlHive"].ToLoadOrderEntry(), ph, resolved["PearlQueenPatch"].ToLoadOrderEntry(), resolved["PearlPraetorian"].ToLoadOrderEntry()]),
            (
                "NorthernPrae+Northern",
                [resolved["NorthernHiveRace"].ToLoadOrderEntry(), resolved["NorthernHivePraetorian"].ToLoadOrderEntry(), ph],
                [resolved["NorthernHivePraetorian"].ToLoadOrderEntry(), resolved["NorthernHiveRace"].ToLoadOrderEntry(), ph],
                [resolved["NorthernHiveRace"].ToLoadOrderEntry(), ph, resolved["NorthernHivePraetorian"].ToLoadOrderEntry()]),
            (
                "VeilPrae+Veil",
                [resolved["VeilHive"].ToLoadOrderEntry(), resolved["VeilHivePraetorian"].ToLoadOrderEntry(), ph],
                [resolved["VeilHivePraetorian"].ToLoadOrderEntry(), resolved["VeilHive"].ToLoadOrderEntry(), ph],
                [resolved["VeilHive"].ToLoadOrderEntry(), ph, resolved["VeilHivePraetorian"].ToLoadOrderEntry()]),
            (
                "PrimordialPrae+Primordial",
                [resolved["RadiantPrimordialHive"].ToLoadOrderEntry(), resolved["RadiantPrimordialPraetorian"].ToLoadOrderEntry(), ph],
                [resolved["RadiantPrimordialPraetorian"].ToLoadOrderEntry(), resolved["RadiantPrimordialHive"].ToLoadOrderEntry(), ph],
                [resolved["RadiantPrimordialHive"].ToLoadOrderEntry(), ph, resolved["RadiantPrimordialPraetorian"].ToLoadOrderEntry()]),
        };

        foreach (var (label, normal, reversed, interleaved) in companionPairs)
        {
            DatabaseParitySnapshot RunOrder(string tag, LoadOrderEntry[] entries)
            {
                using var patches = new HarmonyTestScope($"ph-workshop-comp-{label}-{tag}");
                var db = env.LoadWithBaseGame(entries);
                var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
                WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"{label}:{tag}");
                var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
                WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"{label}:{tag}");
                return WorkshopParityAssertions.CaptureSnapshot(db, lineages);
            }

            var normalSnap = RunOrder("normal", normal);
            var reversedSnap = RunOrder("reversed", reversed);
            var interleavedSnap = RunOrder("interleaved", interleaved);

            WorkshopParityAssertions.AssertSnapshotsEqual(normalSnap, reversedSnap, $"{label} normal vs companion-before-parent");
            WorkshopParityAssertions.AssertSnapshotsEqual(normalSnap, interleavedSnap, $"{label} normal vs interleaved-PH");
        }

        // 2. Orphan companion patches loaded ALONE (without parent mod): zero errors, zero issues, no phantom parent Hives enabled.
        foreach (string orphanKey in new[]
        {
            "PraetorianFix",
            "PearlQueenPatch",
            "PearlPraetorian",
            "NorthernHivePraetorian",
            "VeilHivePraetorian",
            "RadiantPrimordialPraetorian",
        })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-orphan-{orphanKey}");
            var db = env.LoadWithBaseGame([resolved[orphanKey].ToLoadOrderEntry(), ph]);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"Orphan:{orphanKey}");

            var (settings, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"Orphan:{orphanKey}");

            var enabled = HiveLineageRegistry.AllHives.Where(lineages.IsHiveEnabled).ToHashSet();
            Assert.Equal([HiveId.Western, HiveId.Southern, HiveId.Deadhive], enabled);
            if (string.Equals(orphanKey, "PraetorianFix", StringComparison.Ordinal))
                Assert.False(settings.ShowPraetorianFixBodyMorph);
        }
    }

    [Fact]
    public void MultiProviderChainsPartialOverlapsCaseSensitiveFilenamesAndBuildingModsReconcileCleanly()
    {
        var env = WorkshopTestEnvironment.Current;
        string[] allStackKeys =
        [
            .. WorkshopTestEnvironment.GetStack("NorthernThreeWay").RequiredMods,
            .. WorkshopTestEnvironment.GetStack("PearlFullChain").RequiredMods,
            .. WorkshopTestEnvironment.GetStack("AshenVisceralHiveLife").RequiredMods,
            .. WorkshopTestEnvironment.GetStack("HiveBuildingsPair").RequiredMods,
        ];
        var resolved = env.RequireMods(allStackKeys);
        var ph = env.FreshPlayableHiversEntry;

        // 1. 3-way Northern chain (Standalone > UWE > UHM) in both reversed orders with deep parity.
        DatabaseParitySnapshot? north3StandaloneFirst = null;
        DatabaseParitySnapshot? north3UhmFirst = null;
        foreach (bool standaloneFirst in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-north3-{standaloneFirst}");
            LoadOrderEntry[] entries = standaloneFirst
                ?
                [
                    resolved["NorthernHiveRace"].ToLoadOrderEntry(),
                    resolved["NorthernHivePraetorian"].ToLoadOrderEntry(),
                    resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
                    resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                    ph,
                ]
                :
                [
                    resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                    resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
                    resolved["NorthernHiveRace"].ToLoadOrderEntry(),
                    resolved["NorthernHivePraetorian"].ToLoadOrderEntry(),
                    ph,
                ];

            var db = env.LoadWithBaseGame(entries);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"North3-{standaloneFirst}");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"North3-{standaloneFirst}");

            var filtered = PlayableRaces.Of(db);
            var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(filtered);
            Assert.Contains("11-Northern Hive Race.mod", reachable);
            Assert.Contains("10-Northern Hive Race Praetorian.mod", reachable);
            Assert.DoesNotContain(filtered, g => string.Equals(g.Group.StringId, "5007825-Universal Wasteland Expansion.mod", StringComparison.Ordinal));
            Assert.DoesNotContain(filtered, g => string.Equals(g.Group.StringId, "23-Ultimate Hive Mod.mod", StringComparison.Ordinal));

            var snap = WorkshopParityAssertions.CaptureSnapshot(db, lineages);
            if (standaloneFirst)
                north3StandaloneFirst = snap;
            else
                north3UhmFirst = snap;
        }

        Assert.Equal(north3StandaloneFirst!.EnabledHives, north3UhmFirst!.EnabledHives);
        Assert.Equal(north3StandaloneFirst.BirthTemplates, north3UhmFirst.BirthTemplates);
        Assert.Equal(north3StandaloneFirst.RaceGroups, north3UhmFirst.RaceGroups);
        Assert.Equal(north3StandaloneFirst.EquipmentMatrix, north3UhmFirst.EquipmentMatrix);
        Assert.Equal(north3StandaloneFirst.DialogueGroups, north3UhmFirst.DialogueGroups);

        // 2. 2-way Northern (UWE > UHM without standalone) AND Standalone Northern + UWE + UHM without Northern Praetorian patch.
        using (var patches = new HarmonyTestScope("ph-workshop-north2-uwe-uhm"))
        {
            var db = env.LoadWithBaseGame(
            [
                resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
                ph,
            ]);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, "North2-UWE-UHM");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, "North2-UWE-UHM");

            var filtered = PlayableRaces.Of(db);
            var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(filtered);
            Assert.Contains("1531909-Northern Hivers.mod", reachable);
            Assert.DoesNotContain(filtered, g => string.Equals(g.Group.StringId, "23-Ultimate Hive Mod.mod", StringComparison.Ordinal));
        }

        using (var patches = new HarmonyTestScope("ph-workshop-north-standalone-fallback-prae"))
        {
            var db = env.LoadWithBaseGame(
            [
                resolved["NorthernHiveRace"].ToLoadOrderEntry(),
                resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
                resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                ph,
            ]);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, "North-Standalone-NoPraePatch");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, "North-Standalone-NoPraePatch");
            Assert.True(lineages.HasPraetorian(HiveId.Northern));
        }

        // 3. Pearl full chain + UHM in BOTH orders (Executor 5007342 suppressed) AND Pearl + UHM WITHOUT PearlPraetorian (Executor KEPT!).
        DatabaseParitySnapshot? pearlBeforeUhm = null;
        DatabaseParitySnapshot? uhmBeforePearl = null;
        foreach (bool pearlFirst in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-pearl-uhm-{pearlFirst}");
            LoadOrderEntry[] entries = pearlFirst
                ?
                [
                    resolved["PearlHive"].ToLoadOrderEntry(),
                    resolved["PearlQueenPatch"].ToLoadOrderEntry(),
                    resolved["PearlPraetorian"].ToLoadOrderEntry(),
                    resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                    ph,
                ]
                :
                [
                    resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                    resolved["PearlHive"].ToLoadOrderEntry(),
                    resolved["PearlQueenPatch"].ToLoadOrderEntry(),
                    resolved["PearlPraetorian"].ToLoadOrderEntry(),
                    ph,
                ];
            var db = env.LoadWithBaseGame(entries);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"Pearl+UHM-{pearlFirst}");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"Pearl+UHM-{pearlFirst}");

            var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(PlayableRaces.Of(db));
            Assert.Contains("10-Pearl queen patch.mod", reachable);
            Assert.Contains("10-Pearl Hive Praetorian.mod", reachable);
            Assert.DoesNotContain(HiveLineageRegistry.PearlExecutorRaceId, reachable);

            var snap = WorkshopParityAssertions.CaptureSnapshot(db, lineages);
            if (pearlFirst)
                pearlBeforeUhm = snap;
            else
                uhmBeforePearl = snap;
        }

        Assert.Equal(pearlBeforeUhm!.EnabledHives, uhmBeforePearl!.EnabledHives);
        Assert.Equal(pearlBeforeUhm.BirthTemplates, uhmBeforePearl.BirthTemplates);
        Assert.Equal(pearlBeforeUhm.RaceGroups, uhmBeforePearl.RaceGroups);
        Assert.Equal(pearlBeforeUhm.EquipmentMatrix, uhmBeforePearl.EquipmentMatrix);
        Assert.Equal(pearlBeforeUhm.DialogueGroups, uhmBeforePearl.DialogueGroups);

        using (var patches = new HarmonyTestScope("ph-workshop-pearl-uhm-no-prae"))
        {
            var db = env.LoadWithBaseGame(
            [
                resolved["PearlHive"].ToLoadOrderEntry(),
                resolved["UltimateHiveMod"].ToLoadOrderEntry(),
                ph,
            ]);
            var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(run, "Pearl+UHM-NoPrae");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, "Pearl+UHM-NoPrae");

            var reachable = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(PlayableRaces.Of(db));
            Assert.Contains(HiveLineageRegistry.PearlExecutorRaceId, reachable);
        }

        // 4. Case-sensitive Ashen_HIve.mod vs Ashen_Hive.mod + HiveLife head repair in BOTH orders (Ashen->Visceral & Visceral->Ashen, HiveLife->HE & HE->HiveLife).
        DatabaseParitySnapshot? caseOrderA = null;
        DatabaseParitySnapshot? caseOrderB = null;
        foreach (bool ashenFirst in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-case-hivelife-{ashenFirst}");
            LoadOrderEntry[] entries = ashenFirst
                ?
                [
                    resolved["HivesExpanded"].ToLoadOrderEntry(),
                    resolved["AshenHive"].ToLoadOrderEntry(),
                    resolved["VisceralHive"].ToLoadOrderEntry(),
                    resolved["HiveLife"].ToLoadOrderEntry(),
                    ph,
                ]
                :
                [
                    resolved["HiveLife"].ToLoadOrderEntry(),
                    resolved["VisceralHive"].ToLoadOrderEntry(),
                    resolved["AshenHive"].ToLoadOrderEntry(),
                    resolved["HivesExpanded"].ToLoadOrderEntry(),
                    ph,
                ];

            var dbCase = env.LoadWithBaseGame(entries);
            var runCase = CompatTestHarness.RunDataPhase(dbCase, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runCase, $"Case+HiveLife-{ashenFirst}");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, dbCase);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(dbCase, lineages, $"Case+HiveLife-{ashenFirst}");

            foreach (var hive in new[] { HiveId.Ashen, HiveId.Visceral, HiveId.Ashland, HiveId.Feral, HiveId.Sandstorm, HiveId.Swampland })
                Assert.True(lineages.IsHiveEnabled(hive), $"Expected Hive '{hive}' to be enabled.");

            Assert.True(lineages.HasPraetorian(HiveId.Visceral));
            Assert.Equal("Sandstorm Hive Queen", dbCase.Find("5007289-only races.mod")!.Name);

            var westPraeHeads = dbCase.Find(HiverRaceRegistry.WesternPraetorianId)!
                .GetReferences("heads male")
                .Select(r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain("18920-small_changes_otto.mod", westPraeHeads);
            Assert.Contains("5007397-hivelife.mod", westPraeHeads);

            var snap = WorkshopParityAssertions.CaptureSnapshot(dbCase, lineages);
            if (ashenFirst)
                caseOrderA = snap;
            else
                caseOrderB = snap;
        }

        WorkshopParityAssertions.AssertSnapshotsEqual(caseOrderA!, caseOrderB!, "Ashen+Visceral+HiveLife+HE reversed");

        // 5. HiveBuildings + HoserHiveBuildings + Pearl embedded-records guard.
        using (var patches = new HarmonyTestScope("ph-workshop-pearl-no-buildings"))
        {
            var dbPearlOnly = env.LoadWithBaseGame([resolved["PearlHive"].ToLoadOrderEntry(), ph]);
            CompatTestHarness.RunDataPhase(dbPearlOnly, cleanBase: env.CleanBaseDatabase);
            Assert.False(BuildingModsCompat.IsHiveBuildingsPresent(dbPearlOnly));
        }

        DatabaseParitySnapshot? bldPhFirst = null;
        DatabaseParitySnapshot? bldPhLast = null;
        foreach (bool phFirst in new[] { true, false })
        {
            using var patches = new HarmonyTestScope($"ph-workshop-buildings-{phFirst}");
            LoadOrderEntry[] entries = phFirst
                ? [ph, resolved["HiveBuildings"].ToLoadOrderEntry(), resolved["HoserHiveBuildings"].ToLoadOrderEntry()]
                : [resolved["HiveBuildings"].ToLoadOrderEntry(), resolved["HoserHiveBuildings"].ToLoadOrderEntry(), ph];

            var dbBuildings = env.LoadWithBaseGame(entries);
            var runBuildings = CompatTestHarness.RunDataPhase(dbBuildings, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runBuildings, $"Buildings-{phFirst}");
            var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, dbBuildings);
            WorkshopParityAssertions.AssertUniversalHiverInvariants(dbBuildings, lineages, $"Buildings-{phFirst}");

            var enabledBuildings = dbBuildings.Find(HiveBlueprintIds.ResearchId)!
                .GetReferences("enable buildings")
                .Select(r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);
            Assert.DoesNotContain("4999118-HiveBuildings.mod", enabledBuildings);

            var snap = WorkshopParityAssertions.CaptureSnapshot(dbBuildings, lineages);
            if (phFirst)
                bldPhFirst = snap;
            else
                bldPhLast = snap;
        }

        WorkshopParityAssertions.AssertSnapshotsEqual(bldPhFirst!, bldPhLast!, "HiveBuildings+Hoser order parity");
    }

    [Fact]
    public void RealWorkshopMidCampaignModRemovalRecoversSafelyAndLeavesStillLoadedHivesUntouched()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "AnimationCollectionPack",
            "DarkHive",
            "HivesExpanded",
            "PearlHive",
            "QueenRetexture");

        // Phase 1: Original load order has Dark Hive, Hives Expanded, QueenRetexture, Pearl Hive, ACP, and PH.
        using (var patches = new HarmonyTestScope("ph-workshop-recovery-before"))
        {
            var dbFull = env.LoadWithBaseGame(
            [
                resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
                resolved["DarkHive"].ToLoadOrderEntry(),
                resolved["HivesExpanded"].ToLoadOrderEntry(),
                resolved["PearlHive"].ToLoadOrderEntry(),
                resolved["QueenRetexture"].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
            ]);
            var runFull = CompatTestHarness.RunDataPhase(dbFull, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runFull, "Recovery-Before");
            Assert.True(HiveLineageRegistry.ForDatabase(dbFull).IsHiveEnabled(HiveId.Dark));
            Assert.True(HivesExpanded.IsPresent(dbFull));
            Assert.True(QueenRetexture.IsPresent(dbFull));
        }

        // Phase 2: Player uninstalls Dark Hive, Hives Expanded, and QueenRetexture mid-campaign while
        // keeping ACP + Pearl Hive (both embed phantom/broken stubs for removed races!).
        using (var patches = new HarmonyTestScope("ph-workshop-recovery-after"))
        {
            var dbRemoved = env.LoadWithBaseGame(
            [
                resolved["AnimationCollectionPack"].ToLoadOrderEntry(),
                resolved["PearlHive"].ToLoadOrderEntry(),
                env.FreshPlayableHiversEntry,
            ]);
            var runRemoved = CompatTestHarness.RunDataPhase(dbRemoved, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(runRemoved, "Recovery-After");

            WorkshopParityAssertions.BindLiveRuntime(patches, dbRemoved);
            SavedHiverRecoveryRuntime.Bind(_ => { });
            SavedHiverRecoveryRuntime.ResetPendingCountForTests();

            // 1. Removed Hives Expanded Praetorian (1535109 exists as broken stub in real Pearl Hive & ACP!).
            var praeChar = TestFixtures.CreateSavedCharacter(
                "Removed Praetorian",
                HivesExpanded.WesternPraetorianSpawnCharId,
                HiverRaceRegistry.HivesExpandedWesternPraetorianId);
            Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(praeChar, dbRemoved));
            Assert.Equal(CompatTestHarness.VanillaHiveSoldierId, praeChar.Appearance!.References["race"][0].TargetStringId);
            Assert.Equal("10-PlayableHivers.mod", praeChar.RecordId);

            // 2. Removed Dark Hive Queen (5007287 exists as phantom stub in real ACP!; 138-PlayableHivers.mod is Dark Queen's real SpawnQueenCharId).
            var darkQueenChar = TestFixtures.CreateSavedCharacter(
                "Removed Dark Queen",
                "138-PlayableHivers.mod",
                "5007287-Dark Hive.mod");
            Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(darkQueenChar, dbRemoved));
            Assert.Equal(HiverRaceRegistry.WesternQueenId, darkQueenChar.Appearance!.References["race"][0].TargetStringId);
            Assert.Equal("13-PlayableHivers.mod", darkQueenChar.RecordId);

            // 3. Removed QueenRetexture Southern Queen (1535101 exists as phantom stub in real ACP!).
            var qrSouthChar = TestFixtures.CreateSavedCharacter(
                "Removed QR Queen",
                "13-PlayableHivers.mod",
                HiverRaceRegistry.QueenRetextureSouthernQueenId);
            Assert.True(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(qrSouthChar, dbRemoved));
            Assert.Equal(HiverRaceRegistry.SouthernQueenId, qrSouthChar.Appearance!.References["race"][0].TargetStringId);

            // 4. Negative control: STILL-LOADED Pearl Hive Worker MUST NOT be recovered or altered!
            var activePearlChar = TestFixtures.CreateSavedCharacter(
                "Active Pearl Worker",
                "105-PlayableHivers.mod",
                "5007282-Pearl Hive.mod");
            Assert.False(SavedHiverRecoveryRuntime.TryRecoverSavedCharacter(activePearlChar, dbRemoved));
            Assert.Equal("5007282-Pearl Hive.mod", activePearlChar.Appearance!.References["race"][0].TargetStringId);
            Assert.Equal("105-PlayableHivers.mod", activePearlChar.RecordId);

            Assert.Equal(3, SavedHiverRecoveryRuntime.ConsumePendingRecoveredCount());
        }
    }

    [Fact]
    public void RealWorkshopDialogueRecruitmentGuardsAttachToGenericHiveNpcsAndProtectUniqueNamedAndShopNpcs()
    {
        var env = WorkshopTestEnvironment.Current;
        var resolved = env.RequireMods(
            "PearlHive",
            "DarkHive",
            "NorthernHiveRace",
            "UniversalWastelandExpansion",
            "UltimateHiveMod");

        using var patches = new HarmonyTestScope("ph-workshop-dialogue-guards");
        var db = env.LoadWithBaseGame(
        [
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["DarkHive"].ToLoadOrderEntry(),
            resolved["NorthernHiveRace"].ToLoadOrderEntry(),
            resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
            resolved["UltimateHiveMod"].ToLoadOrderEntry(),
            env.FreshPlayableHiversEntry,
        ]);

        var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(run, "DialogueGuards");
        var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);

        // Build shop-squad member index matching DialogueCompat (squads with vendors / vendor list)
        // and inspect BOTH Tier 1 (dialogue package + inherited packages) AND Tier 2 (direct dialogue) attachment!
        var shopSquadCharIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var squad in db.OfType(FcsRecordType.SquadTemplate))
        {
            if (squad.GetReferences("vendors").Count == 0 && squad.GetReferences("vendor list").Count == 0)
                continue;
            foreach (var r in squad.GetReferences("leader").Concat(squad.GetReferences("squad")))
                shopSquadCharIds.Add(r.TargetStringId);
        }

        bool PackageHasGenericRecruit(string packageId, HashSet<string> visited)
        {
            if (!visited.Add(packageId) || db.Find(packageId) is not { Type: FcsRecordType.DialoguePackage } pkg)
                return false;
            if (pkg.GetReferences("dialogs").Any(r => string.Equals(r.TargetStringId, GenericHiveRecruitDialogueId, StringComparison.Ordinal)))
                return true;
            return pkg.GetReferences("inherits from").Any(parent => PackageHasGenericRecruit(parent.TargetStringId, visited));
        }

        int eligibleGenericAttached = 0;
        int protectedUniqueOrNamed = 0;
        int protectedTraders = 0;
        int protectedDiplomats = 0;

        foreach (var ch in db.OfType(FcsRecordType.Character))
        {
            bool hasDirectRecruit = ch.GetReferences("dialogue")
                .Any(r => string.Equals(r.TargetStringId, GenericHiveRecruitDialogueId, StringComparison.Ordinal));
            bool hasPackageRecruit = ch.GetReferences("dialogue package")
                .Any(r => PackageHasGenericRecruit(r.TargetStringId, new HashSet<string>(StringComparer.Ordinal)));
            bool hasRecruit = hasDirectRecruit || hasPackageRecruit;

            bool isUniqueOrNamed = ch.GetBool("unique", false) || ch.GetBool("named", false);
            int npcClass = ch.GetInt("NPC class", 0);
            bool isTrader = ch.GetBool("is trader", false)
                || npcClass == (int)FundamentalType.Trader
                || shopSquadCharIds.Contains(ch.StringId);
            bool isDiplomat = npcClass == (int)FundamentalType.Diplomat;

            if (isUniqueOrNamed)
            {
                Assert.False(
                    hasRecruit,
                    $"Unique/named NPC '{ch.Name}' ({ch.StringId}) received generic Hive recruitment dialogue (direct={hasDirectRecruit}, pkg={hasPackageRecruit}).");
                protectedUniqueOrNamed++;
            }

            if (isTrader)
            {
                Assert.False(
                    hasRecruit,
                    $"Trader/shop NPC '{ch.Name}' ({ch.StringId}) received generic Hive recruitment dialogue (direct={hasDirectRecruit}, pkg={hasPackageRecruit}).");
                protectedTraders++;
            }

            if (isDiplomat)
            {
                Assert.False(
                    hasRecruit,
                    $"Diplomat NPC '{ch.Name}' ({ch.StringId}) received generic Hive recruitment dialogue (direct={hasDirectRecruit}, pkg={hasPackageRecruit}).");
                protectedDiplomats++;
            }

            if (!isUniqueOrNamed && !isTrader && !isDiplomat && hasRecruit)
                eligibleGenericAttached++;
        }

        Assert.True(eligibleGenericAttached > 0, "Expected generic eligible Workshop Hiver NPCs to receive recruitment dialogue.");
        Assert.True(protectedUniqueOrNamed > 0, "Expected real Workshop unique/named NPCs to be audited.");
        Assert.True(protectedTraders > 0, "Expected real Workshop trader/shopkeeper NPCs to be audited.");
        Assert.True(protectedDiplomats > 0, "Expected real Workshop diplomat NPCs to be audited.");
        Assert.True(lineages.IsHiveEnabled(HiveId.Dark));
    }

    [Fact]
    public void AllSupportedModsMegaStacksMaintainDeepEarlyVsLateParityAndFullUnfilteredEditorReachability()
    {
        var env = WorkshopTestEnvironment.Current;
        var megaStack = WorkshopTestEnvironment.GetStack("AllSupportedMegaStack");
        var resolved = env.RequireMods([.. megaStack.RequiredMods]);

        var acpEntry = resolved["AnimationCollectionPack"].ToLoadOrderEntry();
        var otherEntries = megaStack.RequiredMods
            .Where(k => !string.Equals(k, "AnimationCollectionPack", StringComparison.Ordinal))
            .Select(k => resolved[k].ToLoadOrderEntry())
            .ToList();

        // 1. Full 27-mod mega stack: exact deep DatabaseParitySnapshot equality between early and late Playable Hivers!
        var earlySnapshot = RunMegaStack(env, "early-27", [acpEntry, env.FreshPlayableHiversEntry, .. otherEntries], assertUnfilteredFullReachability: false);
        var lateSnapshot = RunMegaStack(env, "late-27", [acpEntry, .. otherEntries, env.FreshPlayableHiversEntry], assertUnfilteredFullReachability: false);

        WorkshopParityAssertions.AssertSnapshotsEqual(earlySnapshot.Snapshot, lateSnapshot.Snapshot, "27-mod Mega Stack (early vs late PH)");
        Assert.Equal(earlySnapshot.ReachableHivers, lateSnapshot.ReachableHivers);

        // 2. Clean realistic 25-mod single-unlocker mega stack (ACP + Juryrigged + ALL race/overhaul/equipment/building mods,
        //    without conflicting multi-unlockers PRU + UnlockedSubraces): EVERY single active playable Hiver race (~75+)
        //    must be reachable through UNFILTERED PlayableRaces.Of(db) forward AND backward!
        var clean25Others = megaStack.RequiredMods
            .Where(k => !string.Equals(k, "AnimationCollectionPack", StringComparison.Ordinal)
                && !string.Equals(k, "PlayableRacesUnlocked", StringComparison.Ordinal)
                && !string.Equals(k, "UnlockedSubraces", StringComparison.Ordinal))
            .Select(k => resolved[k].ToLoadOrderEntry())
            .ToList();

        var cleanEarly = RunMegaStack(env, "clean-25-early", [acpEntry, env.FreshPlayableHiversEntry, .. clean25Others], assertUnfilteredFullReachability: true);
        var cleanLate = RunMegaStack(env, "clean-25-late", [acpEntry, .. clean25Others, env.FreshPlayableHiversEntry], assertUnfilteredFullReachability: true);
        WorkshopParityAssertions.AssertSnapshotsEqual(cleanEarly.Snapshot, cleanLate.Snapshot, "25-mod Clean Mega Stack (early vs late PH)");
        Assert.Equal(cleanEarly.ReachableHivers, cleanLate.ReachableHivers);
    }

    static MegaStackResult RunMegaStack(
        WorkshopTestEnvironment env,
        string label,
        IReadOnlyList<LoadOrderEntry> entries,
        bool assertUnfilteredFullReachability)
    {
        using var patches = new HarmonyTestScope($"ph-workshop-mega-{label}");
        var db = env.LoadWithBaseGame(entries);
        var run = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
        WorkshopParityAssertions.AssertCleanDataPhaseRun(run, $"Mega:{label}");

        var (_, _, lineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);

        // All 16 Hives (3 built-in + 13 external) are active in both mega stacks.
        var enabledHives = HiveLineageRegistry.AllHives.Where(lineages.IsHiveEnabled).ToHashSet();
        Assert.Equal(HiveLineageRegistry.AllHives.Length, enabledHives.Count);

        WorkshopParityAssertions.AssertUniversalHiverInvariants(db, lineages, $"Mega:{label}");

        var filtered = PlayableRaces.Of(db);
        var duplicateHiverRaces = filtered
            .SelectMany(g => g.Races.Select(r => (GroupId: g.Group.StringId, RaceId: r.StringId)))
            .Where(x => lineages.TryGetPlayableHive(x.RaceId, out _)
                || lineages.TryGetDynamicMapping(x.RaceId, out _)
                || HiverRaceRegistry.TryGetMapping(x.RaceId, out _))
            .GroupBy(x => x.RaceId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key} ({string.Join(", ", g.Select(x => x.GroupId))})")
            .ToList();
        Assert.True(
            duplicateHiverRaces.Count == 0,
            $"Duplicate Hiver races found in mega stack ({label}): {string.Join("; ", duplicateHiverRaces)}");

        var allActiveHiverRaces = lineages.GetAllActivePlayableRaceIds();
        Assert.True(allActiveHiverRaces.Count >= 65, $"Expected >=65 active playable Hiver races in mega stack, found {allActiveHiverRaces.Count}.");

        HashSet<string> reachableHivers;
        if (assertUnfilteredFullReachability)
        {
            // Clean single-unlocker mega stack: UNFILTERED PlayableRaces.Of(db) must reach EVERY active Hiver race
            // both forward (RaceRight/SubRaceRight) and backward (RaceLeft/SubRaceLeft)!
            var allRaces = filtered.SelectMany(g => g.Races).Select(r => r.StringId).ToList();
            Assert.Equal(allRaces.Count, allRaces.Distinct(StringComparer.Ordinal).Count());

            var reachableForward = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(filtered);
            var reachableBackward = WorkshopTestEnvironment.SimulateEditorReachableRaceIdsBackward(filtered);
            Assert.Equal(reachableForward, reachableBackward);

            foreach (string activeId in allActiveHiverRaces)
            {
                Assert.True(
                    reachableForward.Contains(activeId),
                    $"Active Hiver race '{activeId}' unreachable in unfiltered 25-mod mega stack ({label}).");
            }

            reachableHivers = reachableForward.Where(id => allActiveHiverRaces.Contains(id, StringComparer.Ordinal)).ToHashSet(StringComparer.Ordinal);
        }
        else
        {
            var hiverGroups = filtered
                .Where(g => g.Races.Any(r =>
                    lineages.TryGetPlayableHive(r.StringId, out _)
                    || lineages.TryGetDynamicMapping(r.StringId, out _)
                    || HiverRaceRegistry.TryGetMapping(r.StringId, out _)))
                .ToList();
            reachableHivers = WorkshopTestEnvironment.SimulateEditorReachableRaceIds(hiverGroups);
            Assert.Equal(reachableHivers, WorkshopTestEnvironment.SimulateEditorReachableRaceIdsBackward(hiverGroups));

            foreach (string activeId in allActiveHiverRaces)
            {
                Assert.True(
                    reachableHivers.Contains(activeId),
                    $"Active Hiver race '{activeId}' unreachable in 27-mod mega stack ({label}).");
            }
        }

        // Starts load cleanly through real Harmony-patched NewGameStart.LoadAll(db).
        var starts = NewGameStart.LoadAll(db);
        Assert.Contains(starts, s => string.Equals(s.Id, CompatTestHarness.HiveExileStartId, StringComparison.Ordinal));
        Assert.Contains(starts, s => string.Equals(s.Id, HiveCreationAndStartsRuntime.ExiledQueenStartId, StringComparison.Ordinal));

        var snapshot = WorkshopParityAssertions.CaptureSnapshot(db, lineages);
        return new MegaStackResult(snapshot, reachableHivers);
    }

    [Fact]
    public void StandaloneHiverBootsPropagatesToExternalHivesAndPraetoriansAcrossLoadOrders()
    {
        var env = WorkshopTestEnvironment.Current;
        var stack = WorkshopTestEnvironment.GetStack("HiverBootsCrossHive");
        var resolved = env.RequireMods([.. stack.RequiredMods]);

        LoadOrderEntry[] thirdParty =
        [
            resolved["HivesExpanded"].ToLoadOrderEntry(),
            resolved["PearlHive"].ToLoadOrderEntry(),
            resolved["PearlQueenPatch"].ToLoadOrderEntry(),
            resolved["UniversalWastelandExpansion"].ToLoadOrderEntry(),
            resolved["StandaloneHiverBoots"].ToLoadOrderEntry(),
        ];

        DatabaseParitySnapshot RunOrder(bool phFirst)
        {
            string tag = phFirst ? "phFirst" : "thirdPartyFirst";
            using var patches = new HarmonyTestScope($"ph-workshop-hiver-boots-{tag}");
            LoadOrderEntry[] order = phFirst
                ? [env.FreshPlayableHiversEntry, .. thirdParty]
                : [.. thirdParty, env.FreshPlayableHiversEntry];

            var db = env.LoadWithBaseGame(order);
            var firstRun = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(firstRun, $"HiverBoots:{tag}:firstRun");

            var lineages = HiveLineageRegistry.ForDatabase(db);
            var firstSnapshot = WorkshopParityAssertions.CaptureSnapshot(db, lineages);

            var secondRun = CompatTestHarness.RunDataPhase(db, cleanBase: env.CleanBaseDatabase);
            WorkshopParityAssertions.AssertCleanDataPhaseRun(secondRun, $"HiverBoots:{tag}:secondRun");
            var (_, _, boundLineages) = WorkshopParityAssertions.BindLiveRuntime(patches, db);
            var secondSnapshot = WorkshopParityAssertions.CaptureSnapshot(db, boundLineages);
            WorkshopParityAssertions.AssertSnapshotsEqual(firstSnapshot, secondSnapshot, $"HiverBoots:{tag}:idempotency");

            WorkshopParityAssertions.AssertUniversalHiverInvariants(db, boundLineages, $"HiverBoots:{tag}");

            // Every active playable Hiver (including native & external Queens, Praetorians, Pearl, Midland, and UWE Northern) is unlocked.
            foreach (string activeId in boundLineages.GetAllActivePlayableRaceIds())
                Assert.False(RaceData.From(db.Find(activeId)!, db).NoShoes, $"Expected NoShoes=false on {activeId} ({tag})");

            // All 6 custom Hiver boots allow external Hivers, Praetorians, and Queens; explicit vanilla-boot exclusions mirror onto them.
            var pearlWorker = db.Find("5007282-Pearl Hive.mod")!;
            var pearlQueen = db.Find("10-Pearl queen patch.mod")!;
            var westQueen = db.Find(HiverRaceRegistry.WesternQueenId)!;
            var westPraetorian = db.Find(HiverRaceRegistry.HivesExpandedWesternPraetorianId)!;
            var midlandSoldier = db.Find("1533844-Midland Hivers.mod")!;
            for (int bootNum = 10; bootNum <= 15; bootNum++)
            {
                var boot = db.Find($"{bootNum}-[standalone] Hiver boots.mod")!;
                Assert.True(RaceLimiter.Allows(boot, pearlWorker), $"Expected {boot.StringId} to allow Pearl Worker ({tag})");
                Assert.True(RaceLimiter.Allows(boot, pearlQueen), $"Expected {boot.StringId} to allow Pearl Queen ({tag})");
                Assert.True(RaceLimiter.Allows(boot, westQueen), $"Expected {boot.StringId} to allow Western Queen ({tag})");
                Assert.True(RaceLimiter.Allows(boot, westPraetorian), $"Expected {boot.StringId} to allow Western Praetorian ({tag})");
                Assert.True(RaceLimiter.Allows(boot, midlandSoldier), $"Expected {boot.StringId} to allow Midland Soldier ({tag})");
            }

            var samuraiBoots = db.Find("549-gamedata.base")!;
            Assert.False(RaceLimiter.Allows(samuraiBoots, pearlWorker));
            Assert.False(RaceLimiter.Allows(samuraiBoots, pearlQueen));
            Assert.False(RaceLimiter.Allows(samuraiBoots, westQueen));
            Assert.False(RaceLimiter.Allows(samuraiBoots, westPraetorian));
            Assert.False(RaceLimiter.Allows(samuraiBoots, midlandSoldier));

            return secondSnapshot;
        }

        var phFirstSnap = RunOrder(phFirst: true);
        var thirdPartyFirstSnap = RunOrder(phFirst: false);
        WorkshopParityAssertions.AssertSnapshotsEqual(phFirstSnap, thirdPartyFirstSnap, "HiverBootsCrossHive (phFirst vs thirdPartyFirst)");
    }

    sealed record MegaStackResult(
        DatabaseParitySnapshot Snapshot,
        HashSet<string> ReachableHivers);
}
