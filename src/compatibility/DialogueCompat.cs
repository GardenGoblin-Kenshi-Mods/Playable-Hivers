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
    public const string TargetIsHiveQueenConditionId = "230-PlayableHivers.mod";
    const string QueenRetextureQueenieLineId = "4999116-QueenRetexture.mod";
    const string GenericHiveRecruitDialogueId = "79-PlayableHivers.mod";
    const string DeadhiveRecruitDialogueId = "61-PlayableHivers.mod";
    const string DeadhiveDialoguePackageId = "42043-rebirth.mod";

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
        // rejections, UWE's expanded Hive trader rejections/welcome line when enabled, and QueenRetexture's
        // "QUEENIE!" greeting for Queen caste only) with condition 50-PlayableHivers.mod (DC 400000) and
        // 230-PlayableHivers.mod (DC 400002) so every Hive obeys its live "Western Hivers trade with this Hive" setting.
        int gatedVanillaRejects = GateVanillaWesternShopRejectLines(session);
        int gatedCompatRejects = GateCompatHiveShopRejectLines(session, activeExternalRaces);
        int gatedQueenGreetings = GateQueenRetextureShopGreeting(session);

        // Attach generic Hive recruitment dialogue (79-PlayableHivers.mod) to eligible non-Deadhive mapped Hive NPC packages.
        int attachedPackages = AttachGenericHiveRecruitment(session);

        // Mirror Deadhive Queen (41) and Deadhive Praetorian (1535116) into any loaded competing Deadhive RaceGroup
        // (pru.mod, UnlockedSubraces, UHM, UWE, Playable Praetorian Unlocker) so DC_IS_SAME_RACE_AS_ME resolves identically
        // regardless of load order.
        int syncedDeadhiveGroups = SyncDeadhiveRaceGroupParity(session);

        if (updatedLines > 0 || addedRefs > 0 || fixedRoboticsGate || gatedVanillaRejects > 0 || gatedCompatRejects > 0 || gatedQueenGreetings > 0 || attachedPackages > 0 || syncedDeadhiveGroups > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat dialogue: extended {updatedLines} DialogueLine(s) (+{addedRefs} race ref(s)), fixedRoboticsGate={fixedRoboticsGate}, gatedWesternRejects={gatedVanillaRejects}, gatedCompatRejects={gatedCompatRejects}, gatedQueenGreetings={gatedQueenGreetings}, attachedRecruitPackages={attachedPackages}, deadhiveGroupParity={syncedDeadhiveGroups}"));
        }

        return updatedLines;
    }

    static int SyncDeadhiveRaceGroupParity(CompatEditSession session)
    {
        bool useUweHooks = session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseUweTradeAndFactionHooks),
            defaultValue: true);

        var suppressedDeadhiveGroups = new List<string>
        {
            PlayableRacesUnlocked.DeadhiveGroupId,
            UnlockedSubraces.DeadhiveGroupId,
            QueenRetexture.DeadhiveGroupId,
            HiveLineageRegistry.UhmDeadhiveGroupId,
            HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId,
        };
        if (useUweHooks)
        {
            suppressedDeadhiveGroups.Add(HiveLineageRegistry.UweDeadhiveGroupId);
        }

        string[] deadhiveRaces =
        [
            HiverRaceRegistry.DeadhiveWorkerId,
            HiverRaceRegistry.DeadhiveSoldierId,
            HiverRaceRegistry.DeadhivePrinceId,
            HiverRaceRegistry.DeadhiveQueenId,
            HiverRaceRegistry.DeadhivePraetorianId,
        ];

        int edits = 0;
        foreach (string groupId in suppressedDeadhiveGroups)
        {
            if (session.Data.Find(groupId) is not { Type: FcsRecordType.RaceGroup })
                continue;

            foreach (string raceId in deadhiveRaces)
            {
                if (!session.HasRace(raceId))
                    continue;

                if (session.TryAppendReference(groupId, "races", raceId))
                    edits++;
            }
        }

        // When UseUweTradeAndFactionHooks is Off, strip Deadhive races out of UWE's suppressed Deadhive
        // group (5022194) rather than appending Deadhive Queen onto it, so a late-loaded UWE cannot
        // steal DialogueDatabase.RaceGroupOf() for Worker/Soldier/Prince away from 44-PlayableHivers.mod.
        if (!useUweHooks
            && session.Data.Find(HiveLineageRegistry.UweDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup })
        {
            foreach (string raceId in deadhiveRaces)
            {
                if (session.TryRemoveReference(HiveLineageRegistry.UweDeadhiveGroupId, "races", raceId))
                    edits++;
            }
        }

        // Remove Western & Southern Praetorians from Playable Hive Praetorian Race for Hives Expanded's
        // suppressed group (1535100) so it never steals DC_IS_SAME_RACE_AS_ME RaceGroupOf() away from
        // Western Hive (42901-rebirth.mod) or Southern Hive (1533856-rebirth.mod).
        if (session.Data.Find(HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup })
        {
            foreach (string nonDeadhivePraeId in new[]
            {
                HiverRaceRegistry.WesternPraetorianId,
                HiverRaceRegistry.SouthernPraetorianId,
            })
            {
                if (session.TryRemoveReference(HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId, "races", nonDeadhivePraeId))
                    edits++;
            }
        }

        // Also ensure late-loaded mods cannot leave Southern/Deadhive races inside vanilla Western group 42901-rebirth.mod.
        const string WesternHiveGroupId = "42901-rebirth.mod";
        if (session.Data.Find(WesternHiveGroupId) is { Type: FcsRecordType.RaceGroup })
        {
            foreach (string nonWesternId in new[]
            {
                HiverRaceRegistry.SouthernWorkerId,
                HiverRaceRegistry.SouthernSoldierId,
                HiverRaceRegistry.SouthernPrinceId,
                HiverRaceRegistry.SouthernQueenId,
                HiverRaceRegistry.SouthernPraetorianId,
                HiverRaceRegistry.DeadhiveWorkerId,
                HiverRaceRegistry.DeadhiveSoldierId,
                HiverRaceRegistry.DeadhivePrinceId,
                HiverRaceRegistry.DeadhiveQueenId,
                HiverRaceRegistry.DeadhivePraetorianId,
            })
            {
                if (session.TryRemoveReference(WesternHiveGroupId, "races", nonWesternId))
                    edits++;
            }
        }

        return edits;
    }

    static int GateCompatHiveShopRejectLines(CompatEditSession session, IReadOnlyList<string> activeExternalRaces)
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

        // UWE expanded Hive traders, bars, animal boss, bribe traders, and welcome line (gated when UseUweTradeAndFactionHooks is On).
        if (session.Lineages.HasUniversalWastelandExpansion
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweTradeAndFactionHooks), defaultValue: true))
        {
            foreach (string lineId in UniversalWastelandExpansionCompat.UweHiveShopRejectLineIds)
            {
                if (session.Data.Find(lineId) is not { Type: FcsRecordType.DialogueLine })
                    continue;

                if (session.TryAppendReference(lineId, "conditions", RejectOtherHivesConditionId, value0: 1))
                    gated++;

                foreach (string externalRaceId in activeExternalRaces)
                {
                    if (session.TryAppendReference(lineId, "target race", externalRaceId))
                        gated++;
                }
            }

            if (session.Data.Find(UniversalWastelandExpansionCompat.UweHiveShopWelcomeLineId) is { Type: FcsRecordType.DialogueLine }
                && session.TryAppendReference(UniversalWastelandExpansionCompat.UweHiveShopWelcomeLineId, "conditions", RejectOtherHivesConditionId, value0: 0))
            {
                gated++;
            }
        }

        return gated;
    }

    static int GateQueenRetextureShopGreeting(CompatEditSession session)
    {
        if (session.Data.Find(QueenRetextureQueenieLineId) is not { Type: FcsRecordType.DialogueLine })
            return 0;

        if (session.Data.Find(TargetIsHiveQueenConditionId) is null)
        {
            var cond = session.AddRecord(TargetIsHiveQueenConditionId, FcsRecordType.DialogAction, "Target is Hive Queen");
            cond.Ints["condition name"] = HiveDialogueConditions.TargetIsHiveQueenCode;
            cond.Ints["compare by"] = 0;
            cond.Ints["who"] = 1;
        }

        int edits = 0;
        if (session.TryAppendReference(QueenRetextureQueenieLineId, "conditions", TargetIsHiveQueenConditionId, value0: 1))
            edits++;

        if (session.Data.Find(RejectOtherHivesConditionId) is not null
            && session.TryAppendReference(QueenRetextureQueenieLineId, "conditions", RejectOtherHivesConditionId, value0: 0))
        {
            edits++;
        }

        foreach (string queenId in session.Lineages.GetPlayableIdsByCaste(HiveCaste.Queen))
        {
            if (session.HasRace(queenId)
                && session.TryAppendReference(QueenRetextureQueenieLineId, "target race", queenId))
            {
                edits++;
            }
        }

        return edits;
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

        // Collect shop-squad members (real Kenshi "vendors" key + legacy keys + is trader) and squad-level
        // faction memberships so shopkeepers and non-Hive squad bandits/guards stay excluded.
        var shopSquadCharIds = new HashSet<string>(StringComparer.Ordinal);
        var squadFactionsByChar = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var squad in session.Data.OfType(FcsRecordType.SquadTemplate))
        {
            bool isShopSquad = squad.GetReferences("vendors").Count > 0
                || squad.GetReferences("vendor list").Count > 0
                || squad.GetBool("is trader")
                || squad.GetInt("AI package", 0) != 0 && squad.GetReferences("vendor").Count > 0;

            var squadFactions = squad.GetReferences("faction");
            void RecordMember(string charId)
            {
                if (string.IsNullOrEmpty(charId))
                    return;

                if (isShopSquad)
                    shopSquadCharIds.Add(charId);

                if (squadFactions.Count > 0)
                {
                    if (!squadFactionsByChar.TryGetValue(charId, out var set))
                        squadFactionsByChar[charId] = set = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var factionRef in squadFactions)
                        set.Add(factionRef.TargetStringId);
                }
            }

            foreach (var leader in squad.GetReferences("leader"))
                RecordMember(leader.TargetStringId);
            foreach (var member in squad.GetReferences("squad"))
                RecordMember(member.TargetStringId);
        }

        var candidatePackages = new HashSet<string>(StringComparer.Ordinal);
        var ineligiblePackages = new HashSet<string>(StringComparer.Ordinal);
        var directFallbackCharacters = new List<GameRecord>();

        foreach (var character in session.Data.OfType(FcsRecordType.Character)
                     .OrderBy(record => record.StringId, StringComparer.Ordinal))
        {
            var pkgRefs = character.GetReferences("dialogue package");

            bool isExcluded = character.GetBool("unique")
                || character.GetBool("is trader")
                || character.GetBool("named")
                || character.GetBool("dumb")
                || shopSquadCharIds.Contains(character.StringId)
                || character.GetInt("NPC class", 0) is (int)FundamentalType.Trader or (int)FundamentalType.Diplomat;

            // Explicit character faction takes precedence; if empty, fall back to squad-template factions so
            // non-Hive bandit/guard squads that happen to use Hiver races are never treated as Hive NPCs,
            // and faction-defined Hive NPCs (e.g. hivelife.mod Ashland/Swampland/Sandstorm) inherit race affiliation.
            var effectiveFactionIds = new List<string>();
            var factionRefs = character.GetReferences("faction");
            if (factionRefs.Count > 0)
            {
                foreach (var factionRef in factionRefs)
                {
                    if (!string.IsNullOrEmpty(factionRef.TargetStringId))
                        effectiveFactionIds.Add(factionRef.TargetStringId);
                }
            }
            else if (squadFactionsByChar.TryGetValue(character.StringId, out var squadFactions) && squadFactions.Count > 0)
            {
                effectiveFactionIds.AddRange(squadFactions);
            }

            bool hasExplicitNonHiveFaction = false;
            if (effectiveFactionIds.Count > 0)
            {
                bool anyHiveFaction = false;
                foreach (string factionId in effectiveFactionIds)
                {
                    if (session.Lineages.TryGetFactionHive(factionId, out _))
                    {
                        anyHiveFaction = true;
                        break;
                    }
                }

                if (!anyHiveFaction)
                    hasExplicitNonHiveFaction = true;
            }

            // Standardize race affiliation resolution: explicit character Ref[race] first; when omitted,
            // fall back to effective faction Ref[races] and registered Hive faction affiliation.
            var resolvedRaceIds = new List<string>();
            var raceRefs = character.GetReferences("race");
            if (raceRefs.Count > 0)
            {
                foreach (var raceRef in raceRefs)
                {
                    if (!string.IsNullOrEmpty(raceRef.TargetStringId))
                        resolvedRaceIds.Add(raceRef.TargetStringId);
                }
            }
            else if (!hasExplicitNonHiveFaction && effectiveFactionIds.Count > 0)
            {
                foreach (string factionId in effectiveFactionIds)
                {
                    if (session.Data.Find(factionId) is { Type: FcsRecordType.Faction } faction)
                    {
                        foreach (var factionRaceRef in faction.GetReferences("races"))
                        {
                            if (!string.IsNullOrEmpty(factionRaceRef.TargetStringId))
                                resolvedRaceIds.Add(factionRaceRef.TargetStringId);
                        }
                    }
                }
            }

            bool hasMappedNonDeadhiveRace = false;
            bool hasFactionedHiveRace = false;
            bool hasOnlySameMappedNonDeadhiveRace = false;
            HiveId? singleHive = null;
            if (resolvedRaceIds.Count > 0)
            {
                bool allSameNonDeadhive = true;
                foreach (string raceId in resolvedRaceIds)
                {
                    if (session.Lineages.TryGetNpcHive(raceId, out var hive) && hive != HiveId.Deadhive)
                    {
                        hasMappedNonDeadhiveRace = true;
                        if (session.Lineages.HasRegisteredFactions(hive))
                            hasFactionedHiveRace = true;

                        if (singleHive is null)
                            singleHive = hive;
                        else if (singleHive.Value != hive)
                            allSameNonDeadhive = false;
                    }
                    else
                    {
                        allSameNonDeadhive = false;
                    }
                }

                hasOnlySameMappedNonDeadhiveRace = hasMappedNonDeadhiveRace && allSameNonDeadhive;
            }
            else if (!hasExplicitNonHiveFaction && effectiveFactionIds.Count > 0)
            {
                bool allSameNonDeadhive = true;
                foreach (string factionId in effectiveFactionIds)
                {
                    if (session.Lineages.TryGetFactionHive(factionId, out var hive) && hive != HiveId.Deadhive)
                    {
                        hasMappedNonDeadhiveRace = true;
                        hasFactionedHiveRace = true;
                        if (singleHive is null)
                            singleHive = hive;
                        else if (singleHive.Value != hive)
                            allSameNonDeadhive = false;
                    }
                    else
                    {
                        allSameNonDeadhive = false;
                    }
                }

                hasOnlySameMappedNonDeadhiveRace = hasMappedNonDeadhiveRace && allSameNonDeadhive;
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

            bool isOwnTemplate = character.StringId.EndsWith("-PlayableHivers.mod", StringComparison.Ordinal);
            if (!isOwnTemplate
                && !isExcluded
                && !hasExplicitNonHiveFaction
                && hasOnlySameMappedNonDeadhiveRace
                && !CharacterHasDisqualifyingDirectDialogue(session.Data, character))
            {
                directFallbackCharacters.Add(character);
            }
        }

        // Tier 1: attach directly to pure Hive DialoguePackages with no excluded co-users or disqualifying actions.
        int attached = 0;
        var attachedPackages = new HashSet<string>(StringComparer.Ordinal);
        var packageDisqualifiedCache = new Dictionary<string, bool>(StringComparer.Ordinal);

        bool IsPackageDisqualified(string pkgId)
        {
            if (packageDisqualifiedCache.TryGetValue(pkgId, out bool cached))
                return cached;

            bool disqualified = session.Data.Find(pkgId) is { Type: FcsRecordType.DialoguePackage } pkg
                && PackageHasDisqualifyingActions(session.Data, pkg);
            packageDisqualifiedCache[pkgId] = disqualified;
            return disqualified;
        }

        foreach (string pkgId in candidatePackages.OrderBy(static id => id, StringComparer.Ordinal))
        {
            if (ineligiblePackages.Contains(pkgId) || string.Equals(pkgId, DeadhiveDialoguePackageId, StringComparison.Ordinal))
                continue;

            if (session.Data.Find(pkgId) is not { Type: FcsRecordType.DialoguePackage })
                continue;

            if (IsPackageDisqualified(pkgId))
                continue;

            if (session.TryAppendReference(pkgId, "dialogs", GenericHiveRecruitDialogueId, value0: DialogueEvents.PlayerTalkToMe))
                attached++;
            attachedPackages.Add(pkgId);
        }

        // Tier 2: for individually eligible generic Hive NPCs whose shared package was skipped (because a unique
        // boss, diplomat, named barfly, or non-Hive character co-uses it) or that have no dialogue package at all,
        // attach 79-PlayableHivers.mod to the character's own "dialogue" reference so co-users stay untouched.
        foreach (var character in directFallbackCharacters)
        {
            bool alreadyCovered = false;
            bool hasDisqualifiedPackage = false;
            foreach (var pkgRef in character.GetReferences("dialogue package"))
            {
                string pkgId = pkgRef.TargetStringId;
                if (string.IsNullOrEmpty(pkgId))
                    continue;

                if (string.Equals(pkgId, DeadhiveDialoguePackageId, StringComparison.Ordinal)
                    || attachedPackages.Contains(pkgId))
                {
                    alreadyCovered = true;
                    break;
                }

                if (IsPackageDisqualified(pkgId))
                {
                    hasDisqualifiedPackage = true;
                    break;
                }
            }

            if (alreadyCovered || hasDisqualifiedPackage)
                continue;

            if (session.TryAppendReference(character.StringId, "dialogue", GenericHiveRecruitDialogueId))
                attached++;
        }

        return attached;
    }

    static bool CharacterHasDisqualifyingDirectDialogue(GameDatabase db, GameRecord character)
    {
        var directRefs = character.GetReferences("dialogue");
        if (directRefs.Count == 0)
            return false;

        var visitedLines = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<GameRecord>();
        foreach (var dialogRef in directRefs)
        {
            if (string.Equals(dialogRef.TargetStringId, GenericHiveRecruitDialogueId, StringComparison.Ordinal)
                || string.Equals(dialogRef.TargetStringId, DeadhiveRecruitDialogueId, StringComparison.Ordinal))
            {
                continue;
            }

            if (db.Find(dialogRef.TargetStringId) is { Type: FcsRecordType.Dialogue } dialogue)
                EnqueueDialogueLines(db, dialogue, visitedLines, stack);
        }

        return LinesHaveDisqualifyingActions(db, visitedLines, stack, allowJoinActions: false);
    }

    static bool PackageHasDisqualifyingActions(GameDatabase db, GameRecord package)
    {
        foreach (var dialogRef in package.GetReferences("dialogs"))
        {
            string dlgId = dialogRef.TargetStringId;
            if (string.Equals(dlgId, GenericHiveRecruitDialogueId, StringComparison.Ordinal)
                || string.Equals(dlgId, DeadhiveRecruitDialogueId, StringComparison.Ordinal))
            {
                continue;
            }

            if (db.Find(dlgId) is not { Type: FcsRecordType.Dialogue } dialogue)
                continue;

            bool isExemptSharedJoin = HiveDialogueConditions.ExemptSharedJoinDialogueIds.Contains(dlgId);
            var visitedLines = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<GameRecord>();
            EnqueueDialogueLines(db, dialogue, visitedLines, stack);
            if (LinesHaveDisqualifyingActions(db, visitedLines, stack, allowJoinActions: isExemptSharedJoin))
                return true;
        }

        return false;
    }

    static void EnqueueDialogueLines(GameDatabase db, GameRecord dialogue, HashSet<string> visitedLines, Stack<GameRecord> stack)
    {
        foreach (var lineRef in dialogue.GetReferences("lines"))
        {
            if (visitedLines.Add(lineRef.TargetStringId)
                && db.Find(lineRef.TargetStringId) is { Type: FcsRecordType.DialogueLine } line)
            {
                stack.Push(line);
            }
        }
    }

    static bool LinesHaveDisqualifyingActions(
        GameDatabase db,
        HashSet<string> visitedLines,
        Stack<GameRecord> stack,
        bool allowJoinActions)
    {
        while (stack.Count > 0)
        {
            var line = stack.Pop();
            foreach (var effectRef in line.GetReferences("effects"))
            {
                if (db.Find(effectRef.TargetStringId) is not { Type: FcsRecordType.DialogAction } action)
                    continue;

                int actionCode = action.GetInt("action name", -1);
                if (actionCode is DialogueActions.Trade or DialogueActions.CharacterEditor)
                    return true;

                if (!allowJoinActions && actionCode is DialogueActions.JoinSquadFast or DialogueActions.JoinSquadWithEdit)
                    return true;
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
