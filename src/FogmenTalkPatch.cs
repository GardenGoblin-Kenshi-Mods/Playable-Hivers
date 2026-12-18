using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Perception;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Shared constants and runtime state for pointer hostility override, exact vanilla <c>/WREE/!</c>
/// scream mirroring, and recruitment sense-tag invalidation.
/// (Wild same-Hive <see cref="TalkOrder"/> unblocking is handled natively by
/// <see cref="HiveTalkOrderTaker"/> via API v9 <see cref="Meitou.Simulation.Player.IOrderTaker"/>;
/// recruitment race-swapping is handled natively by <see cref="HiverCompatNormalizationSystem"/>.)
/// </summary>
static class FogmenTalkRuntime
{
    /// <summary>Root NPC <c>/WREE/!</c> greeting line ID in <c>PlayableHivers.mod</c>.</summary>
    public const string RecruitRootLineId = "57-PlayableHivers.mod";

    /// <summary>Player <c>(recruit)</c> reply line ID in <c>PlayableHivers.mod</c>.</summary>
    public const string RecruitReplyLineId = "58-PlayableHivers.mod";

    static SettingsBridge? _bridge;
    static Action<string>? _log;
    static PlayableHiversTranslator _translator = PlayableHiversTranslator.English;
    static volatile FactionRelations? _relations;

    // Host-thread-only frame state populated from ModContext.AddFrame before PointerView runs.
    static WorldSnapshot? _latestSnapshot;
    static IReadOnlyList<CharacterId> _latestSelected = [];
    static int _lastWorldNumber = -1;

    internal static SettingsBridge? Bridge => _bridge;
    internal static Action<string>? Log => _log;

    internal static void Bind(SettingsBridge bridge, Action<string>? log = null, PlayableHiversTranslator? translator = null)
    {
        _bridge = bridge;
        _log = log;
        _translator = translator ?? PlayableHiversTranslator.English;
        _relations = null;
        _latestSnapshot = null;
        _latestSelected = [];
    }

    internal static void BindRelations(FactionRelations? relations) => _relations = relations;

    internal static void Reset()
    {
        _bridge = null;
        _log = null;
        _translator = PlayableHiversTranslator.English;
        _relations = null;
        _latestSnapshot = null;
        _latestSelected = [];
        _lastWorldNumber = -1;
    }

    /// <summary>Updates host-thread frame snapshot and selection cache from <see cref="Meitou.Modding.ModContext.AddFrame"/>.</summary>
    internal static void UpdateFrame(WorldSnapshot? snapshot, IReadOnlyList<CharacterId> selected, int worldNumber = -1)
    {
        if (snapshot is null || (_lastWorldNumber != -1 && worldNumber != -1 && worldNumber != _lastWorldNumber))
        {
            _latestSnapshot = snapshot;
            _latestSelected = snapshot is null ? [] : selected;
            if (worldNumber != -1)
                _lastWorldNumber = worldNumber;
            return;
        }

        if (worldNumber != -1)
            _lastWorldNumber = worldNumber;
        _latestSnapshot = snapshot;
        _latestSelected = selected;
    }

    /// <summary>Formats the mirrored recruitment reply (<c>&lt;scream&gt; (recruit)</c>) through the active mod translator.</summary>
    internal static string TranslateRecruitChoice(string npcScream) =>
        _translator.TrFormat("{1} (recruit)", npcScream);

    static readonly Type? s_conversationType = AccessTools.Inner(typeof(DialogueSystem), "Conversation");
    internal static readonly FieldInfo? s_conversationTextField =
        s_conversationType is null ? null : AccessTools.Field(s_conversationType, "Text");
    internal static readonly FieldInfo? s_conversationChoicesField =
        s_conversationType is null ? null : AccessTools.Field(s_conversationType, "Choices");

    internal static readonly Type? s_pointerViewType =
        typeof(Meitou.Game.Ui.UiMenuContext).Assembly.GetType("Meitou.Game.Ui.PointerView")
        ?? AccessTools.TypeByName("Meitou.Game.Ui.PointerView");
    static readonly FieldInfo? s_senseEntryListField = AccessTools.Field(typeof(SenseBlock), "EntryList");
    static readonly FieldInfo? s_senseEntryBaseField = AccessTools.Field(typeof(SenseEntry), "Base");

    internal static bool IsConversationAccessorReady =>
        s_conversationTextField is not null && s_conversationChoicesField is not null;

    internal static bool IsSenseAccessorReady =>
        s_senseEntryListField is not null && s_senseEntryBaseField is not null;

    const SenseTag RelationSenseTags = SenseTag.Enemy | SenseTag.Neutral | SenseTag.Ally;

    /// <summary>
    /// Resolves the lead player character matching <c>PlayerInterface.QuickOrderFor</c>: the selected
    /// character nearest to <paramref name="target"/>, or when nothing is selected, the nearest player character,
    /// using only the immutable <see cref="WorldSnapshot"/> cached on the host thread.
    /// </summary>
    internal static CharacterSnapshot? ResolveNearestLead(
        WorldSnapshot snapshot,
        IReadOnlyList<CharacterId> selected,
        CharacterSnapshot target)
    {
        if (selected.Count > 0)
        {
            CharacterSnapshot? nearestSelected = null;
            float bestSelectedDistanceSquared = float.PositiveInfinity;
            var characters = snapshot.Characters;
            for (int i = 0; i < characters.Count; i++)
            {
                var candidate = characters[i];
                if (!ContainsId(selected, candidate.Id)
                    || candidate.Body is { Dead: true } or { Unconscious: true }
                    || !PlayerFactionHelper.IsViewerControlled(snapshot, candidate))
                {
                    continue;
                }

                float distanceSquared = Vector3.DistanceSquared(candidate.Position, target.Position);
                if (distanceSquared < bestSelectedDistanceSquared)
                {
                    bestSelectedDistanceSquared = distanceSquared;
                    nearestSelected = candidate;
                }
            }

            if (nearestSelected is not null)
                return nearestSelected;
        }

        CharacterSnapshot? nearestPlayer = null;
        float bestPlayerDistanceSquared = float.PositiveInfinity;
        var allCharacters = snapshot.Characters;
        for (int i = 0; i < allCharacters.Count; i++)
        {
            var candidate = allCharacters[i];
            if (candidate.Body is { Dead: true } or { Unconscious: true }
                || !PlayerFactionHelper.IsViewerControlled(snapshot, candidate))
            {
                continue;
            }

            float distanceSquared = Vector3.DistanceSquared(candidate.Position, target.Position);
            if (distanceSquared < bestPlayerDistanceSquared)
            {
                bestPlayerDistanceSquared = distanceSquared;
                nearestPlayer = candidate;
            }
        }

        return nearestPlayer;
    }

    static bool ContainsId(IReadOnlyList<CharacterId> ids, CharacterId target)
    {
        for (int i = 0; i < ids.Count; i++)
        {
            if (ids[i] == target)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Returns whether hover/standing pointer hostility should be suppressed on <paramref name="target"/>
    /// because <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> is On, <paramref name="target"/>
    /// is an unprovoked wild NPC Hiver, and the nearest lead character belongs to the same <see cref="HiveId"/>.
    /// Reads exclusively from the host-thread <see cref="WorldSnapshot"/> and its
    /// <see cref="SameHiveProvocationSnapshot"/> extra (lock-free, safe under <c>TickAhead</c>).
    /// </summary>
    internal static bool ShouldSuppressPointerHostility(CharacterSnapshot target)
    {
        if (target.IsPlayer || target.InCombat || target.FightsPlayer)
            return false;

        var snapshot = _latestSnapshot;
        if (snapshot is null)
            return false;

        bool recognize = snapshot.Extra<PlayableHiversServerRulesSnapshot>()?.NpcDeadhiveRecognizePlayerDeadhive
            ?? (_bridge?.LiveNpcDeadhiveRecognizePlayerDeadhive() ?? false);
        if (!recognize)
            return false;

        string targetRaceId = target.Appearance?.Race?.StringId ?? "";
        if (!HiveLineageRegistry.TryGetNpcHive(_relations, target.Faction, targetRaceId, out var targetHive))
            return false;

        var nearestLead = ResolveNearestLead(snapshot, _latestSelected, target);
        if (nearestLead is null)
            return false;

        string leadRaceId = nearestLead.Appearance?.Race?.StringId ?? "";
        if (!HiveLineageRegistry.TryGetPlayableHive(leadRaceId, out var leadHive) || leadHive != targetHive)
            return false;

        if (snapshot.Extra<SameHiveProvocationSnapshot>() is { } provocations
            && provocations.Contains(target.Id, nearestLead.Id))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Clears cached <see cref="SenseEntry"/> relation tags involving a newly recruited character so nearby
    /// characters recompute hostility on their next scan instead of holding stale <c>SenseEntry.Base</c> tags.
    /// </summary>
    internal static void InvalidateRecruitSenseTags(World world, int recruitSlot)
    {
        if (s_senseEntryListField is null || s_senseEntryBaseField is null)
            return;

        if (world.SystemOf<AggroSystem>() is not { } aggro)
            return;

        var characters = world.Characters;
        if (recruitSlot < 0 || recruitSlot >= characters.HighWater || recruitSlot >= characters.Previous.Length)
            return;

        int recruitGeneration = characters.Previous[recruitSlot].Generation;

        if (aggro.SensesOf(recruitSlot) is { } recruitBlock
            && s_senseEntryListField.GetValue(recruitBlock) is List<SenseEntry> recruitEntries)
        {
            for (int index = 0; index < recruitEntries.Count; index++)
                ClearCachedRelationTag(recruitEntries, index);
        }

        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        for (int otherSlot = 0; otherSlot < highWater; otherSlot++)
        {
            if (otherSlot == recruitSlot)
                continue;

            if (aggro.SensesOf(otherSlot) is not { } otherBlock)
                continue;

            int entryIndex = otherBlock.IndexOf(recruitSlot, recruitGeneration);
            if (entryIndex < 0)
                continue;

            if (s_senseEntryListField.GetValue(otherBlock) is List<SenseEntry> otherEntries
                && entryIndex < otherEntries.Count)
            {
                ClearCachedRelationTag(otherEntries, entryIndex);
            }
        }
    }

    static void ClearCachedRelationTag(List<SenseEntry> entries, int index)
    {
        if (s_senseEntryBaseField is null)
            return;

        object boxedEntry = entries[index];
        s_senseEntryBaseField.SetValue(boxedEntry, SenseTag.None);
        var clearedEntry = (SenseEntry)boxedEntry;
        clearedEntry.Tags &= ~RelationSenseTags;
        entries[index] = clearedEntry;
    }
}

/// <summary>
/// Mirrors the NPC Fogman's exact rolled <c>/WREE/!</c> scream onto the player's <c>(recruit)</c> reply choice
/// (for example <c>WWRRREEEEEEE!</c> → <c>WWRRREEEEEEE! (recruit)</c>) with zero invented prose.
/// </summary>
[HarmonyPatch]
static class FogmenOfferScreamMirrorPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(DialogueSystem), "Offer");

    internal static bool Prepare() =>
        TargetMethod() is not null
        && FogmenTalkRuntime.s_conversationTextField is not null
        && FogmenTalkRuntime.s_conversationChoicesField is not null;

    internal static void Postfix(object c, DialogueNode line)
    {
        if (!string.Equals(line.StringId, FogmenTalkRuntime.RecruitRootLineId, StringComparison.Ordinal))
            return;

        if (FogmenTalkRuntime.s_conversationTextField?.GetValue(c) is not string npcScream
            || string.IsNullOrWhiteSpace(npcScream))
        {
            return;
        }

        if (FogmenTalkRuntime.s_conversationChoicesField?.GetValue(c) is not List<(DialogueNode? Reply, string Text, string? Shown)> choices)
            return;

        string internalMirrored = $"{npcScream} (recruit)";
        string shownMirrored = FogmenTalkRuntime.TranslateRecruitChoice(npcScream);
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i].Reply is { } reply
                && string.Equals(reply.StringId, FogmenTalkRuntime.RecruitReplyLineId, StringComparison.Ordinal))
            {
                choices[i] = (reply, internalMirrored, shownMirrored);
            }
        }
    }
}

/// <summary>
/// Makes unprovoked same-Hive wild NPC Hivers appear non-hostile to a matching playable Hiver lead when
/// <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> is On so hover/right-click yields the Talk
/// or neutral cursor instead of Attack.
/// </summary>
[HarmonyPatch]
static class FogmenPointerHostilePatch
{
    internal static MethodInfo? TargetMethod() =>
        FogmenTalkRuntime.s_pointerViewType is null
            ? null
            : AccessTools.DeclaredMethod(FogmenTalkRuntime.s_pointerViewType, "Hostile", [typeof(CharacterSnapshot)]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(CharacterSnapshot c, ref bool __result)
    {
        if (__result && FogmenTalkRuntime.ShouldSuppressPointerHostility(c))
            __result = false;
    }
}

/// <summary>
/// Mirrors <see cref="FogmenPointerHostilePatch"/> on <c>PointerView.StandingHostile</c> so hovering an
/// unprovoked same-Hive wild NPC Hiver does not flash the red attack sword/outline or sweep them into <c>Attack All</c>.
/// </summary>
[HarmonyPatch]
static class FogmenPointerStandingHostilePatch
{
    internal static MethodInfo? TargetMethod() =>
        FogmenTalkRuntime.s_pointerViewType is null
            ? null
            : AccessTools.DeclaredMethod(FogmenTalkRuntime.s_pointerViewType, "StandingHostile", [typeof(CharacterSnapshot)]);

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(CharacterSnapshot c, ref bool __result)
    {
        if (__result && FogmenTalkRuntime.ShouldSuppressPointerHostility(c))
            __result = false;
    }
}
