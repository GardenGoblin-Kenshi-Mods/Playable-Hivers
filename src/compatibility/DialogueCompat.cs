using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Late data-phase (<c>EditLateData</c>) dialogue compatibility pass:
/// <list type="bullet">
///   <item>Extends <see cref="FcsRecordType.DialogueLine"/> race lists (<c>my race</c>, <c>my subrace</c>, <c>target race</c>) with mapped Playable Hivers race IDs.</item>
///   <item>Extends <c>/RACENAME/</c> (<c>43342-rebirth.mod</c>), <c>/RACENAMEHIVE/</c> (<c>47135-Dialogue.mod</c>), and Western Hive shopkeeper rejection lines (<c>51</c>–<c>54-PlayableHivers.mod</c>) with all active external Hiver clones.</item>
///   <item>Strips the vanilla <c>96282-__Southern hive.mod</c> (<c>DC 65 == 0</c>) gate from Western Hive robotics shopkeeper trade line <c>96267-__Southern hive.mod</c> so <c>Western Hivers trade with this Hive = On</c> actually opens robotics trade, and binds <c>50-PlayableHivers.mod</c> (<c>DC 400000</c>) on all 4 vanilla Western Hive shopkeeper rejection lines (including robotics <c>96257</c>/<c>96271</c> gated by <c>96260</c>/<c>96272</c>) so Western Hivers also obey their own per-Hive trade setting.</item>
///   <item>Attaches minimal generic Hive recruitment dialogue (<c>79-PlayableHivers.mod</c>, <c>score bonus = 0</c>) to eligible non-unique, non-trader, non-named, non-dumb, non-shop-squad, non-joinable NPCs of non-Deadhive mapped Hives.</item>
/// </list>
/// </summary>
static class DialogueCompat
{
    static readonly string[] RaceListCategories = ["my race", "my subrace", "target race"];

    const string RaceNameHiveLineId = "43342-rebirth.mod";
    const string RaceNameHiveHivelessLineId = "47135-Dialogue.mod";
    const string WesternRoboticsTradeLineId = "96267-__Southern hive.mod";
    const string WesternRoboticsTradeSameRaceGateId = "96282-__Southern hive.mod";
    const string WesternRoboticsSeeSameRaceCondId = "96260-__Southern hive.mod";
    const string WesternRoboticsTalkSameRaceCondId = "96272-__Southern hive.mod";
    const string RejectOtherHivesConditionId = "50-PlayableHivers.mod";
    const string GenericHiveRecruitDialogueId = "79-PlayableHivers.mod";

    static readonly string[] ShopRejectLineIds =
    [
        "51-PlayableHivers.mod",
        "52-PlayableHivers.mod",
        "53-PlayableHivers.mod",
        "54-PlayableHivers.mod",
    ];

    static readonly string[] PrimordialWesternShopRejectLineIds =
    [
        "5011818-Radiant Ancient Hive.mod",
        "5011824-Radiant Ancient Hive.mod",
        "5011835-Radiant Ancient Hive.mod",
    ];

    static readonly string[] VanillaWesternShopRejectParentDialogues =
    [
        "43329-rebirth.mod",
        "43349-rebirth.mod",
        "96223-__Southern hive.mod",
        "96266-__Southern hive.mod",
    ];

    /// <summary>Alias for <see cref="EditLateData"/> kept for unit-test compatibility.</summary>
    public static int EditData(CompatEditSession session) => EditLateData(session);

    /// <summary>Reconciles all <c>DialogueLine</c> race predicates, Western Hive shop gates, and generic Hive recruitment.</summary>
    public static int EditLateData(CompatEditSession session)
    {
        var derivedMap = HiverRaceRegistry.BuildActiveDerivedMap(session);

        int updatedLines = 0;
        int addedRefs = 0;

        if (derivedMap.Count > 0)
        {
            var lines = session.Data
                .OfType(FcsRecordType.DialogueLine)
                .OrderBy(record => record.StringId, StringComparer.Ordinal);

            foreach (var line in lines)
            {
                int lineAdded = 0;
                foreach (string category in RaceListCategories)
                    lineAdded += session.AppendDerivedReferences(line, category, derivedMap);

                if (lineAdded > 0)
                {
                    updatedLines++;
                    addedRefs += lineAdded;
                }
            }
        }

        // Extend /RACENAME/, /RACENAMEHIVE/, and Western Hive shopkeeper rejection lines (51-54) with all active external clones.
        var activeExternalRaces = session.Lineages
            .GetAllActivePlayableRaceIds()
            .Where(id => session.Lineages.TryGetPlayableHive(id, out var hive)
                && hive is not HiveId.Western and not HiveId.Southern and not HiveId.Deadhive
                && session.HasRace(id))
            .OrderBy(static id => id, StringComparer.Ordinal)
            .ToList();

        if (activeExternalRaces.Count > 0)
        {
            foreach (string raceId in activeExternalRaces)
            {
                if (session.TryAppendReference(RaceNameHiveLineId, "target race", raceId))
                    addedRefs++;
                if (session.TryAppendReference(RaceNameHiveHivelessLineId, "target race", raceId))
                    addedRefs++;
                foreach (string rejectLineId in ShopRejectLineIds)
                {
                    if (session.TryAppendReference(rejectLineId, "target race", raceId))
                        addedRefs++;
                }
            }
        }

        // Fix Western Hive robotics shopkeeper (96267-__Southern hive.mod) so DC 65 == 0 (96282-__Southern hive.mod)
        // does not block trade after Western Hivers trade with this Hive is toggled On.
        bool fixedRoboticsGate = session.TryRemoveReference(
            WesternRoboticsTradeLineId,
            "conditions",
            WesternRoboticsTradeSameRaceGateId);

        // Gate vanilla Western Hive shopkeeper rejection lines (plus Radiant Primordial's custom Western
        // rejections and UWE's expanded Hive trader rejections when enabled) with condition 50-PlayableHivers.mod
        // (DC 400000 == 1) so every Hive obeys its live "Western Hivers trade with this Hive" setting.
        int gatedVanillaRejects = GateVanillaWesternShopRejectLines(session);
        int gatedCompatRejects = GateCompatHiveShopRejectLines(session);

        // Attach generic Hive recruitment dialogue (79-PlayableHivers.mod) to eligible non-Deadhive mapped Hive NPC packages.
        int attachedPackages = AttachGenericHiveRecruitment(session);

        if (updatedLines > 0 || addedRefs > 0 || fixedRoboticsGate || gatedVanillaRejects > 0 || gatedCompatRejects > 0 || attachedPackages > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat dialogue: extended {updatedLines} DialogueLine(s) (+{addedRefs} race ref(s)), fixedRoboticsGate={fixedRoboticsGate}, gatedWesternRejects={gatedVanillaRejects}, gatedCompatRejects={gatedCompatRejects}, attachedRecruitPackages={attachedPackages}"));
        }

        return updatedLines;
    }

    static int GateCompatHiveShopRejectLines(CompatEditSession session)
    {
        if (session.Data.Find(RejectOtherHivesConditionId) is null)
            return 0;

        int gated = 0;

        // Radiant Primordial Hive / UHM custom Western Hive shopkeeper rejection lines on 43349 & 43329.
        foreach (string lineId in PrimordialWesternShopRejectLineIds)
        {
            if (session.Data.Find(lineId) is { Type: FcsRecordType.DialogueLine }
                && session.TryAppendReference(lineId, "conditions", RejectOtherHivesConditionId, value0: 1))
            {
                gated++;
            }
        }

        // UWE expanded Hive traders, bars, animal boss, and bribe traders (gated when UseUweTradeAndFactionHooks is On).
        if (session.Lineages.HasUniversalWastelandExpansion
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweTradeAndFactionHooks), defaultValue: true))
        {
            foreach (string lineId in UniversalWastelandExpansionCompat.UweHiveShopRejectLineIds)
            {
                if (session.Data.Find(lineId) is { Type: FcsRecordType.DialogueLine }
                    && session.TryAppendReference(lineId, "conditions", RejectOtherHivesConditionId, value0: 1))
                {
                    gated++;
                }
            }
        }

        return gated;
    }

    static int GateVanillaWesternShopRejectLines(CompatEditSession session)
    {
        if (session.Data.Find(RejectOtherHivesConditionId) is null)
            return 0;

        int gated = 0;
        foreach (string dialogueId in VanillaWesternShopRejectParentDialogues)
        {
            if (session.Data.Find(dialogueId) is not { Type: FcsRecordType.Dialogue } dialogue)
                continue;

            foreach (var lineRef in dialogue.GetReferences("lines"))
            {
                string lineId = lineRef.TargetStringId;
                if (lineId.EndsWith("-PlayableHivers.mod", StringComparison.Ordinal))
                    continue;

                if (session.Data.Find(lineId) is not { Type: FcsRecordType.DialogueLine } line)
                    continue;

                bool targetsWesternHive = line.GetReferences("target race").Any(r =>
                    string.Equals(r.TargetStringId, HiveLineageRegistry.VanillaHiveWorkerId, StringComparison.Ordinal)
                    || string.Equals(r.TargetStringId, HiveLineageRegistry.VanillaHiveSoldierId, StringComparison.Ordinal)
                    || string.Equals(r.TargetStringId, HiveLineageRegistry.VanillaHivePrinceId, StringComparison.Ordinal));
                bool isRoboticsSameRaceReject = line.GetReferences("conditions").Any(r =>
                    string.Equals(r.TargetStringId, WesternRoboticsSeeSameRaceCondId, StringComparison.Ordinal)
                    || string.Equals(r.TargetStringId, WesternRoboticsTalkSameRaceCondId, StringComparison.Ordinal));
                if (!targetsWesternHive && !isRoboticsSameRaceReject)
                    continue;

                if (session.TryAppendReference(lineId, "conditions", RejectOtherHivesConditionId, value0: 1))
                    gated++;
            }
        }

        return gated;
    }

    static int AttachGenericHiveRecruitment(CompatEditSession session)
    {
        if (session.Data.Find(GenericHiveRecruitDialogueId) is not { Type: FcsRecordType.Dialogue })
            return 0;

        // Collect every character referenced as a shopkeeper/trader/leader of a shop squad so we never attach
        // recruitment onto shopkeeper packages.
        var shopSquadCharIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var squad in session.Data.OfType(FcsRecordType.SquadTemplate))
        {
            bool isShopSquad = squad.GetReferences("vendor list").Count > 0
                || squad.GetInt("AI package", 0) != 0 && squad.GetReferences("vendor").Count > 0;
            if (!isShopSquad)
                continue;

            foreach (var leader in squad.GetReferences("leader"))
                shopSquadCharIds.Add(leader.TargetStringId);
            foreach (var member in squad.GetReferences("squad"))
                shopSquadCharIds.Add(member.TargetStringId);
        }

        var candidatePackages = new HashSet<string>(StringComparer.Ordinal);
        var ineligiblePackages = new HashSet<string>(StringComparer.Ordinal);

        foreach (var character in session.Data.OfType(FcsRecordType.Character)
                     .OrderBy(record => record.StringId, StringComparer.Ordinal))
        {
            var pkgRefs = character.GetReferences("dialogue package");
            if (pkgRefs.Count == 0)
                continue;

            bool isExcluded = character.GetBool("unique")
                || character.GetBool("is trader")
                || character.GetBool("named")
                || character.GetBool("dumb")
                || shopSquadCharIds.Contains(character.StringId)
                || character.GetInt("NPC class", 0) is (int)FundamentalType.Trader or (int)FundamentalType.Diplomat;

            bool hasMappedNonDeadhiveRace = false;
            bool hasFactionedHiveRace = false;
            foreach (var raceRef in character.GetReferences("race"))
            {
                if (session.Lineages.TryGetNpcHive(raceRef.TargetStringId, out var hive) && hive != HiveId.Deadhive)
                {
                    hasMappedNonDeadhiveRace = true;
                    if (session.Lineages.HasRegisteredFactions(hive))
                        hasFactionedHiveRace = true;
                    break;
                }
            }

            // If a character declares an explicit non-Hive faction, never attach Hive recruitment to its package.
            bool hasExplicitNonHiveFaction = false;
            var factionRefs = character.GetReferences("faction");
            if (factionRefs.Count > 0)
            {
                bool anyHiveFaction = false;
                foreach (var factionRef in factionRefs)
                {
                    if (session.Lineages.TryGetFactionHive(factionRef.TargetStringId, out _))
                    {
                        anyHiveFaction = true;
                        break;
                    }
                }

                if (!anyHiveFaction)
                    hasExplicitNonHiveFaction = true;
            }

            foreach (var pkgRef in pkgRefs)
            {
                string pkgId = pkgRef.TargetStringId;
                if (string.IsNullOrEmpty(pkgId))
                    continue;

                if (isExcluded || (hasMappedNonDeadhiveRace && hasFactionedHiveRace && hasExplicitNonHiveFaction))
                {
                    ineligiblePackages.Add(pkgId);
                }
                else if (hasMappedNonDeadhiveRace)
                {
                    candidatePackages.Add(pkgId);
                }
            }
        }

        int attached = 0;
        foreach (string pkgId in candidatePackages.OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (ineligiblePackages.Contains(pkgId))
                continue;

            if (session.Data.Find(pkgId) is not { Type: FcsRecordType.DialoguePackage } pkg)
                continue;

            if (PackageHasDisqualifyingActions(session.Data, pkg))
                continue;

            if (session.TryAppendReference(pkgId, "dialogs", GenericHiveRecruitDialogueId, value0: DialogueEvents.PlayerTalkToMe))
                attached++;
        }

        return attached;
    }

    static bool PackageHasDisqualifyingActions(GameDatabase db, GameRecord package)
    {
        var visitedLines = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<GameRecord>();

        foreach (var dialogRef in package.GetReferences("dialogs"))
        {
            if (string.Equals(dialogRef.TargetStringId, GenericHiveRecruitDialogueId, StringComparison.Ordinal))
                continue;

            if (db.Find(dialogRef.TargetStringId) is not { Type: FcsRecordType.Dialogue } dialogue)
                continue;

            foreach (var lineRef in dialogue.GetReferences("lines"))
            {
                if (visitedLines.Add(lineRef.TargetStringId)
                    && db.Find(lineRef.TargetStringId) is { Type: FcsRecordType.DialogueLine } line)
                {
                    stack.Push(line);
                }
            }
        }

        while (stack.Count > 0)
        {
            var line = stack.Pop();
            foreach (var effectRef in line.GetReferences("effects"))
            {
                if (db.Find(effectRef.TargetStringId) is not { Type: FcsRecordType.DialogAction } action)
                    continue;

                int actionCode = action.GetInt("action name", -1);
                if (actionCode is DialogueActions.Trade
                    or DialogueActions.JoinSquadFast
                    or DialogueActions.JoinSquadWithEdit
                    or DialogueActions.CharacterEditor)
                {
                    return true;
                }
            }

            foreach (var childRef in line.GetReferences("lines"))
            {
                if (visitedLines.Add(childRef.TargetStringId)
                    && db.Find(childRef.TargetStringId) is { Type: FcsRecordType.DialogueLine } child)
                {
                    stack.Push(child);
                }
            }
        }

        return false;
    }
}
