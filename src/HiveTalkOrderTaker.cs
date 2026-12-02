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
/// First-class Meitou API v4 <see cref="IOrderTaker"/> replacing the legacy <c>DialogueSystem.GiveTalk</c>
/// Harmony prefix (zero Harmony, zero private reflection). Intercepts <see cref="TalkOrder"/> on both live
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
            if (command is TalkOrder talk && TryHandleTalkOrder(world, talk))
            {
                if (remaining is null)
                {
                    remaining = new List<SimCommand>(commands.Count - 1);
                    for (int prior = 0; prior < index; prior++)
                        remaining.Add(commands[prior]);
                }

                continue;
            }

            remaining?.Add(command);
        }

        return remaining ?? commands;
    }

    bool TryHandleTalkOrder(World world, TalkOrder order)
    {
        if (data is null || dialogue is null)
            return false;

        var characters = world.Characters;
        bool hasPlayerSlot = characters.TryResolveNext(order.Talker, out int playerSlot);
        bool hasNpcSlot = characters.TryResolveNext(order.Target, out int npcSlot);
        CharacterCold? playerCold = hasPlayerSlot ? characters.Cold(playerSlot) : null;
        CharacterCold? npcCold = hasNpcSlot ? characters.Cold(npcSlot) : null;
        if (!hasPlayerSlot || !hasNpcSlot || playerCold is null || npcCold is null)
            return false;

        if (!playerCold.IsPlayer || playerCold.Medical is { Dead: true } || npcCold.IsPlayer)
            return false;

        if (!data.Relations.IsHostile(npcCold.Faction, world.Player.Faction))
            return false;

        if (npcCold.IsImprisoned || npcCold.InCombat)
            return false;

        if (!FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(
                world, data.Relations, dialogue.Memory, npcCold, order.Talker, playerCold, settings))
        {
            return false;
        }

        if (data.Db.Find(playerCold.RecordId)?.GetBool("dumb") == true)
        {
            world.Post(Loc.Tr("{1} can't talk to people", playerCold.Name));
            return true;
        }

        if (npcCold.Medical is { Dead: true } or { Incapacitated: true }
            || npcCold.CarriedBy != CharacterId.None
            || CarrySystem.Asleep(characters, npcSlot))
        {
            return true;
        }

        // Recruitment lines remain independently gated by DialogueCondition 400001; if this recognized
        // same-Hive NPC has no matching dialogue (e.g. recruitment is Off or non-leader caste), consume
        // TalkOrder peacefully rather than falling through to DialogueSystem's hostile AttackOrder redirect.
        if (!dialogue.CanTalk(world, npcSlot, order.Talker))
            return true;

        world.GiveOrder(order.Talker, TaskType.PlayerTalkTo, target: order.Target, queued: order.Queued);
        return true;
    }
}
