using System.Reflection;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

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

    internal static SettingsBridge? Bridge => _bridge;
    internal static Action<string>? Log => _log;

    internal static void Bind(SettingsBridge bridge, Action<string>? log = null)
    {
        _bridge = bridge;
        _log = log;
    }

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

    internal static CharacterSnapshot? LeadSelectedOf(object pointerView)
    {
        if (s_pointerPlayerField?.GetValue(pointerView) is not { } player)
            return null;

        if (s_playerSelectedMethod?.Invoke(player, null) is not IEnumerable<CharacterSnapshot> selected)
            return null;

        CharacterSnapshot? lead = null;
        foreach (var candidate in selected)
            lead = candidate;

        return lead;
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
            || !bridge.LiveNpcFogmenRecognizePlayerFogmen()
            || !bridge.LiveAllowFogmanRecruitment())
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

        string mirrored = $"{npcScream} (recruit)";
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i].Reply is { } reply
                && string.Equals(reply.StringId, FogmenTalkRuntime.RecruitReplyLineId, StringComparison.Ordinal))
            {
                choices[i] = (reply, mirrored, mirrored);
            }
        }
    }
}

/// <summary>
/// Makes unprovoked NPC Fogmen appear non-hostile to a selected playable Fogman when
/// <see cref="HiveSettings.NpcFogmenRecognizePlayerFogmen"/> is On so hover/right-click yields the Talk
/// cursor instead of Attack, while Human and other non-Fogman squadmates still see Attack.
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
        if (!__result || c.IsPlayer || c.InCombat || c.FightsPlayer)
            return;

        var bridge = FogmenTalkRuntime.Bridge;
        if (bridge is null || !bridge.LiveNpcFogmenRecognizePlayerFogmen())
            return;

        string targetRaceId = c.Appearance?.Race?.StringId ?? "";
        if (!FogmenRaces.IsNpcFogman(targetRaceId))
            return;

        var lead = FogmenTalkRuntime.LeadSelectedOf(__instance);
        string leadRaceId = lead?.Appearance?.Race?.StringId ?? "";
        if (!FogmenRaces.IsPlayableFogman(leadRaceId))
            return;

        __result = false;
    }
}

/// <summary>
/// Race-swaps recruited vanilla NPC Fogmen (<c>42027</c> / <c>42031</c> / <c>18915</c>) to their matching
/// Playable Hivers Fogman race (<c>38</c> / <c>39</c> / <c>40-PlayableHivers.mod</c>) during
/// <c>DialogueSystem.Join</c>, before <c>DialogueSystem.Recruit</c> queues <see cref="DialogueRequestKind.RecruitEditor"/>.
/// Preserves the recruit's existing stats, medical state, limbs, inventory, and sliders.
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
    }

    internal static bool TrySwapRecruitedFogmanRace(World world, PopulationData data, int slot)
    {
        var characters = world.Characters;
        if (slot < 0 || slot >= characters.Count)
            return false;

        var cold = characters.Cold(slot);
        if (cold is null || !cold.IsPlayer)
            return false;

        string currentRaceId = cold.Race?.StringId ?? cold.Appearance?.Race?.StringId ?? "";
        if (!FogmenRaces.TryMapNpcToPlayable(currentRaceId, out string playableRaceId))
            return false;

        var playableRace = data.Db.Find(playableRaceId);
        if (playableRace is not { Type: FcsRecordType.Race })
            return false;

        var playableRaceData = data.Bodies.Race(playableRace);
        cold.Race = playableRaceData;
        cold.FootprintRadius = playableRaceData.PathfindFootprintRadius;
        characters.Next[slot].WalkSpeed = playableRaceData.WalkSpeed;

        bool appearanceUpdated = false;
        if (cold.Appearance is { } look
            && (look.Loadout?.Appearance.Record ?? look.Body?.Record) is { } baseRecord)
        {
            var proposed = CharacterDraft.Copy(baseRecord);
            proposed.References["race"] = [new FcsReference(playableRace.StringId, 0, 0, 0)];
            var sanitized = data.Appearances?.Sanitize(proposed, playableRace) ?? proposed;
            var worn = cold.Inventory is { } inventory ? SavedKit.FromInventory(inventory) : [];
            var kit = SavedKit.LoadoutOf(sanitized, worn, data.Db, look.Loadout?.Seed ?? 0);
            if (kit is not null)
                SavedKit.SetLimbs(kit, cold.Medical, data.Db);

            if (kit is not null && data.Appearances?.Create(cold.RecordId, kit, cold.Shaved) is { } updated)
            {
                cold.Appearance = updated;
                cold.LookEdited = true;
                appearanceUpdated = true;
            }
        }

        FogmenTalkRuntime.Log?.Invoke(
            $"recruit race swap: {cold.Name} {currentRaceId} -> {playableRaceId} (appearanceUpdated={appearanceUpdated})");
        return true;
    }
}
