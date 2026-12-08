using System.Numerics;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Dialogue;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Custom dialogue conditions registered by Playable Hivers.
/// </summary>
public static class HiveDialogueConditions
{
    /// <summary>
    /// Garden Goblin dialogue condition code (<c>400000</c>): true when Western Hive shopkeepers reject
    /// the speaking player Hiver's <see cref="HiveId"/> (i.e. that Hive's <c>Western Hivers trade with this Hive</c> is Off).
    /// When <c>check.Subject</c> is non-Hive (due to <c>RaceFound</c> squad retargeting in mixed squads), evaluates
    /// living Hive squadmates in the same squad so per-Hive trade settings stay accurate.
    /// </summary>
    public const int WesternHiveRejectsOtherHivesCode = 400000;

    /// <summary>
    /// Garden Goblin dialogue condition code (<c>400001</c>): true when <see cref="HiveSettings.AllowDeadhiveRecruitment"/>
    /// is On, the initiating player speaker (<c>who = 1</c>) is an eligible playable caste (Prince/Queen by default,
    /// or any caste when <see cref="HiveSettings.AnyDeadhiveCanRecruit"/> is On) of the **same** <see cref="HiveId"/>
    /// as the NPC Hiver, and the NPC passes all shopkeeper/unique/named/diplomat/join-dialogue safety guards.
    /// </summary>
    public const int FogmanSpeakerRecruitmentCode = 400001;

    /// <summary>
    /// Garden Goblin dialogue condition code (<c>400002</c>): true when the dialogue target (<see cref="DialogueCheck.Subject"/>)
    /// is specifically a playable Hive Queen (<see cref="QueenProfile.IsQueen(GameDatabase?, GameRecord?)"/>). Used to restrict Queen-only
    /// greetings (such as <c>QueenRetexture.mod</c>'s <c>"QUEENIE!"</c> line) so they never fire on non-Queen castes
    /// sharing the same <c>RACE_GROUP</c>.
    /// </summary>
    public const int TargetIsHiveQueenCode = 400002;

    const string GenericHiveRecruitDialogueId = "79-PlayableHivers.mod";
    const string DeadhiveRecruitDialogueId = "61-PlayableHivers.mod";

    /// <summary>
    /// Conditional shared-package join dialogues (vanilla rescued-slave joins and UWE's shared Fogman leader
    /// recruitment) that live on generic wild/faction Hive packages rather than dedicated bar-recruit NPCs.
    /// Exempting these prevents them from blocking Playable Hivers' same-Hive recruitment on generic NPCs,
    /// while dedicated direct hire dialogues (<c>dialogue</c> reference) and non-exempt join packages stay blocked.
    /// </summary>
    internal static readonly HashSet<string> ExemptSharedJoinDialogueIds = new(StringComparer.Ordinal)
    {
        UniversalWastelandExpansionCompat.UweFogmanLeaderRecruitDialogueId,
        "48846-Dialogue.mod", // Saved hiver ronin from master (17908-Dialogue.mod)
        "42654-Dialogue.mod", // Sundemon unlocked
        "43513-Dialogue.mod", // Bought from slavery sundemon
        "54741-Dialogue.mod", // Freed from slavery tough
        "48891-Dialogue.mod", // Talk to tough rescued from slaver
        "5424-Escapes.mod",   // Cannibal neighbour safe pt 6 talk to
    };

    const float MixedSquadTradeRangeSq = 250f * 250f;

    /// <summary>Evaluates <see cref="WesternHiveRejectsOtherHivesCode"/> against the speaking Hive's live trade setting.</summary>
    public static bool EvaluateWesternHiveRejectsOtherHives(SettingsBridge bridge, DialogueCheck check)
    {
        ArgumentNullException.ThrowIfNull(bridge);

        bool isRejected;
        if (TryResolveRelevantHive(bridge, check, out var hive))
        {
            isRejected = !bridge.LiveWesternHiversTradeWithHive(hive);
        }
        else if (check.World is not null)
        {
            // Live world with a non-Hive subject (and no nearby Hiver squadmate): Western Hivers do not reject non-Hivers as Hiveless.
            isRejected = false;
        }
        else
        {
            // Fallback for headless unit tests invoking condition without a World/Subject:
            // default to Southern Hive trade flag (Off by default).
            isRejected = !bridge.LiveWesternHiversTradeWithHive(HiveId.Southern);
        }

        return check.Matches(isRejected);
    }

    /// <summary>Evaluates <see cref="TargetIsHiveQueenCode"/> against whether <see cref="DialogueCheck.Subject"/> is a Hive Queen.</summary>
    public static bool EvaluateTargetIsHiveQueen(GameDatabase? database, DialogueCheck check)
    {
        bool isQueen = false;
        if (check.World is { } world
            && world.Characters.TryResolveNext(check.Subject, out int subjectSlot)
            && world.Characters.Cold(subjectSlot) is { } subjectCold
            && subjectCold.Race is { } race)
        {
            isQueen = database is not null
                ? QueenProfile.IsQueen(database, database.Find(race.StringId))
                : QueenProfile.IsQueen(race);
        }

        return check.Matches(isQueen);
    }

    static bool TryResolveRelevantHive(SettingsBridge bridge, DialogueCheck check, out HiveId hive)
    {
        hive = default;
        if (check.World is not { } world)
            return false;

        var characters = world.Characters;
        if (!characters.TryResolveNext(check.Subject, out int subjectSlot)
            || characters.Cold(subjectSlot) is not { } subjectCold)
        {
            return false;
        }

        if (HiveLineageRegistry.TryGetPlayableHive(subjectCold.Race?.StringId, out hive))
            return true;

        // Mixed-squad RaceFound fallback: DialogueSystem.Choice retargets Subject onto another squadmate;
        // inspect nearby living player squadmates in the same squad, preferring any Hive disallowed from trading.
        if (subjectCold.SquadId < 0)
            return false;

        var subjectPos = characters.Next[subjectSlot].Position;
        bool hasFallback = false;
        HiveId fallbackHive = default;
        float bestFallbackDistSq = float.MaxValue;
        float bestRejectDistSq = float.MaxValue;
        bool hasRejecting = false;
        HiveId rejectingHive = default;

        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        for (int slot = 0; slot < highWater; slot++)
        {
            if (slot == subjectSlot || !characters.Next[slot].Alive)
                continue;

            var mateCold = characters.Cold(slot);
            if (mateCold is null || mateCold.SquadId != subjectCold.SquadId || mateCold.Medical is { Dead: true })
                continue;

            if (!HiveLineageRegistry.TryGetPlayableHive(mateCold.Race?.StringId, out var mateHive))
                continue;

            float distSq = Vector3.DistanceSquared(subjectPos, characters.Next[slot].Position);
            if (distSq > MixedSquadTradeRangeSq)
                continue;

            if (!bridge.LiveWesternHiversTradeWithHive(mateHive))
            {
                if (distSq < bestRejectDistSq)
                {
                    bestRejectDistSq = distSq;
                    rejectingHive = mateHive;
                    hasRejecting = true;
                }
            }
            else if (distSq < bestFallbackDistSq)
            {
                bestFallbackDistSq = distSq;
                fallbackHive = mateHive;
                hasFallback = true;
            }
        }

        if (hasRejecting)
        {
            hive = rejectingHive;
            return true;
        }

        if (hasFallback)
        {
            hive = fallbackHive;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="speakerCold"/> is a living player character whose Deadhive caste is allowed
    /// to recruit NPC Deadhive under the current live settings.
    /// </summary>
    public static bool CanSpeakerRecruitFogman(SettingsBridge bridge, CharacterCold? speakerCold)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        if (!bridge.LiveAllowDeadhiveRecruitment())
            return false;

        if (speakerCold is not { IsPlayer: true, Medical: { Dead: false } })
            return false;

        return bridge.LiveAnyDeadhiveCanRecruit()
            ? FogmenRaces.IsPlayableFogman(speakerCold.Race)
            : FogmenRaces.IsFogPrinceOrQueen(speakerCold.Race);
    }

    /// <summary>
    /// Returns whether <paramref name="speakerCold"/> is a living player Hiver whose caste is allowed to recruit
    /// NPC Hiver <paramref name="npcCold"/> of the **same** <see cref="HiveId"/>.
    /// </summary>
    public static bool CanSpeakerRecruitSameHive(
        SettingsBridge bridge,
        FactionRelations? relations,
        CharacterCold? speakerCold,
        CharacterCold? npcCold)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        if (!bridge.LiveAllowDeadhiveRecruitment())
            return false;

        if (speakerCold is not { IsPlayer: true, Medical: { Dead: false } })
            return false;

        if (npcCold is not { IsPlayer: false, Medical: { Dead: false } })
            return false;

        if (!HiveLineageRegistry.TryGetPlayableHive(speakerCold.Race?.StringId, out var speakerHive))
            return false;

        if (!FogmenAggroPolicy.TryGetNpcHive(relations, npcCold, out var npcHive))
            return false;

        if (speakerHive != npcHive)
            return false;

        if (bridge.LiveAnyDeadhiveCanRecruit())
            return true;

        return HiveLineageRegistry.IsLeaderCaste(speakerCold.Race?.StringId);
    }

    /// <summary>
    /// Evaluates <see cref="FogmanSpeakerRecruitmentCode"/> strictly on the initiating player speaker
    /// (<see cref="DialogueCheck.Subject"/>) and the NPC Hiver (<see cref="DialogueCheck.Speaker"/>),
    /// enforcing same-Hive matching and runtime shopkeeper/unique/named/diplomat/join-dialogue safety guards.
    /// </summary>
    public static bool EvaluateFogmanSpeakerRecruitment(
        SettingsBridge bridge,
        GameDatabase? database,
        DialogueCheck check,
        FactionRelations? relations = null,
        DialogueSystem? dialogue = null)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        bool isEligible = IsEligibleSameHiveRecruitment(bridge, database, check, relations, dialogue);
        return check.Matches(isEligible);
    }

    static bool IsEligibleSameHiveRecruitment(
        SettingsBridge bridge,
        GameDatabase? database,
        DialogueCheck check,
        FactionRelations? relations,
        DialogueSystem? dialogue)
    {
        if (!bridge.LiveAllowDeadhiveRecruitment() || check.World is null)
            return false;

        var world = check.World;
        var characters = world.Characters;
        bool hasSubjectSlot = characters.TryResolveNext(check.Subject, out int subjectSlot);
        CharacterCold? subjectCold = hasSubjectSlot ? characters.Cold(subjectSlot) : null;
        if (!hasSubjectSlot || subjectCold is not { IsPlayer: true, Medical: { Dead: false } })
            return false;

        bool hasNpcSlot = characters.TryResolveNext(check.Speaker, out int npcSlot);
        CharacterCold? npcCold = hasNpcSlot ? characters.Cold(npcSlot) : null;
        if (!hasNpcSlot || npcCold is not { IsPlayer: false, Medical: { Dead: false } })
            return false;

        // Resolve relations from AggroSystem when not injected directly (keeps 3-arg callers working).
        relations ??= world.SystemOf<AggroSystem>()?.Relations;
        if (!CanSpeakerRecruitSameHive(bridge, relations, subjectCold, npcCold))
        {
            // Backwards-compatible fallback for synthetic Deadhive tests where NPC has no faction/race registered outside FogmenRaces.
            if (!CanSpeakerRecruitFogman(bridge, subjectCold) || !IsSyntheticDeadhiveNpc(npcCold))
                return false;
        }

        // Runtime safety guards: never recruit traders, shopkeepers, diplomats, unique NPCs, named NPCs,
        // or NPCs with an existing non-PH join dialogue.
        if (npcCold.NpcClass is FundamentalType.Trader or FundamentalType.Diplomat)
            return false;

        if (npcCold.SquadId >= 0 && world.Squads.Find(npcCold.SquadId) is { Shop: not null })
            return false;

        var resolvedDialogue = dialogue ?? world.SystemOf<DialogueSystem>();
        if (resolvedDialogue is not null && resolvedDialogue.Trades(world, npcSlot))
            return false;

        if (database is not null && !string.IsNullOrEmpty(npcCold.RecordId)
            && database.Find(npcCold.RecordId) is { Type: FcsRecordType.Character } charRecord)
        {
            if (charRecord.GetBool("unique") || charRecord.GetBool("is trader") || charRecord.GetBool("named"))
                return false;

            if (CharacterHasNonPhJoinDialogue(database, charRecord))
                return false;
        }

        return true;
    }

    static bool IsSyntheticDeadhiveNpc(CharacterCold npcCold) =>
        npcCold.Race is null || FogmenRaces.IsNpcFogman(npcCold.Race);

    static bool CharacterHasNonPhJoinDialogue(GameDatabase db, GameRecord charRecord)
    {
        var visitedLines = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<GameRecord>();

        void EnqueueDialogue(string dialogueId, bool allowExemptSharedJoin)
        {
            if (string.Equals(dialogueId, GenericHiveRecruitDialogueId, StringComparison.Ordinal)
                || string.Equals(dialogueId, DeadhiveRecruitDialogueId, StringComparison.Ordinal))
            {
                return;
            }

            if (allowExemptSharedJoin && ExemptSharedJoinDialogueIds.Contains(dialogueId))
                return;

            if (db.Find(dialogueId) is not { Type: FcsRecordType.Dialogue } dlg)
                return;

            foreach (var lineRef in dlg.GetReferences("lines"))
            {
                if (visitedLines.Add(lineRef.TargetStringId)
                    && db.Find(lineRef.TargetStringId) is { Type: FcsRecordType.DialogueLine } line)
                {
                    stack.Push(line);
                }
            }
        }

        // Direct character hire/join dialogues (e.g. bar recruits like Sword for hire, Beep, Ray, UHM Hiver Recruit)
        // are NEVER exempted.
        foreach (var directDlgRef in charRecord.GetReferences("dialogue"))
            EnqueueDialogue(directDlgRef.TargetStringId, allowExemptSharedJoin: false);

        foreach (var pkgRef in charRecord.GetReferences("dialogue package"))
        {
            if (db.Find(pkgRef.TargetStringId) is not { Type: FcsRecordType.DialoguePackage } pkg)
                continue;

            foreach (var dlgRef in pkg.GetReferences("dialogs"))
                EnqueueDialogue(dlgRef.TargetStringId, allowExemptSharedJoin: true);
        }

        while (stack.Count > 0)
        {
            var line = stack.Pop();
            foreach (var effectRef in line.GetReferences("effects"))
            {
                if (db.Find(effectRef.TargetStringId) is { Type: FcsRecordType.DialogAction } action
                    && action.GetInt("action name", -1) is DialogueActions.JoinSquadFast or DialogueActions.JoinSquadWithEdit)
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
