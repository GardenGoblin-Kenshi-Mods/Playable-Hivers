using System.Reflection;
using Meitou.Data.Gameplay.Ai;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Carrying;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// First-class Meitou API v9 <see cref="IOrderTaker"/> replacing the legacy <c>DialogueSystem.GiveTalk</c>
/// Harmony prefix (zero Harmony; uses one cached <c>OrderEntry.&lt;Seat&gt;k__BackingField</c> accessor). Intercepts <see cref="TalkOrder"/> on both live
/// ticks and paused steps when a recognized player Hiver talks to an unprovoked hostile-faction NPC of the
/// same <see cref="HiveId"/> (for recruitment, modded Hive merchant dialogue, or peaceful interaction),
/// issuing <see cref="World.GiveOrder(CharacterId, TaskType, CharacterId?, string?, System.Numerics.Vector3, bool)"/>
/// directly with <see cref="TaskType.PlayerTalkTo"/> when dialogue is available and preventing Meitou's
/// hostile-talk <see cref="Meitou.Simulation.Combat.AttackOrder"/> redirect otherwise.
/// </summary>
public sealed class HiveTalkOrderTaker(
    PopulationData? data,
    DialogueSystem? dialogue,
    SettingsBridge settings) : IOrderTaker
{
    static readonly FieldInfo? s_orderSeatField =
        typeof(OrderEntry).GetField("<Seat>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>True when the <c>OrderEntry.&lt;Seat&gt;k__BackingField</c> accessor resolved for MP dialogue attribution.</summary>
    internal static bool IsOrderSeatAccessorReady => s_orderSeatField is not null;

    /// <summary>Reads the stamped <c>OrderEntry.Seat</c> for unit tests without exposing reflection outside this class.</summary>
    internal static int? TryReadOrderSeat(OrderEntry entry) => s_orderSeatField?.GetValue(entry) as int?;
    enum TalkOrderHandling
    {
        PassThrough,
        ConsumeSilently,
        ConsumeAndEndConversation,
    }

    /// <summary>Implements <see cref="IOrderTaker.Take"/>.</summary>
    public IReadOnlyList<SimCommand> Take(World world, IReadOnlyList<SimCommand> commands)
    {
        if (data is null
            || dialogue is null
            || commands.Count == 0
            || !settings.LiveNpcDeadhiveRecognizePlayerDeadhive())
        {
            return commands;
        }

        List<SimCommand>? remaining = null;
        for (int index = 0; index < commands.Count; index++)
        {
            var command = commands[index];
            if (command is TalkOrder talk)
            {
                var handling = TryHandleTalkOrder(world, talk);
                if (handling != TalkOrderHandling.PassThrough)
                {
                    if (remaining is null)
                    {
                        remaining = new List<SimCommand>(commands.Count);
                        for (int prior = 0; prior < index; prior++)
                            remaining.Add(commands[prior]);
                    }

                    // Close any existing conversation window for this seat just like DialogueSystem.ApplyToWindow,
                    // unless the character is suspended/departed and must be consumed silently.
                    if (handling == TalkOrderHandling.ConsumeAndEndConversation)
                        remaining.Add(new EndConversation { Seat = talk.Seat, Tick = talk.Tick });

                    continue;
                }
            }

            remaining?.Add(command);
        }

        return remaining ?? commands;
    }

    TalkOrderHandling TryHandleTalkOrder(World world, TalkOrder order)
    {
        if (data is null || dialogue is null)
            return TalkOrderHandling.PassThrough;

        var characters = world.Characters;
        bool hasPlayerSlot = characters.TryResolveNext(order.Talker, out int playerSlot);
        bool hasNpcSlot = characters.TryResolveNext(order.Target, out int npcSlot);
        CharacterCold? playerCold = hasPlayerSlot ? characters.Cold(playerSlot) : null;
        CharacterCold? npcCold = hasNpcSlot ? characters.Cold(npcSlot) : null;
        if (!hasPlayerSlot || !hasNpcSlot || playerCold is null || npcCold is null)
            return TalkOrderHandling.PassThrough;

        if (!playerCold.IsPlayer
            || playerCold.Medical is { Dead: true }
            || npcCold.IsPlayer
            || !PlayerFactionHelper.IsCommandFromOwner(world, order, playerCold))
        {
            return TalkOrderHandling.PassThrough;
        }

        if (!data.Relations.IsHostile(npcCold.Faction, playerCold.Faction))
            return TalkOrderHandling.PassThrough;

        if (npcCold.IsImprisoned || npcCold.InCombat)
            return TalkOrderHandling.PassThrough;

        if (!FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(
                world, data.Relations, dialogue.Memory, npcCold, order.Talker, playerCold, settings))
        {
            return TalkOrderHandling.PassThrough;
        }

        var playerFaction = PlayerFactionHelper.ResolveHumanFaction(world, playerCold);
        if (playerCold.Departed
            || npcCold.Departed
            || PlayerFactionHelper.IsHeldInCreation(world, order.Talker, playerFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, playerFaction))
        {
            return TalkOrderHandling.ConsumeSilently;
        }

        if (data.Db.Find(playerCold.RecordId)?.GetBool("dumb") == true)
        {
            string shownName = !ShownText.Any
                ? playerCold.Name
                : data.Db.ShownName("character", playerCold.RecordId, playerCold.Name, playerCold.LastingId.Value, ShownPlace.Notice);
            world.Post(order, Loc.Tr("{1} can't talk to people", shownName));
            return TalkOrderHandling.ConsumeAndEndConversation;
        }

        if (npcCold.Medical is { Dead: true } or { Incapacitated: true }
            || npcCold.CarriedBy != CharacterId.None
            || CarrySystem.Asleep(characters, npcSlot))
        {
            return TalkOrderHandling.ConsumeAndEndConversation;
        }

        // Recruitment lines remain independently gated by DialogueCondition 400001; if this recognized
        // same-Hive NPC has no matching dialogue (e.g. recruitment is Off or non-leader caste), consume
        // TalkOrder peacefully rather than falling through to DialogueSystem's hostile AttackOrder redirect.
        if (!dialogue.CanTalk(world, npcSlot, order.Talker))
            return TalkOrderHandling.ConsumeAndEndConversation;

        var check = world.GiveOrder(order.Talker, TaskType.PlayerTalkTo, target: order.Target, queued: order.Queued);
        if (check.Verdict != OrderVerdict.Gone && order.Seat != 0 && playerCold.OrderQueue.Count > 0)
        {
            var enqueued = playerCold.OrderQueue[^1];
            if (enqueued.Row == TaskType.PlayerTalkTo && enqueued.Target == order.Target)
                s_orderSeatField?.SetValue(enqueued, order.Seat);
        }

        return TalkOrderHandling.ConsumeAndEndConversation;
    }
}
