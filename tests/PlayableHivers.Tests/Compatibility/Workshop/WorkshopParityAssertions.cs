using System.Globalization;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Data.World;
using PlayableHivers.Compatibility;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Compatibility.Workshop;

/// <summary>
/// Shared production-faithful runtime binding, universal standardized Hiver invariant checks,
/// and deep field-level <see cref="DatabaseParitySnapshot"/> comparisons for real Steam Workshop
/// compatibility tests.
/// </summary>
internal static class WorkshopParityAssertions
{
    public const string RealHiveShirtId = "1534050-Newwworld.mod";
    public const string RealHiveChainShirtId = "1534053-Newwworld Plus.mod";
    public const string RealHumanShirtId = "2214-gamedata.base";
    public const string RealHumanHelmetId = "2198-gamedata.base";

    /// <summary>
    /// Installs Playable Hivers' real Harmony patches, populates <see cref="HiveSettings.ApplyAvailability"/>,
    /// binds live <see cref="SettingsBridge"/> + <see cref="HiveLineageRegistry"/>, and registers
    /// Deadhive Praetorian when Hives Expanded is present — mirroring <see cref="PlayableHiversMod.Initialize"/>.
    /// </summary>
    public static (HiveSettings Settings, SettingsBridge Bridge, HiveLineageData Lineages) BindLiveRuntime(
        HarmonyTestScope patches,
        GameDatabase db,
        Action<HiveSettings>? configureSettings = null)
    {
        patches.PatchAllPlayableHivers();

        var lineages = HiveLineageRegistry.ForDatabase(db);
        HiveLineageRegistry.BindRuntime(lineages);

        var settings = new HiveSettings();
        settings.ApplyAvailability(
            lineages,
            hasQueenRetexture: QueenRetexture.IsPresent(db),
            hasUnlockedSubraces: UnlockedSubraces.IsPresent(db),
            hasHivesExpanded: HivesExpanded.IsPresent(db));
        configureSettings?.Invoke(settings);

        var bridge = new SettingsBridge(settings);
        HiveCreationAndStartsRuntime.Bind(bridge);
        VendorBlueprintPatch.Bind(bridge);

        if (settings.HivesExpandedAvailable)
            HivesExpanded.RegisterDeadhivePraetorian(db, "playable-hivers");

        return (settings, bridge, lineages);
    }

    /// <summary>
    /// Asserts zero data-phase errors, zero new <see cref="GameDatabase.Issues"/>, and zero
    /// <see cref="DuplicateRaceChecker"/> duplicate display-name warnings.
    /// </summary>
    public static void AssertCleanDataPhaseRun(CompatRunResult run, string contextLabel)
    {
        Assert.True(
            run.Errors.Count == 0,
            $"Unexpected data-phase errors in {contextLabel}: {string.Join(" | ", run.Errors)}");

        var newIssues = run.NewIssues ?? [];
        Assert.True(
            newIssues.Count == 0,
            $"Unexpected new GameDatabase.Issues in {contextLabel}: {string.Join(" | ", newIssues.Select(i => $"{i.Kind}:{i.File}:{i.StringId}:{i.Message}"))}");

        var duplicateWarnings = run.Logs
            .Where(log => log.Contains("DuplicateRaceChecker", StringComparison.Ordinal))
            .ToList();
        Assert.True(
            duplicateWarnings.Count == 0,
            $"Unexpected DuplicateRaceChecker warnings in {contextLabel}: {string.Join(" | ", duplicateWarnings)}");
    }

    /// <summary>
    /// Verifies universal standardized Hiver invariants across every active playable Hiver race,
    /// Queen birth template, RaceGroup, Hive Buildings research, equipment parity, and dialogue group.
    /// </summary>
    public static void AssertUniversalHiverInvariants(
        GameDatabase db,
        HiveLineageData lineages,
        string contextLabel,
        bool expectOrganicQueens = false,
        bool expectRawFoodsDefaultOn = true)
    {
        // 1. No RaceGroup anywhere in the merged database has duplicate race references.
        foreach (var group in db.OfType(FcsRecordType.RaceGroup))
        {
            var refs = group.GetReferences("races").Select(r => r.TargetStringId).ToList();
            Assert.True(
                refs.Count == refs.Distinct(StringComparer.Ordinal).Count(),
                $"RaceGroup '{group.Name}' ({group.StringId}) contains duplicate race references in {contextLabel}.");
        }

        // 2. Hive Buildings research has zero duplicate building references.
        var hiveTech = db.Find(HiveBlueprintIds.ResearchId);
        Assert.NotNull(hiveTech);
        var buildingIds = hiveTech.GetReferences("enable buildings").Select(r => r.TargetStringId).ToList();
        Assert.Equal(buildingIds.Count, buildingIds.Distinct(StringComparer.Ordinal).Count());

        var hiveShirt = db.Find(RealHiveShirtId);
        var humanShirt = db.Find(RealHumanShirtId);
        Assert.True(hiveShirt is { Type: FcsRecordType.Armour }, $"Expected real vanilla Hive Shirt ({RealHiveShirtId}) Armour record in {contextLabel}.");
        Assert.True(humanShirt is { Type: FcsRecordType.Armour }, $"Expected real vanilla Human Shirt ({RealHumanShirtId}) Armour record in {contextLabel}.");

        var activeRaces = lineages.GetAllActivePlayableRaceIds();
        Assert.NotEmpty(activeRaces);

        // Determine whether any active Queen shirt unlock mod or Hiver Shell is loaded (standardized via CompatRaceMechanics).
        bool anyQueenShirtUnlock = CompatRaceMechanics.HasQueenShirtUnlockMod(db, lineages);
        bool hasHiverShell = CompatRaceMechanics.HasHiverShellItem(db);

        if (expectRawFoodsDefaultOn)
        {
            var rawFoodIds = CompatRaceMechanics.CollectRawFoodItemIds(db);
            Assert.Contains(CompatTestHarness.RawMeatId, rawFoodIds);
            Assert.Contains(CompatTestHarness.FoulRawMeatId, rawFoodIds);
            Assert.Contains(CompatTestHarness.HumanTeethId, rawFoodIds);
        }

        // 3. Every active playable Hiver race decodes cleanly through RaceData.From and satisfies core invariants.
        foreach (string raceId in activeRaces)
        {
            var record = db.Find(raceId);
            Assert.True(record is { Type: FcsRecordType.Race }, $"Active playable race '{raceId}' missing in {contextLabel}.");

            var decoded = RaceData.From(record!, db);
            Assert.True(record!.GetBool("playable", true), $"Active playable race '{raceId}' has playable=false in {contextLabel}.");
            Assert.False(string.IsNullOrWhiteSpace(record.GetPath("editor limits")), $"Active playable race '{raceId}' missing editor limits in {contextLabel}.");
            Assert.True(decoded.ImmuneTo(WeatherAffecting.Acid), $"Active playable race '{raceId}' lacks Acid immunity in {contextLabel}.");

            bool hasCaste = lineages.TryGetPlayableCaste(raceId, out var caste);
            bool isQueen = hasCaste && caste == HiveCaste.Queen;
            bool isSoldierOrPraetorian = hasCaste && caste is HiveCaste.Soldier or HiveCaste.Praetorian;

            // Head-slot invariant:
            // - When Hiver Shell is loaded, ALL Soldiers, Praetorians, and Queens unlock no hats = false.
            // - When Hiver Shell is absent, built-in vanilla Soldiers, HE Praetorians, and PH native Queens stay
            //   no hats = true, while external FCS mods that explicitly author no hats = false are respected.
            // - Workers and Princes always have no hats = false.
            if (hasHiverShell || (!isSoldierOrPraetorian && !isQueen))
            {
                Assert.False(
                    decoded.NoHats,
                    $"Active playable race '{raceId}' ({caste}) expected NoHats=false (hasHiverShell={hasHiverShell}) in {contextLabel}, got {decoded.NoHats}.");
            }
            else if (raceId is HiverRaceRegistry.WesternQueenId or HiverRaceRegistry.SouthernQueenId or HiverRaceRegistry.DeadhiveQueenId
                     or HiveLineageRegistry.VanillaHiveSoldierId or HiverRaceRegistry.SouthernSoldierId or HiverRaceRegistry.DeadhiveSoldierId
                     or HiverRaceRegistry.WesternPraetorianId or HiverRaceRegistry.SouthernPraetorianId or HiverRaceRegistry.DeadhivePraetorianId)
            {
                Assert.True(
                    decoded.NoHats,
                    $"Built-in/HE playable race '{raceId}' ({caste}) expected NoHats=true without Hiver Shell in {contextLabel}, got {decoded.NoHats}.");
            }

            // Standardized shirt-slot & vanilla Hive/Human shirt invariants:
            // - All non-Queen Hivers have no shirts = false and can wear vanilla Leather Hive Vest.
            // - All active Queens share standardized no shirts (!anyQueenShirtUnlock) and vanilla Hive Shirt parity.
            // - Every active Hiver (including Queens) stays excluded from vanilla Human Shirt.
            if (isQueen)
            {
                Assert.Equal(!anyQueenShirtUnlock, decoded.NoShirts);
                if (anyQueenShirtUnlock)
                {
                    Assert.True(
                        RaceLimiter.Allows(hiveShirt!, record),
                        $"Active Queen '{raceId}' should be allowed to wear vanilla Leather Hive Vest ({RealHiveShirtId}) when Queen shirts are unlocked in {contextLabel}.");
                }
            }
            else
            {
                Assert.False(decoded.NoShirts, $"Active non-Queen Hiver '{raceId}' should have no shirts=false in {contextLabel}.");
                Assert.True(
                    RaceLimiter.Allows(hiveShirt!, record),
                    $"Active non-Queen Hiver '{raceId}' should be allowed to wear vanilla Leather Hive Vest ({RealHiveShirtId}) in {contextLabel}.");
            }

            Assert.False(
                RaceLimiter.Allows(humanShirt!, record),
                $"Active playable race '{raceId}' should be excluded from vanilla Human Shirt ({RealHumanShirtId}) in {contextLabel}.");

            // Hive Soldier Plate Armor (Hives Expanded / UWE / ACP): strictly Soldiers & Praetorians only.
            foreach (string soldierPlateId in new[]
            {
                CompatTestHarness.SoldierPlateArmorId,
                "1535124-Hiver_Expansion.mod",
                "1535136-Hiver_Expansion.mod",
                "1535229-Hiver_Expansion.mod",
                "5022988-Universal Wasteland Expansion.mod",
            })
            {
                if (db.Find(soldierPlateId) is { Type: FcsRecordType.Armour } soldierPlate
                    && CompatEditSession.IsRealRecord(soldierPlate))
                {
                    bool expectAllowed = lineages.TryGetPlayableCaste(raceId, out var plateCaste)
                        && plateCaste is HiveCaste.Soldier or HiveCaste.Praetorian;
                    Assert.True(
                        RaceLimiter.Allows(soldierPlate, record) == expectAllowed,
                        $"Hive Soldier Plate Armor '{soldierPlate.Name}' ({soldierPlateId}) expected Allows={expectAllowed} for '{raceId}' ({plateCaste}) in {contextLabel}.");
                }
            }

            // Playable birthing Queen contract:
            // - Always hunger-enabled (hunger rate > 0) with playable speed floor (>= 60..90).
            // - OrganicQueens = Off (default): native PH Queens (33/37/41) are robotic; external Queens preserve their mod-authored physiology.
            // - OrganicQueens = On: every playable Queen (native and external) is organic (is robot = false).
            if (isQueen)
            {
                if (expectOrganicQueens)
                {
                    Assert.False(decoded.IsRobot, $"Playable Queen '{raceId}' must be organic (is robot=false) when OrganicQueens=On in {contextLabel}.");
                }
                else if (raceId is HiverRaceRegistry.WesternQueenId or HiverRaceRegistry.SouthernQueenId or HiverRaceRegistry.DeadhiveQueenId)
                {
                    Assert.True(decoded.IsRobot, $"Native playable Queen '{raceId}' must default robotic (is robot=true) when OrganicQueens=Off in {contextLabel}.");
                }

                Assert.True(decoded.HungerRate > 0f, $"Playable Queen '{raceId}' must have hunger rate > 0 in {contextLabel}.");
                Assert.True(decoded.SpeedMinSkill >= 60f, $"Playable Queen '{raceId}' speed min ({decoded.SpeedMinSkill}) below floor in {contextLabel}.");
                Assert.True(decoded.SpeedMaxSkill >= 90f, $"Playable Queen '{raceId}' speed max ({decoded.SpeedMaxSkill}) below floor in {contextLabel}.");
            }
        }

        // 4. DialogueDatabase RaceGroupOf parity (DC_IS_SAME_RACE_AS_ME / 65): every race of an enabled Hive shares a RaceGroup with its Worker.
        var dialogueDb = new DialogueDatabase(db);
        foreach (var hive in HiveLineageRegistry.AllHives)
        {
            if (!lineages.IsHiveEnabled(hive))
                continue;

            var hiveRaces = lineages.GetPlayableRaceIdsForHive(hive);
            Assert.NotEmpty(hiveRaces);

            var workerGroup = dialogueDb.RaceGroupOf(hiveRaces[0]);
            Assert.True(workerGroup is not null, $"Hive '{hive}' base race '{hiveRaces[0]}' has no DialogueDatabase RaceGroup in {contextLabel}.");

            foreach (string raceId in hiveRaces)
            {
                var raceGroup = dialogueDb.RaceGroupOf(raceId);
                Assert.True(raceGroup is not null, $"Hive '{hive}' race '{raceId}' has no DialogueDatabase RaceGroup in {contextLabel}.");
                Assert.Equal(workerGroup!.Value.Group, raceGroup!.Value.Group);
            }
        }

        // 5. Birth spawn templates exist and point to the matching active playable race for every Queen-bearing Hive.
        foreach (string queenId in lineages.GetPlayableIdsByCaste(HiveCaste.Queen))
        {
            var profile = QueenProfile.Of(queenId, db);
            Assert.True(profile is not null, $"Active Queen '{queenId}' has no registered QueenProfile in {contextLabel}.");

            foreach (var (caste, charId) in new (HiveCaste Caste, string? CharId)[]
            {
                (HiveCaste.Worker, profile!.Worker),
                (HiveCaste.Soldier, profile.Soldier),
                (HiveCaste.Prince, profile.Prince),
                (HiveCaste.Queen, profile.Queen),
            })
            {
                Assert.False(string.IsNullOrWhiteSpace(charId), $"Queen '{queenId}' missing spawn char for {caste} in {contextLabel}.");
                var spawnChar = db.Find(charId!);
                Assert.True(spawnChar is { Type: FcsRecordType.Character }, $"Spawn char '{charId}' for Queen '{queenId}' ({caste}) missing in {contextLabel}.");
                var charRaces = spawnChar!.GetReferences("race").Select(r => r.TargetStringId).ToList();
                Assert.NotEmpty(charRaces);
                Assert.True(
                    lineages.TryGetPlayableHive(charRaces[0], out var spawnHive)
                    && lineages.TryGetPlayableHive(queenId, out var queenHive)
                    && spawnHive == queenHive
                    && lineages.TryGetPlayableCaste(charRaces[0], out var spawnCaste)
                    && spawnCaste == caste,
                    $"Spawn char '{charId}' race '{charRaces[0]}' does not match Queen '{queenId}' ({caste}) in {contextLabel}.");
            }

            if (lineages.TryGetPlayableHive(queenId, out var hive) && lineages.HasPraetorian(hive))
            {
                string? praeCharId = profile.GiantPraetorian;
                Assert.False(string.IsNullOrWhiteSpace(praeCharId), $"Queen '{queenId}' missing Praetorian spawn char in {contextLabel}.");
                var praeChar = db.Find(praeCharId!);
                Assert.True(praeChar is { Type: FcsRecordType.Character }, $"Praetorian spawn char '{praeCharId}' missing in {contextLabel}.");
                var praeCharRaces = praeChar!.GetReferences("race").Select(r => r.TargetStringId).ToList();
                Assert.NotEmpty(praeCharRaces);
                Assert.True(
                    lineages.TryGetPlayableHive(praeCharRaces[0], out var praeHive)
                    && praeHive == hive
                    && lineages.TryGetPlayableCaste(praeCharRaces[0], out var praeCaste)
                    && praeCaste == HiveCaste.Praetorian,
                    $"Praetorian spawn char '{praeCharId}' race '{praeCharRaces[0]}' does not match ({hive}, Praetorian) in {contextLabel}.");
            }
        }
    }

    /// <summary>
    /// Deep field-level snapshot of every active Hiver race, birth template, RaceGroup, Hive Buildings tech,
    /// equipment allowance matrix, and dialogue RaceGroup assignment for strict Pass A vs Pass B parity
    /// and zero-diff second-run idempotency assertions.
    /// </summary>
    public static DatabaseParitySnapshot CaptureSnapshot(GameDatabase db, HiveLineageData lineages)
    {
        var enabledHives = HiveLineageRegistry.AllHives
            .Where(lineages.IsHiveEnabled)
            .OrderBy(static h => (int)h)
            .ToArray();

        var activeRaceIds = lineages.GetAllActivePlayableRaceIds()
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToArray();

        var raceSnapshots = new List<string>(activeRaceIds.Length);
        var dialogueDb = new DialogueDatabase(db);
        var dialogueGroups = new List<string>(activeRaceIds.Length);

        var activeRaceSet = activeRaceIds.ToHashSet(StringComparer.Ordinal);
        foreach (string raceId in activeRaceIds)
        {
            var r = db.Find(raceId)!;
            var d = RaceData.From(r, db);

            string weather = string.Join(",", d.WeatherImmunity.OrderBy(static w => (int)w).Select(static w => ((int)w).ToString(CultureInfo.InvariantCulture)));
            string foods = string.Join(",", d.SpecialFood.OrderBy(static id => id, StringComparer.Ordinal));
            string fists = string.Join(",", r.GetReferences("fists lv1").Concat(r.GetReferences("fists lv100")).Select(x => x.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
            string armour = string.Join(",", r.GetReferences("natural armour").Select(x => x.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
            string anims = string.Join(",", r.GetReferences("animation files").Select(x => x.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
            string aiGoals = string.Join(",", r.GetReferences("AI Goals").Select(x => x.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
            string headsMale = string.Join(",", r.GetReferences("heads male").Select(x => x.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
            string headsFemale = string.Join(",", r.GetReferences("heads female").Select(x => x.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
            string severedLimbs = string.Join(",", d.SeveredLimbs.OrderBy(static s => s.Slot).ThenBy(static s => s.TargetStringId, StringComparer.Ordinal).Select(static s => FormattableString.Invariant($"{s.Slot}:{s.TargetStringId}")));
            string statMults = string.Join(",", d.StatMultipliers.Select(static m => m.ToString("F2", CultureInfo.InvariantCulture)));
            string anatomy = string.Join(",", d.Anatomy.Select(a =>
                FormattableString.Invariant($"{a.Part.StringId}:{a.HitWeight}:{a.BaseHp:F2}")));
            string textures = FormattableString.Invariant(
                $"{r.GetPath("body texture male")}|{r.GetPath("nm male")}|{r.GetPath("body mask male")}|{r.GetPath("body mask female")}|{r.GetPath("male mesh")}|{r.GetPath("male skeleton")}|{r.GetPath("editor limits")}");

            raceSnapshots.Add(FormattableString.Invariant(
                $"{raceId}|name={r.Name}|play={r.GetBool("playable", true)}|bot={d.IsRobot}|selfHeal={d.SelfHealing}|hunger={d.HungerRate:F3}|minB={d.MinBlood:F2}|maxB={d.MaxBlood:F2}|heal={d.HealRate:F3}|bleed={d.BleedRate:F3}|spd={d.SpeedMinSkill:F1}-{d.SpeedMaxSkill:F1}|combatSpd={d.CombatMoveSpeedMult:F2}|swim={d.SwimSpeedMult:F2}|vis={d.VisionRangeMult:F2}|slots={d.ExtraAttackSlots}|noHats={d.NoHats}|noShirts={d.NoShirts}|noShoes={d.NoShoes}|bloodCol={d.BloodColour:x6}|w=[{weather}]|food=[{foods}]|fists=[{fists}]|armour=[{armour}]|anims=[{anims}]|ai=[{aiGoals}]|headsM=[{headsMale}]|headsF=[{headsFemale}]|limbs=[{severedLimbs}]|stats=[{statMults}]|anat=[{anatomy}]|tex=[{textures}]"));

            // Capture the DC_IS_SAME_RACE_AS_ME (65) active Hiver peer equivalence class rather than
            // the raw last-loaded duplicate Deadhive group ID (SyncDeadhiveRaceGroupParity intentionally
            // keeps all 5 Deadhive races synced across both 44-PlayableHivers.mod and suppressed Deadhive groups).
            var dg = dialogueDb.RaceGroupOf(raceId);
            string peers = dg is null
                ? "<none>"
                : string.Join(",", dg.Value.Races.Where(activeRaceSet.Contains).Distinct(StringComparer.Ordinal).OrderBy(static id => id, StringComparer.Ordinal));
            dialogueGroups.Add($"{raceId}=>[{peers}]");
        }

        // Birth spawn templates for every active Queen.
        var birthTemplates = new List<string>();
        foreach (string queenId in lineages.GetPlayableIdsByCaste(HiveCaste.Queen).OrderBy(static id => id, StringComparer.Ordinal))
        {
            var profile = QueenProfile.Of(queenId, db);
            if (profile is null)
                continue;

            foreach (var (caste, charId) in new (HiveCaste Caste, string? CharId)[]
            {
                (HiveCaste.Worker, profile.Worker),
                (HiveCaste.Soldier, profile.Soldier),
                (HiveCaste.Prince, profile.Prince),
                (HiveCaste.Queen, profile.Queen),
                (HiveCaste.Praetorian, profile.GiantPraetorian),
            })
            {
                if (string.IsNullOrWhiteSpace(charId))
                    continue;
                var ch = db.Find(charId);
                if (ch is null)
                    continue;

                string raceRef = string.Join(",", ch.GetReferences("race").Select(x => x.TargetStringId));
                string statsRef = string.Join(",", ch.GetReferences("stats").Select(x => x.TargetStringId));
                birthTemplates.Add($"{queenId}:{caste}:{charId}:race={raceRef}:body={ch.GetPath("body")}:stats={statsRef}");
            }
        }

        // Raw RaceGroups (direct from db, bypassing PlayableRaces.Cache so secondRun mutations are always visible;
        // member lists are sorted so Pass A vs Pass B compares semantic group membership independent of FCS append order).
        var hiverRaceGroups = db.OfType(FcsRecordType.RaceGroup)
            .OrderBy(static g => g.StringId, StringComparer.Ordinal)
            .Select(g =>
            {
                string members = string.Join(",", g.GetReferences("races").Select(r => r.TargetStringId).OrderBy(static id => id, StringComparer.Ordinal));
                return $"{g.StringId}:{g.Name}=[{members}]";
            })
            .ToArray();

        var hiveTechBuildings = db.Find(HiveBlueprintIds.ResearchId)!
            .GetReferences("enable buildings")
            .Select(r => r.TargetStringId)
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToArray();

        // Equipment sample across real vanilla & modded items when present.
        string[] sampleItems =
        [
            RealHiveShirtId,
            RealHiveChainShirtId,
            RealHumanShirtId,
            RealHumanHelmetId,
            "549-gamedata.base",
            "557-gamedata.base",
            "10-[standalone] Hiver boots.mod",
            CompatRaceMechanics.HiverShellId,
            CompatRaceMechanics.HiverExoskeletonId,
            CompatTestHarness.SoldierPlateArmorId,
            CompatTestHarness.HivePlateChestId,
        ];
        var equipmentMatrix = new List<string>();
        foreach (string itemId in sampleItems)
        {
            var item = db.Find(itemId);
            if (item is null)
                continue;
            foreach (string raceId in activeRaceIds)
            {
                var race = db.Find(raceId)!;
                equipmentMatrix.Add($"{itemId}:{raceId}={RaceLimiter.Allows(item, race)}");
            }
        }

        return new DatabaseParitySnapshot(
            enabledHives,
            raceSnapshots.ToArray(),
            birthTemplates.ToArray(),
            hiverRaceGroups,
            hiveTechBuildings,
            equipmentMatrix.ToArray(),
            dialogueGroups.ToArray());
    }

    /// <summary>Asserts exact deep equality between two <see cref="DatabaseParitySnapshot"/> instances.</summary>
    public static void AssertSnapshotsEqual(
        DatabaseParitySnapshot expected,
        DatabaseParitySnapshot actual,
        string label)
    {
        Assert.Equal(expected.EnabledHives, actual.EnabledHives);
        AssertSequenceEqualWithDiff(expected.RaceSnapshots, actual.RaceSnapshots, $"{label} RaceSnapshots");
        AssertSequenceEqualWithDiff(expected.BirthTemplates, actual.BirthTemplates, $"{label} BirthTemplates");
        AssertSequenceEqualWithDiff(expected.RaceGroups, actual.RaceGroups, $"{label} RaceGroups");
        AssertSequenceEqualWithDiff(expected.HiveTechBuildings, actual.HiveTechBuildings, $"{label} HiveTechBuildings");
        AssertSequenceEqualWithDiff(expected.EquipmentMatrix, actual.EquipmentMatrix, $"{label} EquipmentMatrix");
        AssertSequenceEqualWithDiff(expected.DialogueGroups, actual.DialogueGroups, $"{label} DialogueGroups");
    }

    static void AssertSequenceEqualWithDiff(string[] expected, string[] actual, string section)
    {
        if (expected.SequenceEqual(actual, StringComparer.Ordinal))
            return;

        int max = Math.Max(expected.Length, actual.Length);
        for (int i = 0; i < max; i++)
        {
            string e = i < expected.Length ? expected[i] : "<missing>";
            string a = i < actual.Length ? actual[i] : "<missing>";
            if (!string.Equals(e, a, StringComparison.Ordinal))
            {
                Assert.Fail($"{section} diverged at index {i} (expected len={expected.Length}, actual len={actual.Length}):\n  Expected: {e}\n  Actual:   {a}");
            }
        }
    }
}

internal sealed record DatabaseParitySnapshot(
    HiveId[] EnabledHives,
    string[] RaceSnapshots,
    string[] BirthTemplates,
    string[] RaceGroups,
    string[] HiveTechBuildings,
    string[] EquipmentMatrix,
    string[] DialogueGroups);
