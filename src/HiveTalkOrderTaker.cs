using Meitou.Data.Gameplay.Ai;
using Meitou.Localisation;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// First-class Meitou API v4 <see cref="IOrderTaker"/> replacing the legacy <c>DialogueSystem.GiveTalk</c>
/// Harmony prefix (zero Harmony, zero private reflection). Intercepts <see cref="TalkOrder"/> on both live
/// ticks and paused steps when a recognized, eligible player Hiver talks to an unprovoked wild NPC of the
/// same <see cref="HiveId"/> whose faction relations are hostile, issuing
/// <see cref="World.GiveOrder(CharacterId, TaskType, CharacterId?, string?, System.Numerics.Vector3, bool)"/>
/// directly with <see cref="TaskType.PlayerTalkTo"/>.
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
            || !settings.LiveNpcDeadhiveRecognizePlayerDeadhive()
            || !settings.LiveAllowDeadhiveRecruitment())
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

        if (!HiveDialogueConditions.CanSpeakerRecruitSameHive(settings, data.Relations, playerCold, npcCold))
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

        if (npcCold.Medical is { Dead: true } or { Incapacitated: true } || npcCold.CarriedBy != CharacterId.None)
            return true;

        if (!dialogue.CanTalk(world, npcSlot, order.Talker))
            return false;

        world.GiveOrder(order.Talker, TaskType.PlayerTalkTo, target: order.Target, queued: order.Queued);
        return true;
    }
}
