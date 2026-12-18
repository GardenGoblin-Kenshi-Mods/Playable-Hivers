using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Pure, deterministic hostility and recognition rules across all mapped playable Hive lineages.
/// Evaluated per character so mixed squads stay isolated and faction relations are never mutated.
/// </summary>
public static class FogmenAggroPolicy
{
    /// <summary>
    /// Returns whether <paramref name="cold"/> represents an NPC belonging to the Deadhive faction or an NPC Deadhive race.
    /// </summary>
    public static bool IsDeadhiveOrNpcFogman(FactionRelations? relations, CharacterCold? cold) =>
        TryGetNpcHive(relations, cold, out var hive) && hive == HiveId.Deadhive;

    /// <summary>
    /// Resolves the NPC <see cref="HiveId"/> of non-player character <paramref name="cold"/> via faction or race.
    /// </summary>
    public static bool TryGetNpcHive(FactionRelations? relations, CharacterCold? cold, out HiveId hive)
    {
        if (cold is null || cold.IsPlayer)
        {
            hive = default;
            return false;
        }

        return HiveLineageRegistry.TryGetNpcHive(relations, cold.Faction, cold.Race?.StringId, out hive);
    }

    /// <summary>
    /// Resolves the playable <see cref="HiveId"/> of player-faction character <paramref name="target"/>.
    /// </summary>
    public static bool TryGetPlayerFactionHive(World world, CharacterCold? target, out HiveId hive)
    {
        if (target is null)
        {
            hive = default;
            return false;
        }

        if (!PlayerFactionHelper.IsHumanPlayerCharacter(world, target))
        {
            hive = default;
            return false;
        }

        return HiveLineageRegistry.TryGetPlayableHive(target.Race?.StringId, out hive);
    }

    /// <summary>Returns whether <paramref name="target"/> is a player-faction playable Deadhive character.</summary>
    public static bool IsPlayerFactionFogman(World world, CharacterCold? target) =>
        TryGetPlayerFactionHive(world, target, out var hive) && hive == HiveId.Deadhive;

    /// <summary>
    /// Returns whether an NPC looker should attack player-faction Hiver <paramref name="target"/> on sight under
    /// that Hive's <c>Attacked on sight</c> toggle. Attacks regardless of faction alliance, exempting same-Hive
    /// NPCs (<c>lookerHive == targetHive</c>), animals, hired player contracts, and non-combatant slaves/imprisoned/freed lookers.
    /// </summary>
    public static bool ShouldNpcAttackPlayerHiver(
        World world,
        FactionRelations? relations,
        CharacterCold? looker,
        CharacterCold? target,
        int employerFaction,
        SettingsBridge? settings)
    {
        if (settings is null || looker is null || target is null)
            return false;

        if (PlayerFactionHelper.IsHumanPlayerCharacter(world, looker))
            return false;

        if (!TryGetPlayerFactionHive(world, target, out var targetHive))
            return false;

        if (!settings.LiveAttackedOnSight(targetHive))
            return false;

        bool isSameHiveNpc = TryGetNpcHive(relations, looker, out var lookerHive) && lookerHive == targetHive;
        bool isLookerExempt = SquadRegistry.IsAnimal(looker)
            || looker.SlaveState == 1
            || looker.IsImprisoned
            || looker.Freed
            || isSameHiveNpc;
        if (isLookerExempt)
            return false;

        bool isHiredAllyContract = looker.Ai?.Squad.Ai is { Contract.Signal: 12 };
        bool isHiredByPlayer = employerFaction >= 0
            && (employerFaction == target.Faction
                || (isHiredAllyContract && relations?.IsAlly(employerFaction, target.Faction) == true));
        if (isHiredByPlayer)
            return false;

        return true;
    }

    /// <summary>Legacy alias delegating to <see cref="ShouldNpcAttackPlayerHiver"/>.</summary>
    public static bool ShouldNpcAttackPlayerFogman(
        World world,
        FactionRelations? relations,
        CharacterCold? looker,
        CharacterCold? target,
        int employerFaction,
        SettingsBridge? settings) =>
        ShouldNpcAttackPlayerHiver(world, relations, looker, target, employerFaction, settings);

    /// <summary>
    /// Returns whether an NPC Hive looker should spare a matching-Hive player Hiver <paramref name="target"/>
    /// under <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/> (returns <c>false</c> if provoked via
    /// <see cref="MemoryTag.TempEnemy"/>).
    /// </summary>
    public static bool ShouldNpcHiveSparePlayerHiver(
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

        if (!TryGetNpcHive(relations, looker, out var lookerHive)
            || !TryGetPlayerFactionHive(world, target, out var targetHive)
            || lookerHive != targetHive)
        {
            return false;
        }

        if (looker is not null && memory is not null && looker.SquadId >= 0
            && memory.HasShort(world, looker.SquadId, targetId, MemoryTag.TempEnemy))
        {
            return false;
        }

        return true;
    }

    /// <summary>Legacy alias delegating to <see cref="ShouldNpcHiveSparePlayerHiver"/>.</summary>
    public static bool ShouldDeadhiveSparePlayerFogman(
        World world,
        FactionRelations? relations,
        SquadMemory? memory,
        CharacterCold? looker,
        CharacterId targetId,
        CharacterCold? target,
        SettingsBridge? settings) =>
        ShouldNpcHiveSparePlayerHiver(world, relations, memory, looker, targetId, target, settings);

    /// <summary>
    /// Returns whether a player-side playable Hiver should refrain from auto-targeting an unprovoked matching-Hive
    /// NPC under <see cref="HiveSettings.NpcDeadhiveRecognizePlayerDeadhive"/>.
    /// </summary>
    public static bool ShouldPlayerHiverSpareNpcHive(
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

        if (!TryGetPlayerFactionHive(world, looker, out var lookerHive)
            || !TryGetNpcHive(relations, target, out var targetHive)
            || lookerHive != targetHive)
        {
            return false;
        }

        if (target is not null && memory is not null && target.SquadId >= 0
            && memory.HasShort(world, target.SquadId, lookerId, MemoryTag.TempEnemy))
        {
            return false;
        }

        return true;
    }

    /// <summary>Legacy alias delegating to <see cref="ShouldPlayerHiverSpareNpcHive"/>.</summary>
    public static bool ShouldPlayerFogmanSpareDeadhive(
        World world,
        FactionRelations? relations,
        SquadMemory? memory,
        CharacterId lookerId,
        CharacterCold? looker,
        CharacterCold? target,
        SettingsBridge? settings) =>
        ShouldPlayerHiverSpareNpcHive(world, relations, memory, lookerId, looker, target, settings);
}
