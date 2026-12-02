using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Game.Host;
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
/// <see cref="HiveTalkOrderTaker"/> via API v4 <see cref="Meitou.Simulation.Player.IOrderTaker"/>;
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
    static FactionRelations? _relations;

    internal static SettingsBridge? Bridge => _bridge;
    internal static Action<string>? Log => _log;

    internal static void Bind(SettingsBridge bridge, Action<string>? log = null, PlayableHiversTranslator? translator = null)
    {
        _bridge = bridge;
        _log = log;
        _translator = translator ?? PlayableHiversTranslator.English;
        _relations = null;
    }

    internal static void BindRelations(FactionRelations? relations) => _relations = relations;

    /// <summary>Formats the mirrored recruitment reply (<c>&lt;scream&gt; (recruit)</c>) through the active mod translator.</summary>
    internal static string TranslateRecruitChoice(string npcScream) =>
        _translator.TrFormat("{1} (recruit)", npcScream);

    static readonly Type? s_conversationType = AccessTools.Inner(typeof(DialogueSystem), "Conversation");
    internal static readonly FieldInfo? s_conversationTextField =
        s_conversationType is null ? null : AccessTools.Field(s_conversationType, "Text");
    internal static readonly FieldInfo? s_conversationChoicesField =
        s_conversationType is null ? null : AccessTools.Field(s_conversationType, "Choices");

    internal static readonly Type? s_pointerViewType = AccessTools.TypeByName("Meitou.Game.Ui.PointerView");
    static readonly FieldInfo? s_pointerPlayerField = ResolvePlayerField(s_pointerViewType);
    static readonly MethodInfo? s_playerSelectedMethod = ResolveSelectedMethod();
    static readonly FieldInfo? s_playerSessionField = ResolvePlayerSessionField();
    static readonly FieldInfo? s_senseEntryListField = AccessTools.Field(typeof(SenseBlock), "EntryList");
    static readonly FieldInfo? s_senseEntryBaseField = AccessTools.Field(typeof(SenseEntry), "Base");

    internal static bool IsConversationAccessorReady =>
        s_conversationTextField is not null && s_conversationChoicesField is not null;

    internal static bool IsPointerAccessorReady =>
        s_pointerPlayerField is not null
        && s_playerSelectedMethod is not null
        && s_playerSessionField is not null;

    internal static bool IsSenseAccessorReady =>
        s_senseEntryListField is not null && s_senseEntryBaseField is not null;

    const SenseTag RelationSenseTags = SenseTag.Enemy | SenseTag.Neutral | SenseTag.Ally;

    static FieldInfo? ResolvePlayerField(Type? pointerViewType)
    {
        if (pointerViewType is null)
            return null;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        return AccessTools.Field(pointerViewType, "player")
            ?? pointerViewType.GetFields(flags).FirstOrDefault(field => field.FieldType.Name == "PlayerInterface");
    }

    static MethodInfo? ResolveSelectedMethod()
    {
        var playerType = AccessTools.TypeByName("Meitou.Game.PlayerInterface");
        return playerType is null ? null : AccessTools.DeclaredMethod(playerType, "Selected", Type.EmptyTypes);
    }

    static FieldInfo? ResolvePlayerSessionField()
    {
        var playerType = AccessTools.TypeByName("Meitou.Game.PlayerInterface");
        if (playerType is null)
            return null;

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        return AccessTools.Field(playerType, "Session")
            ?? playerType.GetFields(flags).FirstOrDefault(field => field.FieldType == typeof(WorldSession));
    }

    /// <summary>
    /// Resolves the lead player character matching <c>PlayerInterface.QuickOrderFor</c>: the selected
    /// character nearest to <paramref name="target"/>, or when nothing is selected, the nearest player character.
    /// </summary>
    internal static CharacterSnapshot? ResolveNearestLead(object pointerView, CharacterSnapshot target)
    {
        if (s_pointerPlayerField?.GetValue(pointerView) is not { } player)
            return null;

        if (s_playerSelectedMethod?.Invoke(player, null) is IEnumerable<CharacterSnapshot> selected)
        {
            var nearestSelected = FindNearest(selected, target.Position, onlyPlayer: false);
            if (nearestSelected is not null)
                return nearestSelected;
        }

        if (s_playerSessionField?.GetValue(player) is not WorldSession session)
            return null;

        return FindNearest(session.CurrentSnapshot.Characters, target.Position, onlyPlayer: true);
    }

    static CharacterSnapshot? FindNearest(IEnumerable<CharacterSnapshot> candidates, Vector3 targetPosition, bool onlyPlayer)
    {
        CharacterSnapshot? nearest = null;
        float bestDistanceSquared = float.PositiveInfinity;
        foreach (var candidate in candidates)
        {
            if (onlyPlayer && !candidate.IsPlayer)
                continue;

            float distanceSquared = Vector3.DistanceSquared(candidate.Position, targetPosition);
            if (distanceSquared < bestDistanceSquared)
            {
                bestDistanceSquared = distanceSquared;
                nearest = candidate;
            }
        }

        return nearest;
    }

    /// <summary>
    /// Returns whether hover/standing pointer hostility should be suppressed on <paramref name="target"/>
    /// because <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> is On, <paramref name="target"/>
    /// is an unprovoked wild NPC Hiver, and the nearest lead character belongs to the same <see cref="HiveId"/>.
    /// </summary>
    internal static bool ShouldSuppressPointerHostility(object pointerView, CharacterSnapshot target)
    {
        if (target.IsPlayer || target.InCombat || target.FightsPlayer)
            return false;

        if (_bridge is null || !_bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        string targetRaceId = target.Appearance?.Race?.StringId ?? "";
        if (!HiveLineageRegistry.TryGetNpcHive(_relations, target.Faction, targetRaceId, out var targetHive))
            return false;

        var nearestLead = ResolveNearestLead(pointerView, target);
        if (nearestLead is null)
            return false;

        string leadRaceId = nearestLead.Appearance?.Race?.StringId ?? "";
        if (!HiveLineageRegistry.TryGetPlayableHive(leadRaceId, out var leadHive) || leadHive != targetHive)
            return false;

        if (ResolveWorld(pointerView) is { } world && IsTargetSquadTempEnemy(world, target.Id, nearestLead.Id))
            return false;

        return true;
    }

    static World? ResolveWorld(object pointerView)
    {
        if (s_pointerPlayerField?.GetValue(pointerView) is not { } player)
            return null;

        return s_playerSessionField?.GetValue(player) is WorldSession session ? session.World : null;
    }

    /// <summary>
    /// Returns whether <paramref name="targetId"/>'s squad currently holds <see cref="MemoryTag.TempEnemy"/>
    /// against <paramref name="leadId"/> (read between ticks only, matching <c>World.RegardsFriendly</c>).
    /// </summary>
    internal static bool IsTargetSquadTempEnemy(World world, CharacterId targetId, CharacterId leadId)
    {
        if (world.Characters.Phase != TablePhase.Outside)
            return false;

        if (!world.Characters.TryResolveNext(targetId, out int targetSlot))
            return false;

        if (world.Characters.Cold(targetSlot) is not { SquadId: >= 0 } npcCold)
            return false;

        return world.SystemOf<DialogueSystem>() is { } dialogue
            && dialogue.Memory.HasShort(world, npcCold.SquadId, leadId, MemoryTag.TempEnemy);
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

    static bool Prepare() =>
        TargetMethod() is not null
        && FogmenTalkRuntime.s_conversationTextField is not null
        && FogmenTalkRuntime.s_conversationChoicesField is not null;

    static void Postfix(object c, DialogueNode line)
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

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(object __instance, CharacterSnapshot c, ref bool __result)
    {
        if (__result && FogmenTalkRuntime.ShouldSuppressPointerHostility(__instance, c))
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

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(object __instance, CharacterSnapshot c, ref bool __result)
    {
        if (__result && FogmenTalkRuntime.ShouldSuppressPointerHostility(__instance, c))
            __result = false;
    }
}
