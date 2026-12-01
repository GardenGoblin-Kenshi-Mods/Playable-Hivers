using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;

namespace PlayableHivers;

/// <summary>
/// Blocks unprovoked same-Hive NPC combat engagements against recognized matching-Hive player Hivers
/// via Meitou's <see cref="ICombatEngageFilter"/>, while still allowing defensive retaliation and explicit player attack orders.
/// </summary>
public sealed class FogmenRecognitionSystem(
    FactionRelations? relations,
    DialogueSystem? dialogue,
    SettingsBridge settings) : ITickSystem, ICombatEngageFilter
{
    /// <summary>Implements <see cref="ICombatEngageFilter.Allows"/>.</summary>
    public bool Allows(World world, in EngageAsk ask)
    {
        if (!settings.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return true;

        // Defensive retaliation and explicit player-picked attack orders always proceed.
        if (ask.Defensive || ask.Picked)
            return true;

        var characters = world.Characters;
        bool hasAttackerSlot = characters.TryResolveNext(ask.Attacker, out int attackerSlot);
        bool hasTargetSlot = characters.TryResolveNext(ask.Target, out int targetSlot);
        CharacterCold? attackerCold = hasAttackerSlot ? characters.Cold(attackerSlot) : null;
        CharacterCold? targetCold = hasTargetSlot ? characters.Cold(targetSlot) : null;
        if (!hasAttackerSlot || !hasTargetSlot || attackerCold is null || targetCold is null)
            return true;

        var memory = dialogue?.Memory;
        if (FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(world, relations, memory, attackerCold, ask.Target, targetCold, settings))
            return false;

        if (FogmenAggroPolicy.ShouldPlayerHiverSpareNpcHive(world, relations, memory, ask.Attacker, attackerCold, targetCold, settings))
            return false;

        return true;
    }
}
