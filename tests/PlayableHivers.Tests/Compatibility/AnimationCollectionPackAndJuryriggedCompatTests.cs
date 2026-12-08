using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using Xunit;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Compatibility regression suite for <c>MEGA All-In-One Compatibility Pack</c>
/// (<c>Animation - Collection Pack.mod</c>, Steam Workshop <c>3066628535</c>) and
/// <c>Juryrigged - All Races Playable</c> (<c>Juryrigged - All Races Playable.mod</c>, Steam Workshop <c>3544471746</c>).
/// Covers phantom-stub isolation, companion patch &amp; correlated lineage isolation, official ACP-first provenance
/// for equipment/shirts, animation inheritance onto explicit Playable Hivers Queens, Deadhive Gas/Acid immunity,
/// misordered ACP load-order warnings, Juryrigged deduplication &amp; non-Hiver preservation, and idempotency.
/// </summary>
[Collection("HarmonyTests")]
public sealed class AnimationCollectionPackAndJuryriggedCompatTests
{
    const string AcpModFile = "Animation - Collection Pack.mod";
    const string JuryriggedModFile = "Juryrigged - All Races Playable.mod";

    const string AnimMcaId = "1535143-More Combat Animation.mod";
    const string AnimIdleId = "1535174-Idle Stands.mod";
    const string AnimMilitaryCraftId = "1535133-Military craft.mod";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AcpAloneDoesNotFalseDetectExternalHivesQueenRetextureHivesExpandedOrHiverShell(bool acpBeforePlayableHivers)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();

        var db = acpBeforePlayableHivers
            ? harness.Load(("gamedata.base", vanilla), (AcpModFile, acp), ("PlayableHivers.mod", ph))
            : harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", ph), (AcpModFile, acp));

        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        // Zero external Hives falsely detected from ACP's phantom stub races.
        foreach (HiveId externalHive in HiveLineageRegistry.ExternalHives)
        {
            Assert.False(lineages.IsHiveLoaded(externalHive), $"Phantom external Hive {externalHive} must not be marked loaded from ACP stubs.");
            Assert.False(lineages.IsHiveEnabled(externalHive), $"Phantom external Hive {externalHive} must not be marked enabled from ACP stubs.");
        }

        // QueenRetexture, UnlockedSubraces, PlayableRacesUnlocked, HivesExpanded must NOT false-trigger.
        Assert.False(QueenRetexture.IsPresent(db));
        Assert.False(UnlockedSubraces.IsPresent(db));
        Assert.False(PlayableRacesUnlocked.IsPresent(db));
        Assert.False(HivesExpanded.IsPresent(db));

        // ACP's phantom 1532526-Hiver Shell Experiment.mod stub must NOT falsely unlock Soldier hats.
        Assert.False(CompatRaceMechanics.HasHiverShellItem(db));
        Assert.True(db.Find(CompatTestHarness.VanillaHiveSoldierId)!.GetBool("no hats", false));
        Assert.True(db.Find(HiverRaceRegistry.VanillaSouthernSoldierId)!.GetBool("no hats", false));
        Assert.True(db.Find(HiverRaceRegistry.VanillaDeadhiveSoldierId)!.GetBool("no hats", false));

        // Southern/Deadhive Queens keep Playable Hivers' organic stats and meshes (not clobbered by ACP QueenRetexture stubs).
        Assert.Equal(3.0f, db.Find(HiverRaceRegistry.SouthernQueenId)!.GetFloat("hunger rate", 0f), precision: 2);
        Assert.Equal(3.0f, db.Find(HiverRaceRegistry.DeadhiveQueenId)!.GetFloat("hunger rate", 0f), precision: 2);

        // Zero phantom races appended to Exile starts, zero phantom Queen profiles, zero load-order errors.
        Assert.DoesNotContain(db.Find("15-PlayableHivers.mod")!.GetReferences("force race"), r => r.TargetStringId == "5007287-Dark Hive.mod");
        Assert.DoesNotContain(db.Find("15-PlayableHivers.mod")!.GetReferences("force race"), r => r.TargetStringId == "10-Pearl queen patch.mod");
        Assert.Empty(result.Errors);
        Assert.Empty(lineages.GetIncompatibleWarnings());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AcpPropagatesVanillaQueenAnimationFilesOntoAllThreeExplicitQueens(bool acpBeforePlayableHivers)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        // Give explicit Queens heads so HiverRaceData takes the production (non-backfill) path.
        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            ph.Records.Single(r => r.StringId == queenId).References["heads female"] =
                [new FcsReference("57336-Newwworld.mod", 100, 0, 0)];
        }

        var acp = BuildAnimationCollectionPackMod();
        var cleanBase = harness.Load(("gamedata.base", vanilla));

        var db = acpBeforePlayableHivers
            ? harness.Load(("gamedata.base", vanilla), (AcpModFile, acp), ("PlayableHivers.mod", ph))
            : harness.Load(("gamedata.base", vanilla), ("PlayableHivers.mod", ph), (AcpModFile, acp));

        CompatTestHarness.RunDataPhase(db, cleanBase: cleanBase);

        foreach (string queenId in new[]
        {
            HiverRaceRegistry.WesternQueenId,
            HiverRaceRegistry.SouthernQueenId,
            HiverRaceRegistry.DeadhiveQueenId,
        })
        {
            var animIds = db.Find(queenId)!.GetReferences("animation files")
                .Select(static r => r.TargetStringId)
                .ToHashSet(StringComparer.Ordinal);
            Assert.Contains(AnimMcaId, animIds);
            Assert.Contains(AnimIdleId, animIds);
            Assert.Contains(AnimMilitaryCraftId, animIds);
        }

        // Idempotent second run produces zero duplicate animation references.
        CompatTestHarness.RunDataPhase(db);
        var westernAnims = db.Find(HiverRaceRegistry.WesternQueenId)!.GetReferences("animation files")
            .Select(static r => r.TargetStringId)
            .ToList();
        Assert.Equal(westernAnims.Distinct(StringComparer.Ordinal).Count(), westernAnims.Count);
    }

    [Fact]
    public void AcpPreservesDeadhiveGasImmunityAlongsideAcidImmunity()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();

        var db = harness.Load(("gamedata.base", vanilla), (AcpModFile, acp), ("PlayableHivers.mod", ph));
        CompatTestHarness.RunDataPhase(db);

        foreach (string deadhiveId in new[]
        {
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
        })
        {
            var record = db.Find(deadhiveId)!;
            var immunities = record.Ints
                .Where(static kv => kv.Key.StartsWith("weather immunity", StringComparison.Ordinal))
                .Select(static kv => kv.Value)
                .ToHashSet();
            Assert.Contains((int)WeatherAffecting.Acid, immunities);
            Assert.Contains((int)WeatherAffecting.Gas, immunities);
        }
    }

    [Fact]
    public void AcpPlusPartialExternalModsDoesNotActivateUninstalledCompanionPatchesOrSiblingHives()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var pearlBase = BuildRealPearlHiveBaseMod();
        var ashenMod = BuildRealAshenHiveMod();

        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AcpModFile, acp),
            ("Pearl Hive.mod", pearlBase),
            ("Ashen_HIve.mod", ashenMod),
            ("PlayableHivers.mod", ph));

        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        // Pearl Hive base castes are active, but uninstalled Queen & Praetorian companion patches stay inactive.
        Assert.True(lineages.IsHiveEnabled(HiveId.Pearl));
        Assert.False(lineages.HasQueen(HiveId.Pearl));
        Assert.False(lineages.HasPraetorian(HiveId.Pearl));
        Assert.False(lineages.TryGetPlayableHive("10-Pearl queen patch.mod", out _));
        Assert.False(lineages.TryGetPlayableHive("10-Pearl Hive Praetorian.mod", out _));

        // Ashen Hive is active, while Visceral Hive (only differing in case in its .mod filename) stays inactive.
        Assert.True(lineages.IsHiveEnabled(HiveId.Ashen));
        Assert.False(lineages.IsHiveLoaded(HiveId.Visceral));
        Assert.False(lineages.IsHiveEnabled(HiveId.Visceral));

        // All other uninstalled external Hives stay inactive.
        Assert.False(lineages.IsHiveLoaded(HiveId.Dark));
        Assert.False(lineages.IsHiveLoaded(HiveId.Veil));
        Assert.False(lineages.IsHiveLoaded(HiveId.Northern));
        Assert.False(lineages.IsHiveLoaded(HiveId.Primordial));
        Assert.False(lineages.IsHiveLoaded(HiveId.Midland));
        Assert.False(lineages.IsHiveLoaded(HiveId.Eastern));
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void AcpPlusUhmOnlyResolvesNorthernHiveToRealUhmNotAcpStandaloneNorthernStub()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var uhm = BuildRealMinimalUhmMod();

        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AcpModFile, acp),
            ("Ultimate Hive Mod.mod", uhm),
            ("PlayableHivers.mod", ph));

        CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        Assert.True(lineages.IsHiveEnabled(HiveId.Northern));
        Assert.True(lineages.TryGetPlayableHive("13-Ultimate Hive Mod.mod", out var uhmHive) && uhmHive == HiveId.Northern);
        Assert.False(lineages.TryGetPlayableHive("11-Northern Hive Race.mod", out _));
        Assert.True(lineages.IsHiveEnabled(HiveId.Eastern));
    }

    [Fact]
    public void AcpLoadedFirstWithHivesExpandedAndPearlHivePreservesCasteTemplateEquipmentAndRealSourceModProvenance()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        var pearl = BuildRealPearlHiveBaseMod();

        // Official ACP load order: ACP first, then race & armor mods.
        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AcpModFile, acp),
            ("Hiver_Expansion.mod", he),
            ("Pearl Hive.mod", pearl),
            ("PlayableHivers.mod", ph));

        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        // Even though ACP pre-defined 1535099-Hiver_Expansion.mod (so DefinedBy == ACP), Hives Expanded modified it,
        // so EquipmentCompat must still propagate Soldier Plate exclusions onto Pearl Hive Workers & Princes.
        var soldierPlate = db.Find(CompatTestHarness.SoldierPlateArmorId)!;
        var excludes = soldierPlate.GetReferences("races exclude").Select(static r => r.TargetStringId).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("5007282-Pearl Hive.mod", excludes);
        Assert.Contains("5007287-Pearl Hive.mod", excludes);
        Assert.DoesNotContain("5007286-Pearl Hive.mod", excludes);

        // ExternalHiveCompat must record Pearl's real source mod ("Pearl Hive.mod"), never "Animation - Collection Pack.mod".
        Assert.True(lineages.TryGetSourceModForClone("5007282-Pearl Hive.mod", out string? sourceMod));
        Assert.Equal("Pearl Hive.mod", sourceMod);

        // Phantom ACP armours from uninstalled mods (e.g. 10-Armadura_caballero.mod) must not be needlessly edited.
        Assert.DoesNotContain("10-PhantomArmour.mod", result.Edits.Keys);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void AcpLoadedFirstWithRealHiverShellModEnablesHiverShellAndUnlocksSoldierHats()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        foreach (string soldierId in new[]
        {
            CompatTestHarness.VanillaHiveSoldierId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
        })
        {
            vanilla.Records.Single(r => r.StringId == soldierId).Bools["no hats"] = true;
        }

        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var jhm = BuildRealJustAHiverModWithShell();

        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AcpModFile, acp),
            ("Just a Hiver Mod.mod", jhm),
            ("PlayableHivers.mod", ph));

        CompatTestHarness.RunDataPhase(db);

        Assert.True(CompatRaceMechanics.HasHiverShellItem(db));
        Assert.False(db.Find(CompatTestHarness.VanillaHiveSoldierId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiverRaceRegistry.VanillaSouthernSoldierId)!.GetBool("no hats", true));
        Assert.False(db.Find(HiverRaceRegistry.VanillaDeadhiveSoldierId)!.GetBool("no hats", true));
        var shellAllowed = db.Find(CompatRaceMechanics.HiverShellId)!.GetReferences("races")
            .Select(static r => r.TargetStringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, shellAllowed);
        Assert.Contains(HiverRaceRegistry.DeadhiveSoldierId, shellAllowed);
    }

    [Fact]
    public void AcpLoadedAfterRealHiverModLogsActionableErrorAndQueuesStartupWarning()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var he = CompatTestHarness.BuildHivesExpandedMod();

        // Misordered: Hiver_Expansion.mod BEFORE Animation - Collection Pack.mod -> ACP clobbers Praetorians & armours.
        var db = harness.Load(
            ("gamedata.base", vanilla),
            ("Hiver_Expansion.mod", he),
            (AcpModFile, acp),
            ("PlayableHivers.mod", ph));

        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        Assert.Contains(result.Errors, e =>
            e.Contains(AcpModFile, StringComparison.Ordinal)
            && e.Contains("Hiver_Expansion.mod", StringComparison.Ordinal));
        Assert.Contains(lineages.GetIncompatibleWarnings(), w =>
            w.Contains(AcpModFile, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void JuryriggedWithAcpDeduplicatesHiversPreservesNonHiversAndRespectsLiveFilters(bool juryriggedBeforePlayableHivers)
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        // Add a non-Hiver RaceGroup so Cannibal/Fishman/Skeleton MkII appear in PlayableRaces.Of when unlocked by Juryrigged.
        var nonHiverGroup = new FcsRecord { StringId = "9001-nonhiver.mod", RecordType = FcsRecordType.RaceGroup, Name = "Outcasts" };
        nonHiverGroup.References["races"] =
        [
            new FcsReference(CompatTestHarness.VanillaCannibalId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaFishmanId, 0, 0, 0),
            new FcsReference(CompatTestHarness.VanillaSkeletonMk2Id, 0, 0, 0),
        ];
        vanilla.Records.Add(nonHiverGroup);

        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var juryrigged = BuildJuryriggedMod();

        var db = juryriggedBeforePlayableHivers
            ? harness.Load(("gamedata.base", vanilla), (AcpModFile, acp), (JuryriggedModFile, juryrigged), ("PlayableHivers.mod", ph))
            : harness.Load(("gamedata.base", vanilla), (AcpModFile, acp), ("PlayableHivers.mod", ph), (JuryriggedModFile, juryrigged));

        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        // Non-Hiver unlocks from Juryrigged remain 100% preserved.
        Assert.True(db.Find(CompatTestHarness.VanillaCannibalId)!.GetBool("playable", false));
        Assert.True(db.Find(CompatTestHarness.VanillaFishmanId)!.GetBool("playable", false));
        Assert.True(db.Find(CompatTestHarness.VanillaSkeletonMk2Id)!.GetBool("playable", false));

        // Zero phantom external Hives detected despite Juryrigged marking 1,116 races playable=true.
        foreach (HiveId externalHive in HiveLineageRegistry.ExternalHives)
            Assert.False(lineages.IsHiveLoaded(externalHive));

        // Character creation shows zero duplicate Hive races, suppresses vanilla 57335 Hive Queen, and preserves Outcasts.
        var rawGroups = PlayableRaces.Of(db);
        var filteredDefault = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, bridge: null);
        var allRaceIds = filteredDefault.SelectMany(static g => g.Races).Select(static r => r.StringId).ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, allRaceIds);
        Assert.Contains(HiverRaceRegistry.WesternQueenId, allRaceIds);
        Assert.Contains(HiverRaceRegistry.SouthernQueenId, allRaceIds);
        Assert.Contains(HiverRaceRegistry.DeadhiveQueenId, allRaceIds);
        Assert.Contains(CompatTestHarness.VanillaCannibalId, allRaceIds);
        Assert.Contains(CompatTestHarness.VanillaFishmanId, allRaceIds);
        Assert.Contains(CompatTestHarness.VanillaSkeletonMk2Id, allRaceIds);

        // Live PlayableQueens = Off still hides all Queens even though Juryrigged set playable=true.
        var settings = new HiveSettings { PlayableQueens = false };
        var filteredNoQueens = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, new SettingsBridge(settings));
        var noQueenIds = filteredNoQueens.SelectMany(static g => g.Races).Select(static r => r.StringId).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternQueenId, noQueenIds);
        Assert.DoesNotContain(HiverRaceRegistry.SouthernQueenId, noQueenIds);
        Assert.DoesNotContain(HiverRaceRegistry.DeadhiveQueenId, noQueenIds);
        Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, noQueenIds);

        // Zero duplicate creation names.
        var auditSession = new CompatEditSession("playable-hivers", db, _ => new FcsRecord(), (_, _, _) => new FcsRecord(), _ => { }, _ => { });
        Assert.Equal(0, DuplicateRaceChecker.AuditCreationDuplicates(auditSession));
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void JuryriggedWithoutAcpEmptyModifiedStubsDoNotCauseFalsePositives()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var juryrigged = BuildJuryriggedMod();

        var db = harness.Load(("gamedata.base", vanilla), (JuryriggedModFile, juryrigged), ("PlayableHivers.mod", ph));
        var result = CompatTestHarness.RunDataPhase(db);
        var lineages = HiveLineageRegistry.ForDatabase(db);

        foreach (HiveId externalHive in HiveLineageRegistry.ExternalHives)
            Assert.False(lineages.IsHiveLoaded(externalHive));

        Assert.False(QueenRetexture.IsPresent(db));
        Assert.False(HivesExpanded.IsPresent(db));
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void JuryriggedWithHivesExpandedAndQueenRetextureSuppressesCompetingQueensAndHonorsPraetorianToggle()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();
        var acp = BuildAnimationCollectionPackMod();
        var he = CompatTestHarness.BuildHivesExpandedMod();
        var qr = BuildRealQueenRetextureMod();
        var juryrigged = BuildJuryriggedMod();

        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AcpModFile, acp),
            ("Hiver_Expansion.mod", he),
            ("QueenRetexture.mod", qr),
            (JuryriggedModFile, juryrigged),
            ("PlayableHivers.mod", ph));

        CompatTestHarness.RunDataPhase(db);

        Assert.True(QueenRetexture.IsPresent(db));
        Assert.True(HivesExpanded.IsPresent(db));

        var rawGroups = PlayableRaces.Of(db);
        var defaultIds = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, bridge: null)
            .SelectMany(static g => g.Races)
            .Select(static r => r.StringId)
            .ToHashSet(StringComparer.Ordinal);

        Assert.DoesNotContain(HiverRaceRegistry.QueenRetextureSouthernQueenId, defaultIds);
        Assert.DoesNotContain(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, defaultIds);
        Assert.DoesNotContain(HiverRaceRegistry.VanillaHiveQueenId, defaultIds);
        Assert.Contains(HiverRaceRegistry.WesternPraetorianId, defaultIds);

        var hidePraeSettings = new HiveSettings { PlayableHivesExpandedPraetorians = false };
        var noPraeIds = HiveCreationAndStartsRuntime.FilterCreationGroups(db, rawGroups, new SettingsBridge(hidePraeSettings))
            .SelectMany(static g => g.Races)
            .Select(static r => r.StringId)
            .ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(HiverRaceRegistry.WesternPraetorianId, noPraeIds);
        Assert.DoesNotContain(HiverRaceRegistry.SouthernPraetorianId, noPraeIds);
        Assert.DoesNotContain(HiverRaceRegistry.DeadhivePraetorianId, noPraeIds);
    }

    static FcsFile BuildAnimationCollectionPackMod()
    {
        var mod = new FcsFile { Author = "Anrhaa", Description = "Synthetic MEGA All-In-One Compatibility Pack", NextId = 1 };

        // Base-game race delta edits (Flags = 0xC041 -> IsModified = true): add animation files + Deadhive Gas immunity.
        foreach (string baseRaceId in new[]
        {
            CompatTestHarness.VanillaHiveWorkerId,
            CompatTestHarness.VanillaHiveSoldierId,
            CompatTestHarness.VanillaHivePrinceId,
            HiverRaceRegistry.VanillaHiveQueenId,
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
        })
        {
            var delta = new FcsRecord { StringId = baseRaceId, RecordType = FcsRecordType.Race, Name = baseRaceId, Flags = 0x0000C041 };
            delta.References["animation files"] =
            [
                new FcsReference(AnimMcaId, 0, 0, 0),
                new FcsReference(AnimIdleId, 0, 0, 0),
                new FcsReference(AnimMilitaryCraftId, 0, 0, 0),
            ];
            if (baseRaceId is HiverRaceRegistry.VanillaDeadhiveWorkerId
                or HiverRaceRegistry.VanillaDeadhiveSoldierId
                or HiverRaceRegistry.VanillaDeadhivePrinceId)
            {
                delta.Ints["weather immunity0"] = (int)WeatherAffecting.Acid;
                delta.Ints["weather immunity1"] = (int)WeatherAffecting.Acid;
                delta.Ints["weather immunity2"] = (int)WeatherAffecting.Gas;
            }

            mod.Records.Add(delta);
        }

        // Phantom stub Race records (Flags = 0xC040 -> full new record with generic Stick_person.mesh & human limits).
        foreach (var (id, name) in new (string Id, string Name)[]
        {
            (HiverRaceRegistry.QueenRetextureSouthernQueenId, "South Hive Queen"),
            (HiverRaceRegistry.QueenRetextureDeadhiveQueenId, "Dead Hive Queen"),
            (HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Western Hive Praetorian"),
            (HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "South Hive Praetorian"),
            (HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Deadhive Praetorian"),
            ("5007282-Pearl Hive.mod", "Pearl Hive Worker Drone"),
            ("5007286-Pearl Hive.mod", "Pearl Hive Soldier Drone"),
            ("5007287-Pearl Hive.mod", "Pearl Hive Prince"),
            ("5007342-Pearl Hive.mod", "Pearl Hive Soldier Executor"),
            ("10-Pearl queen patch.mod", "Pearl Hive Queen"),
            ("10-Pearl Hive Praetorian.mod", "Pearl Hive Praetorian"),
            ("5007304-Radiant Ancient Hive.mod", "Primordial Hive Worker Drone"),
            ("5007301-Radiant Ancient Hive.mod", "Primordial Hive Soldier Drone"),
            ("5007305-Radiant Ancient Hive.mod", "Primordial Hive Prince"),
            ("5011714-Radiant Ancient Hive.mod", "Primordial Hive Queen"),
            ("10-Radiant Primordial Hive - Praetorian Patch.mod", "Primordial Hive Praetorian"),
            ("11-Northern Hive Race.mod", "Northern Hive Worker Drone"),
            ("12-Northern Hive Race.mod", "Northern Hive Soldier Drone"),
            ("14-Northern Hive Race.mod", "Northern Hive Prince"),
            ("13-Northern Hive Race.mod", "Northern Hive Queen"),
            ("10-Northern Hive Race Praetorian.mod", "Northern Hive Praetorian"),
            ("5007275-Dark Hive.mod", "Dark Hive Worker Drone"),
            ("5007284-Dark Hive.mod", "Dark Hive Soldier Drone"),
            ("5007271-Dark Hive.mod", "Dark Hive Prince"),
            ("5007287-Dark Hive.mod", "Dark Hive Queen"),
            ("5007285-Dark Hive.mod", "Dark Hive Praetorian"),
            ("14-Veil_Hive.mod", "Veil Hive Worker Drone"),
            ("13-Veil_Hive.mod", "Veil Hive Soldier Drone"),
            ("11-Veil_Hive.mod", "Veil Hive Prince"),
            ("12-Veil_Hive.mod", "Veil Hive Queen"),
            ("10-Veil_Hive_Praetorian.mod", "Veil Hive Praetorian"),
            ("26-Ultimate Hive Mod.mod", "Eastern Hive Worker Drone"),
            ("25-Ultimate Hive Mod.mod", "Eastern Hive Soldier Drone"),
            ("24-Ultimate Hive Mod.mod", "Eastern Hive Prince"),
            ("13-Ultimate Hive Mod.mod", "Northern Hive Worker Drone"),
            ("20-Ultimate Hive Mod.mod", "Northern Hive Soldier Drone"),
            ("21-Ultimate Hive Mod.mod", "Northern Hive Prince"),
            ("22-Ultimate Hive Mod.mod", "Northern Hive Praetorian"),
            ("5007312-only races.mod", "Ashland Hive Worker Drone"),
            ("5007293-only races.mod", "Feral Hive Worker Drone"),
            ("5007284-only races.mod", "Sandstorm Hive Worker Drone"),
            ("5007303-only races.mod", "Swampland Hive Worker Drone"),
            ("12-Ashen_HIve.mod", "Ashen Hive Worker"),
            ("11-Ashen_HIve.mod", "Ashen Hive Soldier"),
            ("10-Ashen_HIve.mod", "Ashen Hive Prince"),
            ("32-Ashen_HIve.mod", "Ashen Hive Queen"),
            ("12-Ashen_Hive.mod", "Visceral Hive Worker Drone"),
            ("11-Ashen_Hive.mod", "Visceral Hive Soldier Drone"),
            ("10-Ashen_Hive.mod", "Visceral Hive Prince"),
            ("99-Ashen_Hive.mod", "Visceral Hive Queen"),
            ("13-Ashen_Hive.mod", "Visceral Hive Soldier Drone (Apex)"),
            ("1533845-Midland Hivers.mod", "Midland Hive Worker Drone"),
            ("5032400-Universal Wasteland Expansion.mod", "Midland Hive Praetorian"),
        })
        {
            var stub = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name, Flags = 0x0000C040 };
            stub.Bools["playable"] = false;
            stub.Bools["no hats"] = true;
            stub.Bools["no shirts"] = true;
            stub.Floats["hunger rate"] = 1.0f;
            stub.Floats["max blood"] = 150f;
            stub.Filenames["male mesh"] = @".\data\character\meshes\stick_person\Stick_person.mesh";
            stub.Filenames["editor limits"] = @".\data\editor\editor_data_human.xml";
            stub.References["animation files"] = [new FcsReference(AnimMcaId, 0, 0, 0)];
            mod.Records.Add(stub);
        }

        // Phantom Hiver Head Shell & Hiver Exoskeleton stubs (Flags = 0xBD00 -> new record).
        var shellStub = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Head Shell", Flags = 0x0000BD00 };
        shellStub.Ints["slot"] = CompatRaceMechanics.HeadArmourSlot;
        shellStub.Filenames["mesh"] = @".\data\items\armour\meshes\headgear04_Bandana.mesh";
        shellStub.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0)];
        mod.Records.Add(shellStub);

        var exoStub = new FcsRecord { StringId = CompatRaceMechanics.HiverExoskeletonId, RecordType = FcsRecordType.Armour, Name = "Hiver Exoskeleton", Flags = 0x0000BD00 };
        exoStub.Ints["slot"] = CompatRaceMechanics.ShirtArmourSlot;
        exoStub.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0)];
        mod.Records.Add(exoStub);

        // Pre-declared stub of Hives Expanded Soldier Plate (tests ACP-first provenance when real Hiver_Expansion.mod loads after ACP).
        var heSoldierPlateStub = new FcsRecord { StringId = CompatTestHarness.SoldierPlateArmorId, RecordType = FcsRecordType.Armour, Name = "Western Hive Soldier Plate Armor", Flags = 0x0000BD00 };
        heSoldierPlateStub.Ints["slot"] = 0;
        heSoldierPlateStub.References["races exclude"] = [new FcsReference(CompatTestHarness.VanillaHiveWorkerId, 0, 0, 0)];
        mod.Records.Add(heSoldierPlateStub);

        // Phantom uninstalled third-party armour referencing vanilla Hivers (must be skipped cleanly).
        var phantomArmour = new FcsRecord { StringId = "10-PhantomArmour.mod", RecordType = FcsRecordType.Armour, Name = "Phantom Helm", Flags = 0x0000BD00 };
        phantomArmour.Ints["slot"] = CompatRaceMechanics.HeadArmourSlot;
        phantomArmour.References["races exclude"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
        mod.Records.Add(phantomArmour);

        return mod;
    }

    static FcsFile BuildJuryriggedMod()
    {
        var mod = new FcsFile { Author = "Wirlocke", Description = "Synthetic Juryrigged - All Races Playable", NextId = 1 };
        foreach (string id in new[]
        {
            CompatTestHarness.VanillaHivePrinceId,
            HiverRaceRegistry.VanillaHiveQueenId,
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            CompatTestHarness.VanillaCannibalId,
            CompatTestHarness.VanillaFishmanId,
            CompatTestHarness.VanillaSkeletonMk2Id,
            HiverRaceRegistry.QueenRetextureSouthernQueenId,
            HiverRaceRegistry.QueenRetextureDeadhiveQueenId,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
            "5007282-Pearl Hive.mod",
            "5007286-Pearl Hive.mod",
            "5007287-Pearl Hive.mod",
            "5007342-Pearl Hive.mod",
            "10-Pearl queen patch.mod",
            "10-Pearl Hive Praetorian.mod",
            "5007287-Dark Hive.mod",
            "5007285-Dark Hive.mod",
            "12-Ashen_HIve.mod",
            "12-Ashen_Hive.mod",
            "11-Northern Hive Race.mod",
            "13-Ultimate Hive Mod.mod",
            "5032400-Universal Wasteland Expansion.mod",
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 0x000000E1 };
            r.Bools["playable"] = true;
            mod.Records.Add(r);
        }

        return mod;
    }

    static FcsFile BuildRealPearlHiveBaseMod()
    {
        var mod = new FcsFile { Author = "Pearl", Description = "Synthetic Pearl Hive.mod", NextId = 1 };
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
            r.Filenames["male mesh"] = "data/character/meshes/pearl.mesh";
            r.Filenames["editor limits"] = "data/character/hive.limits";
            mod.Records.Add(r);
        }

        var group = new FcsRecord { StringId = "5007288-Pearl Hive.mod", RecordType = FcsRecordType.RaceGroup, Name = "Pearl Hive" };
        group.References["races"] =
        [
            new FcsReference("5007282-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007286-Pearl Hive.mod", 0, 0, 0),
            new FcsReference("5007287-Pearl Hive.mod", 0, 0, 0),
        ];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildRealAshenHiveMod()
    {
        var mod = new FcsFile { Author = "Ashen", Description = "Synthetic Ashen_HIve.mod", NextId = 1 };
        foreach (var (id, name) in new[]
        {
            ("12-Ashen_HIve.mod", "Ashen Hive Worker"),
            ("11-Ashen_HIve.mod", "Ashen Hive Soldier"),
            ("10-Ashen_HIve.mod", "Ashen Hive Prince"),
            ("32-Ashen_HIve.mod", "Ashen Hive Queen"),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Filenames["male mesh"] = "data/character/meshes/ashen.mesh";
            r.Filenames["editor limits"] = "data/character/hive.limits";
            mod.Records.Add(r);
        }

        var group = new FcsRecord { StringId = "13-Ashen_HIve.mod", RecordType = FcsRecordType.RaceGroup, Name = "Ashen HIve" };
        group.References["races"] = [new FcsReference("12-Ashen_HIve.mod", 0, 0, 0)];
        mod.Records.Add(group);
        return mod;
    }

    static FcsFile BuildRealMinimalUhmMod()
    {
        var mod = new FcsFile { Author = "UHM", Description = "Synthetic Ultimate Hive Mod.mod", NextId = 1 };
        foreach (var (id, name) in new[]
        {
            ("13-Ultimate Hive Mod.mod", "Northern Hive Worker Drone"),
            ("20-Ultimate Hive Mod.mod", "Northern Hive Soldier Drone"),
            ("21-Ultimate Hive Mod.mod", "Northern Hive Prince"),
            ("22-Ultimate Hive Mod.mod", "Northern Hive Praetorian"),
            ("26-Ultimate Hive Mod.mod", "Eastern Hive Worker Drone"),
            ("25-Ultimate Hive Mod.mod", "Eastern Hive Soldier Drone"),
            ("24-Ultimate Hive Mod.mod", "Eastern Hive Prince"),
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
            r.Bools["playable"] = true;
            r.Filenames["male mesh"] = "data/character/meshes/uhm.mesh";
            r.Filenames["editor limits"] = "data/character/hive.limits";
            mod.Records.Add(r);
        }

        var northGroup = new FcsRecord { StringId = "23-Ultimate Hive Mod.mod", RecordType = FcsRecordType.RaceGroup, Name = "Northern Hive" };
        northGroup.References["races"] = [new FcsReference("13-Ultimate Hive Mod.mod", 0, 0, 0)];
        mod.Records.Add(northGroup);

        var eastGroup = new FcsRecord { StringId = "27-Ultimate Hive Mod.mod", RecordType = FcsRecordType.RaceGroup, Name = "Eastern Hive" };
        eastGroup.References["races"] = [new FcsReference("26-Ultimate Hive Mod.mod", 0, 0, 0)];
        mod.Records.Add(eastGroup);
        return mod;
    }

    static FcsFile BuildRealJustAHiverModWithShell()
    {
        var mod = new FcsFile { Author = "JHM", Description = "Synthetic Just a Hiver Mod.mod", NextId = 1 };
        var shell = new FcsRecord { StringId = CompatRaceMechanics.HiverShellId, RecordType = FcsRecordType.Armour, Name = "Hiver Shell" };
        shell.Ints["slot"] = CompatRaceMechanics.HeadArmourSlot;
        shell.Filenames["mesh"] = "data/items/armour/meshes/hiver_shell.mesh";
        shell.References["races"] = [new FcsReference(CompatTestHarness.VanillaHiveSoldierId, 0, 0, 0)];
        mod.Records.Add(shell);
        return mod;
    }

    static FcsFile BuildRealQueenRetextureMod()
    {
        var mod = new FcsFile { Author = "QR", Description = "Synthetic QueenRetexture.mod", NextId = 1 };
        var southQ = new FcsRecord
        {
            StringId = HiverRaceRegistry.QueenRetextureSouthernQueenId,
            RecordType = FcsRecordType.Race,
            Name = "South Hive Queen",
        };
        southQ.Bools["playable"] = false;
        southQ.Floats["hunger rate"] = 1.5f;
        southQ.Filenames["male mesh"] = "data/character/meshes/queen_retexture.mesh";
        southQ.Filenames["editor limits"] = "data/character/queen.limits";
        mod.Records.Add(southQ);

        var southGroup = new FcsRecord
        {
            StringId = CompatTestHarness.SouthernHiveGroupId,
            RecordType = FcsRecordType.RaceGroup,
            Name = "Southern Hive",
            Flags = 1,
        };
        southGroup.References["races"] = [new FcsReference(HiverRaceRegistry.QueenRetextureSouthernQueenId, 0, 0, 0)];
        mod.Records.Add(southGroup);

        var deadQ = new FcsRecord
        {
            StringId = HiverRaceRegistry.QueenRetextureDeadhiveQueenId,
            RecordType = FcsRecordType.Race,
            Name = "Dead Hive Queen",
        };
        deadQ.Bools["playable"] = false;
        deadQ.Floats["hunger rate"] = 1.5f;
        deadQ.Filenames["male mesh"] = "data/character/meshes/queen_retexture.mesh";
        deadQ.Filenames["editor limits"] = "data/character/queen.limits";
        mod.Records.Add(deadQ);

        // Real QueenRetexture.mod creates its own Dead Hive RaceGroup (1535103-QueenRetexture.mod).
        var deadGroup = new FcsRecord
        {
            StringId = "1535103-QueenRetexture.mod",
            RecordType = FcsRecordType.RaceGroup,
            Name = "Dead Hive",
        };
        deadGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.QueenRetextureDeadhiveQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
        ];
        mod.Records.Add(deadGroup);

        return mod;
    }

    [Fact]
    public void AcpFirstProvenancePreservesOwnModExternalQueenShirtAndRemovesAcpPredeclaredUweHeads()
    {
        using var harness = new CompatTestHarness();
        var vanilla = CompatTestHarness.BuildVanillaBase();
        var ph = CompatTestHarness.BuildPlayableHiversStub();

        const string darkWorkerId = "5007275-Dark Hive.mod";
        const string darkQueenId = "5007287-Dark Hive.mod";
        const string darkGroupId = "5007277-Dark Hive.mod";
        const string darkQueenShirtId = "5007999-Dark Hive.mod";
        const string uweHeadId = "5099001-Universal Wasteland Expansion.mod";

        // ACP loads FIRST and pre-declares stubs for Dark Hive's Queen shirt and a UWE head record.
        var acp = BuildAnimationCollectionPackMod();
        var acpShirtStub = new FcsRecord { StringId = darkQueenShirtId, RecordType = FcsRecordType.Armour, Name = "Dark Queen Tunic", Flags = 0x0000BD00 };
        acpShirtStub.Ints["slot"] = CompatRaceMechanics.ShirtArmourSlot;
        acpShirtStub.References["races exclude"] = [new FcsReference(darkWorkerId, 0, 0, 0)];
        acp.Records.Add(acpShirtStub);

        var acpUweHeadStub = new FcsRecord { StringId = uweHeadId, RecordType = FcsRecordType.Head, Name = "UWE Hiver Head", Flags = 0x0000C040 };
        acp.Records.Add(acpUweHeadStub);

        // Real Dark Hive loads AFTER ACP: defines its real Queen shirt (excluding Dark Worker, allowing Dark Queen).
        var darkHive = new FcsFile { Author = "Johnson", Description = "Dark Hive", NextId = 5008000 };
        var darkWorker = new FcsRecord { StringId = darkWorkerId, RecordType = FcsRecordType.Race, Name = "Dark Hive Worker Drone" };
        darkWorker.Bools["playable"] = true;
        darkWorker.Filenames["male mesh"] = "data/character/meshes/dark_worker.mesh";
        darkWorker.Filenames["editor limits"] = "data/character/hive.limits";
        darkHive.Records.Add(darkWorker);

        var darkQueen = new FcsRecord { StringId = darkQueenId, RecordType = FcsRecordType.Race, Name = "Dark Hive Queen" };
        darkQueen.Bools["playable"] = false;
        darkQueen.Filenames["male mesh"] = "data/character/meshes/dark_queen.mesh";
        darkQueen.Filenames["editor limits"] = "data/character/queen.limits";
        darkHive.Records.Add(darkQueen);

        var darkGroup = new FcsRecord { StringId = darkGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dark Hive" };
        darkGroup.References["races"] = [new FcsReference(darkWorkerId, 0, 0, 0)];
        darkHive.Records.Add(darkGroup);

        var darkShirtReal = new FcsRecord { StringId = darkQueenShirtId, RecordType = FcsRecordType.Armour, Name = "Dark Queen Tunic", Flags = 1 };
        darkShirtReal.Ints["slot"] = CompatRaceMechanics.ShirtArmourSlot;
        darkShirtReal.References["races exclude"] = [new FcsReference(darkWorkerId, 0, 0, 0)];
        darkHive.Records.Add(darkShirtReal);

        // Real UWE loads AFTER ACP and adds the predeclared head onto Hive Worker Drone.
        var uwe = new FcsFile { Author = "UWE", Description = "Universal Wasteland Expansion", NextId = 5099500 };
        uwe.Records.Add(new FcsRecord { StringId = UniversalWastelandExpansionCompat.FistsHiverWeaponId, RecordType = FcsRecordType.Weapon, Name = "FISTS- hiver" });
        uwe.Records.Add(new FcsRecord { StringId = uweHeadId, RecordType = FcsRecordType.Head, Name = "UWE Hiver Head", Flags = 1 });
        var uweWorkerEdit = new FcsRecord { StringId = HiveLineageRegistry.VanillaHiveWorkerId, RecordType = FcsRecordType.Race, Name = "Hive Worker Drone", Flags = 1 };
        uweWorkerEdit.References["heads male"] = [new FcsReference(uweHeadId, 100, 0, 0)];
        uwe.Records.Add(uweWorkerEdit);

        var db = harness.Load(
            ("gamedata.base", vanilla),
            (AnimationCollectionPackCompat.ModFileName, acp),
            ("Dark Hive.mod", darkHive),
            (UniversalWastelandExpansionCompat.ModFileName, uwe),
            ("PlayableHivers.mod", ph));
        var baseDb = harness.Load(("gamedata.base", vanilla));

        CompatTestHarness.RunDataPhase(
            db,
            cleanBase: baseDb,
            userSettings: new Dictionary<string, bool>
            {
                [nameof(HiveSettings.UseUweHiverCosmeticsAndAi)] = false,
            });

        // 1. Dark Hive Queen must NOT be excluded from her own mod's Queen-only shirt even when ACP loaded first.
        var shirt = db.Find(darkQueenShirtId)!;
        Assert.DoesNotContain(shirt.GetReferences("races exclude"), r => r.TargetStringId == darkQueenId);

        // 2. UWE head pre-declared by ACP must still be stripped when UseUweHiverCosmeticsAndAi = false.
        var worker = db.Find(HiveLineageRegistry.VanillaHiveWorkerId)!;
        Assert.DoesNotContain(worker.GetReferences("heads male"), r => r.TargetStringId == uweHeadId);
    }
}
