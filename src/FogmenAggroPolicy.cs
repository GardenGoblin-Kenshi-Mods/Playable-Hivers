using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;

namespace PlayableHivers;

/// <summary>
/// Pure, deterministic hostility and recognition rules for playable Fogmen.
/// Evaluated per character so mixed squads stay isolated and faction relations are never mutated.
/// </summary>
public static class FogmenAggroPolicy
{
    /// <summary>
    /// Returns whether <paramref name="cold"/> represents an NPC belonging to the Deadhive faction or a vanilla NPC Fogman race.
    /// </summary>
    public static bool IsDeadhiveOrNpcFogman(FactionRelations? relations, CharacterCold? cold)
    {
        if (cold is null || cold.IsPlayer)
            return false;

        return FogmenRaces.IsDeadhiveFaction(relations, cold.Faction) || FogmenRaces.IsNpcFogman(cold.Race);
    }

    /// <summary>
    /// Returns whether <paramref name="target"/> is a player-faction playable Fogman.
    /// </summary>
    public static bool IsPlayerFactionFogman(World world, CharacterCold? target)
    {
        if (target is null)
            return false;

        bool isPlayerSide = target.IsPlayer || (world.Player.Faction >= 0 && target.Faction == world.Player.Faction);
        return isPlayerSide && FogmenRaces.IsPlayableFogman(target.Race);
    }

    /// <summary>
    /// Returns whether an NPC looker should treat <paramref name="target"/> as hostile on sight under
    /// <see cref="HiveSettings.DeadhiveAttackedOnSight"/>. Attacks regardless of faction alliance, exempting
    /// Deadhive/NPC Fogmen, animals, hired player contracts, and non-combatant slaves/imprisoned/freed lookers.
    /// </summary>
    public static bool ShouldNpcAttackPlayerFogman(
        World world,
        FactionRelations? relations,
        CharacterCold? looker,
        CharacterCold? target,
        int employerFaction,
        SettingsBridge? settings)
    {
        if (settings is null || !settings.LiveDeadhiveAttackedOnSight())
            return false;

        if (looker is null || target is null)
            return false;

        bool isLookerPlayerSide = looker.IsPlayer || (world.Player.Faction >= 0 && looker.Faction == world.Player.Faction);
        if (isLookerPlayerSide)
            return false;

        if (!IsPlayerFactionFogman(world, target))
            return false;

        bool isLookerExempt = SquadRegistry.IsAnimal(looker)
            || looker.SlaveState == 1
            || looker.IsImprisoned
            || looker.Freed
            || IsDeadhiveOrNpcFogman(relations, looker);
        if (isLookerExempt)
            return false;

        bool isHiredByPlayer = employerFaction >= 0 && employerFaction == target.Faction;
        if (isHiredByPlayer)
            return false;

        return true;
    }

    /// <summary>
    /// Returns whether a Deadhive / NPC Fogman looker should spare <paramref name="target"/> under
    /// <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> (returns <c>false</c> if the looker's squad
    /// holds <see cref="MemoryTag.TempEnemy"/> on the target from provocation).
    /// </summary>
    public static bool ShouldDeadhiveSparePlayerFogman(
        World world,
        FactionRelations? relations,
        SquadMemory? memory,
        CharacterCold? looker,
        CharacterId targetId,
        CharacterCold? target,
        SettingsBridge? settings)
    {
        if (settings is null || !settings.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        if (!IsDeadhiveOrNpcFogman(relations, looker) || !IsPlayerFactionFogman(world, target))
            return false;

        if (looker is not null && memory is not null && looker.SquadId >= 0
            && memory.HasShort(world, looker.SquadId, targetId, MemoryTag.TempEnemy))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns whether a player-side playable Fogman should refrain from auto-targeting an unprovoked
    /// Deadhive NPC under <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/>.
    /// </summary>
    public static bool ShouldPlayerFogmanSpareDeadhive(
        World world,
        FactionRelations? relations,
        SquadMemory? memory,
        CharacterId lookerId,
        CharacterCold? looker,
        CharacterCold? target,
        SettingsBridge? settings)
    {
        if (settings is null || !settings.LiveNpcDeadhiveRecognizePlayerDeadhive())
            return false;

        if (!IsPlayerFactionFogman(world, looker) || !IsDeadhiveOrNpcFogman(relations, target))
            return false;

        if (target is not null && memory is not null && target.SquadId >= 0
            && memory.HasShort(world, target.SquadId, lookerId, MemoryTag.TempEnemy))
        {
            return false;
        }

        return true;
    }
}
