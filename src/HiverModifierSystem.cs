using Meitou.Data;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Applies Playable Hivers' player-only per-character traits through MeitouClient's native
/// <see cref="ModifierTable"/> (<see cref="ModifierTable.ForCharacter"/>) without mutating shared
/// base race records or wild NPCs:
/// <list type="bullet">
///   <item>Live per-Hive <see cref="WeatherAffecting.Acid"/> immunity under <see cref="AcidModifierKey"/> (replaces the legacy <c>RaceData.ImmuneTo</c> Harmony patch).</item>
///   <item>Live per-Hive raw-food diet (<see cref="ModifierTarget.Eats"/>) under <see cref="RawFoodsModifierKey"/>: when On, adds all discovered raw/special foods (<c>item function == 15</c>); when Off, removes only <see cref="RawFoodsModifierKey"/> so Meitou defaults natively to each race's merged FCS <c>special food</c> list and preserves any third-party modifier food grants.</item>
/// </list>
/// </summary>
public sealed class HiverModifierSystem(
    GameDatabase? database,
    SettingsBridge bridge) : IWorldReady, IRecruitObserver, ICharacterRemovedObserver, ISnapshotSource
{
    /// <summary>Scoped modifier key for Playable Hivers' live per-Hive Acid immunity toggle.</summary>
    public const string AcidModifierKey = "playable-hivers:acid";

    /// <summary>Scoped modifier key for Playable Hivers' live per-Hive additive raw-foods diet toggle.</summary>
    public const string RawFoodsModifierKey = "playable-hivers:raw-foods";

    readonly record struct AppliedTraits(
        CharacterStats Stats,
        string RaceId,
        HiveId Hive,
        bool IsAcidImmune,
        bool AllowsAllRawFoods);

    readonly GameDatabase? _database = database;
    readonly SettingsBridge _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
    readonly IReadOnlyList<string> _rawFoodIds = database is null
        ? []
        : CompatRaceMechanics.CollectRawFoodItemIds(database);

    readonly Dictionary<CharacterId, AppliedTraits> _applied = [];
    PlayableHiversServerRulesSnapshot? _publishedRules;

    /// <summary>Implements <see cref="IWorldReady.Ready"/>: applies player-only traits immediately on load or New Game.</summary>
    public void Ready(World world, bool fromSave)
    {
        ArgumentNullException.ThrowIfNull(world);
        _applied.Clear();
        SyncAllPlayerCharacters(world);
    }

    /// <summary>Implements <see cref="ITickSystem.SlowWorld"/>: reconciles player-only traits with live settings and joins.</summary>
    public void SlowWorld(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        SyncAllPlayerCharacters(world);
    }

    /// <summary>Implements <see cref="IRecruitObserver.RecruitChanged"/>: applies on player join and strips on dismissal.</summary>
    public void RecruitChanged(World world, in RecruitChange change)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (change.Joined)
        {
            if (world.Characters.TryResolveNext(change.Character, out int slot))
                ApplyToSlot(world, slot, change.Character);
        }
        else
        {
            ClearCharacter(world, change.Character);
        }
    }

    /// <summary>Implements <see cref="ICharacterRemovedObserver.Removed"/>: drops cached state for removed characters.</summary>
    public void Removed(World world, in CharacterRemoved removed) =>
        _applied.Remove(removed.Character);

    /// <summary>
    /// Implements <see cref="ISnapshotSource.Publish"/>: publishes server-authoritative UI and creation rules
    /// into <see cref="WorldSnapshot.Extras"/>, returning the cached instance with zero allocation when unchanged.
    /// </summary>
    public object? Publish(World world)
    {
        if (_publishedRules is not null && _publishedRules.Matches(_bridge))
            return _publishedRules;

        _publishedRules = PlayableHiversServerRulesSnapshot.FromSettings(_bridge);
        return _publishedRules;
    }

    internal void SyncAllPlayerCharacters(World world)
    {
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);

        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (cold?.Stats is null || cold.Race is null)
                continue;

            var id = new CharacterId(slot, characters.Next[slot].Generation);
            if (!PlayerFactionHelper.IsHumanPlayerCharacter(world, cold))
            {
                if (_applied.ContainsKey(id))
                    ClearCharacter(world, id);
                continue;
            }

            ApplyToSlot(world, slot, id);
        }
    }

    void ApplyToSlot(World world, int slot, CharacterId id)
    {
        var cold = world.Characters.Cold(slot);
        if (cold?.Stats is null || cold.Race is not { } currentRace)
            return;

        string raceId = currentRace.StringId;
        if (!TryResolvePlayableHive(raceId, out var hive))
        {
            if (_applied.ContainsKey(id))
                ClearCharacter(world, id);
            return;
        }

        bool isAcidImmune = _bridge.LiveAcidImmunity(hive);
        bool allowsAllRawFoods = _bridge.LiveConsumeRawFoods(hive);
        var desired = new AppliedTraits(cold.Stats, raceId, hive, isAcidImmune, allowsAllRawFoods);

        if (_applied.TryGetValue(id, out var prior) && prior == desired)
            return;

        var set = world.Modifiers.ForCharacter(id);
        set.SetTrait(AcidModifierKey, ModifierTarget.ImmuneTo(WeatherAffecting.Acid), isAcidImmune);

        if (allowsAllRawFoods)
        {
            foreach (string foodId in _rawFoodIds)
                set.SetTrait(RawFoodsModifierKey, ModifierTarget.Eats(foodId), true);
        }
        else
        {
            // Remove only Playable Hivers' additive raw-foods key so Meitou evaluates each race's
            // merged FCS RaceData.SpecialFood (and any third-party ModifierTable food grants) verbatim.
            set.RemoveAll(RawFoodsModifierKey);
        }

        _applied[id] = desired;
    }

    bool TryResolvePlayableHive(string raceId, out HiveId hive)
    {
        if (_database is not null)
        {
            if (HiveLineageRegistry.ForDatabase(_database).TryGetPlayableHive(raceId, out hive))
                return true;

            if (FogmenRaces.IsPlayableFogman(raceId))
            {
                hive = HiveId.Deadhive;
                return true;
            }

            hive = default;
            return false;
        }

        return HiveLineageRegistry.TryGetPlayableHive(raceId, out hive);
    }

    void ClearCharacter(World world, CharacterId id)
    {
        _applied.Remove(id);
        if (!world.Characters.TryResolveNext(id, out int slot))
            return;

        if (world.Characters.Cold(slot)?.Stats is not null)
        {
            var set = world.Modifiers.ForCharacter(id);
            set.RemoveAll(AcidModifierKey);
            set.RemoveAll(RawFoodsModifierKey);
        }
    }
}
