using Meitou.Data.Gameplay;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Immutable per-tick snapshot extra published via <see cref="ISnapshotSource"/> recording active
/// same-Hive NPC-to-player <see cref="MemoryTag.TempEnemy"/> provocations so the host-thread
/// <c>PointerView</c> hover hostility check never reaches across threads into live <see cref="World"/> state.
/// </summary>
public sealed class SameHiveProvocationSnapshot
{
    readonly HashSet<(CharacterId Npc, CharacterId Player)> _provokedPairs;

    internal SameHiveProvocationSnapshot(HashSet<(CharacterId Npc, CharacterId Player)> provokedPairs) =>
        _provokedPairs = provokedPairs;

    internal IReadOnlyCollection<(CharacterId Npc, CharacterId Player)> Pairs => _provokedPairs;

    /// <summary>Returns whether <paramref name="npcId"/>'s squad is currently provoked against <paramref name="playerId"/>.</summary>
    public bool Contains(CharacterId npcId, CharacterId playerId) => _provokedPairs.Contains((npcId, playerId));

    internal bool Matches(HashSet<(CharacterId Npc, CharacterId Player)> candidatePairs) =>
        _provokedPairs.Count == candidatePairs.Count && _provokedPairs.SetEquals(candidatePairs);
}

/// <summary>
/// Blocks unprovoked same-Hive NPC combat engagements against recognized matching-Hive player Hivers
/// via Meitou's <see cref="ICombatEngageFilter"/>, while still allowing defensive retaliation and explicit
/// player attack orders. Also publishes <see cref="SameHiveProvocationSnapshot"/> via <see cref="ISnapshotSource"/>
/// so host-thread pointer hostility stays lock-free and safe under <c>TickAhead</c>.
/// </summary>
public sealed class FogmenRecognitionSystem(
    FactionRelations? relations,
    DialogueSystem? dialogue,
    SettingsBridge settings,
    PopulationData? populationData = null) : ITickSystem, IWorldReady, ICombatEngageFilter, ISnapshotSource
{
    SameHiveProvocationSnapshot? _cachedSnapshot;

    FactionRelations? EffectiveRelations(World world) =>
        relations ?? populationData?.Relations ?? world.SystemOf<PopulationSystem>()?.Data.Relations;

    /// <summary>
    /// Implements <see cref="IWorldReady.Ready"/>: binds the static aggro, captive-sparing, trade, and
    /// pointer-hostility runtimes to the active world's <see cref="PopulationData"/> only after Meitou
    /// commits the world swap (avoiding speculative <c>AddSystem</c> mutations during save loading).
    /// </summary>
    public void Ready(World world, bool fromSave)
    {
        _cachedSnapshot = null;
        var activeData = populationData ?? world.SystemOf<PopulationSystem>()?.Data;
        FogmenAggroRuntime.Bind(settings, activeData);
        FogmenAggroRuntime.UpdatePlayerTownOwners(EffectiveRelations(world), world);
        FogmenCaptiveSpareRuntime.Bind(settings, activeData);
        FogmenTradeRuntime.Bind(settings, activeData);
        FogmenTalkRuntime.BindRelations(activeData?.Relations ?? relations);
    }

    /// <summary>
    /// Implements <see cref="ITickSystem.Schedule"/> — refreshes the immutable player-town owner map before
    /// parallel <c>Aggro</c>/<c>Combat</c>/<c>Ai</c> phases read <c>TargetScore.SparesAlly</c>.
    /// </summary>
    public void Schedule(World world) =>
        FogmenAggroRuntime.UpdatePlayerTownOwners(EffectiveRelations(world), world);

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

        var effectiveRelations = EffectiveRelations(world);
        var memory = dialogue?.Memory;
        if (FogmenAggroPolicy.ShouldNpcHiveSparePlayerHiver(world, effectiveRelations, memory, attackerCold, ask.Target, targetCold, settings))
            return false;

        if (FogmenAggroPolicy.ShouldPlayerHiverSpareNpcHive(world, effectiveRelations, memory, ask.Attacker, attackerCold, targetCold, settings))
            return false;

        return true;
    }

    /// <summary>
    /// Implements <see cref="ISnapshotSource.Publish"/>: publishes active same-Hive <see cref="MemoryTag.TempEnemy"/>
    /// pairs into <see cref="WorldSnapshot.Extras"/> (returns <c>null</c> with zero allocation in the common
    /// unprovoked case).
    /// </summary>
    public object? Publish(World world)
    {
        if (!settings.LiveNpcDeadhiveRecognizePlayerDeadhive() || dialogue is null)
        {
            _cachedSnapshot = null;
            return null;
        }

        var effectiveRelations = EffectiveRelations(world);
        var memory = dialogue.Memory;
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Previous.Length);

        Dictionary<CharacterId, HiveId>? playerHivers = null;
        Dictionary<int, SquadMemoryData?>? squadMemories = null;
        HashSet<(CharacterId Npc, CharacterId Player)>? provokedPairs = null;

        for (int npcSlot = 0; npcSlot < highWater; npcSlot++)
        {
            if (!characters.Previous[npcSlot].Alive)
                continue;

            var npcCold = characters.Cold(npcSlot);
            if (npcCold is not { IsPlayer: false, SquadId: >= 0 })
                continue;

            if (!memory.AnyTempEnemy(npcCold.SquadId))
                continue;

            if (!FogmenAggroPolicy.TryGetNpcHive(effectiveRelations, npcCold, out var npcHive))
                continue;

            playerHivers ??= CollectLivingPlayerHivers(world, characters, highWater);
            if (playerHivers.Count == 0)
            {
                _cachedSnapshot = null;
                return null;
            }

            squadMemories ??= [];
            if (!squadMemories.TryGetValue(npcCold.SquadId, out var squadMemory))
            {
                // Read SquadMemory.Snapshot instead of HasShort: Publish runs after EndTick() swaps
                // Previous <-> Next, where HasShort's TryResolveNext would miss characters spawned on tick T.
                squadMemory = memory.Snapshot(npcCold.SquadId);
                squadMemories[npcCold.SquadId] = squadMemory;
            }

            if (squadMemory is null)
                continue;

            var npcId = characters.IdOf(npcSlot);
            foreach (var entry in squadMemory.Entries)
            {
                if ((entry.Short >> MemoryTag.TempEnemy & 1) == 0)
                    continue;

                if (playerHivers.TryGetValue(entry.Who, out var playerHive) && playerHive == npcHive)
                {
                    provokedPairs ??= [];
                    provokedPairs.Add((npcId, entry.Who));
                }
            }
        }

        if (provokedPairs is null)
        {
            _cachedSnapshot = null;
            return null;
        }

        if (_cachedSnapshot is not null && _cachedSnapshot.Matches(provokedPairs))
            return _cachedSnapshot;

        _cachedSnapshot = new SameHiveProvocationSnapshot(provokedPairs);
        return _cachedSnapshot;
    }

    static Dictionary<CharacterId, HiveId> CollectLivingPlayerHivers(
        World world,
        CharacterTable characters,
        int highWater)
    {
        var result = new Dictionary<CharacterId, HiveId>();
        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Previous[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (FogmenAggroPolicy.TryGetPlayerFactionHive(world, cold, out var hive))
                result[characters.IdOf(slot)] = hive;
        }

        return result;
    }
}
