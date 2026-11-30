using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Game.Host;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Perception;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Shared constants and runtime state for Fogman speaker-aware talk unblocking,
/// pointer hostility override, and exact vanilla <c>/WREE/!</c> scream mirroring.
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

    internal static SettingsBridge? Bridge => _bridge;
    internal static Action<string>? Log => _log;

    internal static void Bind(SettingsBridge bridge, Action<string>? log = null, PlayableHiversTranslator? translator = null)
    {
        _bridge = bridge;
        _log = log;
        _translator = translator ?? PlayableHiversTranslator.English;
    }

    /// <summary>Formats the mirrored recruitment reply (<c>&lt;scream&gt; (recruit)</c>) through the active mod translator.</summary>
    internal static string TranslateRecruitChoice(string npcScream) =>
        _translator.TrFormat("{1} (recruit)", npcScream);

    internal static readonly FieldInfo? s_dialogueDataField = AccessTools.Field(typeof(DialogueSystem), "_data");
    internal static readonly FieldInfo? s_dialogueOrdersField = AccessTools.Field(typeof(DialogueSystem), "_orders");
    internal static readonly MethodInfo? s_talkableMethod = AccessTools.DeclaredMethod(typeof(DialogueSystem), "Talkable");
    internal static readonly MethodInfo? s_sleepsThroughMethod = AccessTools.DeclaredMethod(typeof(DialogueSystem), "SleepsThrough");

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
    /// is an unprovoked wild NPC Fogman, and the nearest lead character is a playable Deadhive.
    /// </summary>
    internal static bool ShouldSuppressPointerHostility(object pointerView, CharacterSnapshot target)
    {
        if (target.IsPlayer || target.InCombat || target.FightsPlayer)
            return false;

        if (_bridge is null || !_bridge.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        string targetRaceId = target.Appearance?.Race?.StringId ?? "";
        if (!FogmenRaces.IsNpcFogman(targetRaceId))
            return false;

        var nearestLead = ResolveNearestLead(pointerView, target);
        string leadRaceId = nearestLead?.Appearance?.Race?.StringId ?? "";
        return FogmenRaces.IsPlayableFogman(leadRaceId);
    }

    /// <summary>
    /// Clears cached <see cref="SenseEntry"/> relation tags involving a newly recruited character so nearby
    /// characters (including mixed-squad teammates and wild Fogmen) recompute hostility on their next scan
    /// instead of holding stale <c>SenseEntry.Base</c> tags until the next <c>FullTags</c> cadence.
    /// </summary>
    internal static void InvalidateRecruitSenseTags(World world, int recruitSlot)
    {
        if (s_senseEntryListField is null || s_senseEntryBaseField is null)
            return;

        if (world.Systems.OfType<AggroSystem>().FirstOrDefault() is not { } aggro)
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

        int highWater = characters.HighWater;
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
/// Allows a recognized, eligible player Fogman to initiate <see cref="TalkOrder"/> with a non-combat wild
/// Deadhive NPC without <c>DialogueSystem.GiveTalk</c> redirecting the order into an <c>AttackOrder</c>
/// (because Deadhive faction relations remain <c>-100</c>). Non-Fogman talkers and un-recognized Fogmen
/// keep vanilla hostile redirect behavior; caged Fogmen already pass vanilla <c>GiveTalk</c>.
/// </summary>
[HarmonyPatch]
static class FogmenGiveTalkPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(typeof(DialogueSystem), "GiveTalk", [typeof(World), typeof(TalkOrder)]);

    static bool Prepare() => TargetMethod() is not null;

    static bool Prefix(DialogueSystem __instance, World world, TalkOrder order)
    {
        var bridge = FogmenTalkRuntime.Bridge;
        if (bridge is null
            || !bridge.LiveNpcDeadhiveRecognizePlayerDeadhive()
            || !bridge.LiveAllowDeadhiveRecruitment())
        {
            return true;
        }

        if (FogmenTalkRuntime.s_dialogueDataField?.GetValue(__instance) is not PopulationData data
            || FogmenTalkRuntime.s_dialogueOrdersField?.GetValue(__instance) is not IOrderOwner talkOrders)
        {
            return true;
        }

        var characters = world.Characters;
        bool hasPlayerSlot = characters.TryResolveNext(order.Talker, out int playerSlot);
        bool hasNpcSlot = characters.TryResolveNext(order.Target, out int npcSlot);
        CharacterCold? playerCold = hasPlayerSlot ? characters.Cold(playerSlot) : null;
        CharacterCold? npcCold = hasNpcSlot ? characters.Cold(npcSlot) : null;
        if (!hasPlayerSlot || !hasNpcSlot || playerCold is null || npcCold is null)
            return true;

        if (!HiveDialogueConditions.CanSpeakerRecruitFogman(bridge, playerCold))
            return true;

        if (npcCold.IsImprisoned || npcCold.InCombat)
            return true;

        if (!FogmenAggroPolicy.ShouldDeadhiveSparePlayerFogman(
                world, data.Relations, __instance.Memory, npcCold, order.Talker, playerCold, bridge))
        {
            return true;
        }

        if (data.Db.Find(playerCold.RecordId)?.GetBool("dumb") == true)
        {
            world.Post(Loc.Tr("{1} can't talk to people", playerCold.Name));
            return false;
        }

        bool isTalkable = FogmenTalkRuntime.s_talkableMethod?.Invoke(null, [characters, npcSlot]) is true;
        bool sleepsThrough = FogmenTalkRuntime.s_sleepsThroughMethod?.Invoke(null, [characters, npcSlot, DialogueEvents.PlayerTalkToMe]) is true;
        if (!isTalkable || sleepsThrough)
            return false;

        if (!__instance.CanTalk(world, npcSlot, order.Talker))
            return true;

        PlayerOrders.Give(world, playerSlot, new OrderEntry(TaskType.PlayerTalkTo, talkOrders) { Target = order.Target }, order.Queued);
        return false;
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
/// Makes unprovoked NPC Fogmen appear non-hostile to a playable Deadhive lead when
/// <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> is On so hover/right-click yields the Talk
/// or neutral cursor instead of Attack, while Human and other non-Fogman leads still see Attack.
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
/// unprovoked wild Fogman with a non-recruiting playable Deadhive (or empty selection) does not flash the
/// red attack sword/outline or sweep recognized Fogmen into <c>Attack All</c>.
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

/// <summary>
/// Race-swaps recruited mapped external/vanilla NPC Hivers (including Deadhive, Southern Hive, Queens,
/// and Hives Expanded Praetorians) to their matching Playable Hivers playable race during
/// <c>DialogueSystem.Join</c>, before <c>DialogueSystem.Recruit</c> queues <see cref="DialogueRequestKind.RecruitEditor"/>.
/// Also invalidates stale <c>SenseEntry</c> relation tags for the recruit across nearby characters.
/// Preserves the recruit's existing stats, medical state, prosthetics, inventory, and sliders.
/// </summary>
[HarmonyPatch]
static class FogmenRecruitRaceSwapPatch
{
    internal static MethodInfo? TargetMethod() =>
        AccessTools.DeclaredMethod(
            typeof(DialogueSystem),
            "Join",
            [typeof(World), typeof(PopulationData), typeof(int), typeof(Squad)]);

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(World world, PopulationData data, int slot)
    {
        TrySwapRecruitedFogmanRace(world, data, slot);
        FogmenTalkRuntime.InvalidateRecruitSenseTags(world, slot);
    }

    internal static bool TrySwapRecruitedFogmanRace(World world, PopulationData data, int slot) =>
        HiverRaceSwap.TrySwapPlayerCharacter(world, data, slot, FogmenTalkRuntime.Log);
}
