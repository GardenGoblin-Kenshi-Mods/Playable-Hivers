using Meitou.Data;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Applies Playable Hivers' player-only race traits through MeitouClient's native <see cref="ModifierTable"/>
/// (<see cref="ModifierTable.ForCharacter"/>) without mutating shared base race records or wild NPCs:
/// <list type="bullet">
///   <item>Live per-Hive <see cref="WeatherAffecting.Acid"/> immunity (replaces the <c>RaceData.ImmuneTo</c> Harmony patch).</item>
///   <item>Live per-Hive raw-food diet (<see cref="ModifierTarget.Eats"/>) across every discovered raw/special food item.</item>
///   <item>Playable Queen run-speed uplift (<c>3x</c> on vanilla <c>20..30</c> -> <c>60..90</c>) when the Queen's base race is slow, keeping wild NPC Queens untouched and robotic Queens robotic with hunger enabled.</item>
/// </list>
/// </summary>
public sealed class HiverModifierSystem(
    GameDatabase? database,
    SettingsBridge bridge) : IWorldReady, IRecruitObserver, ICharacterRemovedObserver
{
    public const string ModifierKey = "playable-hivers:player-traits";
    const float VanillaQueenFastThreshold = 60f;
    const float QueenRunSpeedMultiplier = 3f;

    readonly IReadOnlyList<string> _rawFoodIds = database is null
        ? []
        : CompatRaceMechanics.CollectRawFoodItemIds(database);

    readonly HashSet<CharacterId> _applied = [];

    /// <summary>Implements <see cref="IWorldReady.Ready"/>: applies player-only modifiers immediately on load/new game.</summary>
    public void Ready(World world, bool fromSave)
    {
        ArgumentNullException.ThrowIfNull(world);
        _applied.Clear();
        SyncAllPlayerCharacters(world);
    }

    /// <summary>Implements <see cref="ITickSystem.SlowWorld"/>: keeps player-only modifiers in sync with live settings and joins.</summary>
    public void SlowWorld(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        SyncAllPlayerCharacters(world);
    }

    /// <summary>Implements <see cref="IRecruitObserver.RecruitChanged"/>: applies on join and strips modifiers on dismissal.</summary>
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

    /// <summary>Implements <see cref="ICharacterRemovedObserver.Removed"/>: drops tracking for removed characters.</summary>
    public void Removed(World world, in CharacterRemoved removed) =>
        _applied.Remove(removed.Character);

    internal void SyncAllPlayerCharacters(World world)
    {
        var characters = world.Characters;
        int highWater = Math.Min(characters.HighWater, characters.Next.Length);
        int playerFaction = world.Player.Faction;

        for (int slot = 0; slot < highWater; slot++)
        {
            if (!characters.Next[slot].Alive)
                continue;

            var cold = characters.Cold(slot);
            if (cold?.Stats is null || cold.Race is null)
                continue;

            var id = characters.IdOf(slot);
            bool isPlayer = cold.IsPlayer || (playerFaction >= 0 && cold.Faction == playerFaction);
            if (!isPlayer)
            {
                if (_applied.Contains(id))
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
        if (!HiveLineageRegistry.TryGetPlayableHive(raceId, out var hive))
        {
            if (_applied.Contains(id))
                ClearCharacter(world, id);
            return;
        }

        var set = world.Modifiers.ForCharacter(id);
        set.SetTrait(ModifierKey, ModifierTarget.ImmuneTo(WeatherAffecting.Acid), bridge.LiveAcidImmunity(hive));

        bool allowRawFoods = bridge.LiveConsumeRawFoods(hive);
        foreach (string foodId in _rawFoodIds)
            set.SetTrait(ModifierKey, ModifierTarget.Eats(foodId), allowRawFoods);

        // Give slow base Queens (vanilla 20..30) the playable 60..90 run-speed uplift without touching
        // wild NPC Queens or over-boosting Queens that another mod (e.g. QueenRetexture) already sped up.
        if (QueenProfile.Of(raceId, database) is not null)
        {
            float baseMaxSpeed = ResolveBaseQueenMaxSpeed(raceId, currentRace.SpeedMaxSkill);
            if (baseMaxSpeed < VanillaQueenFastThreshold)
                set.Set(ModifierKey, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Multiply, QueenRunSpeedMultiplier);
            else
                set.Remove(ModifierKey, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Multiply);
        }
        else
        {
            set.Remove(ModifierKey, ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Multiply);
        }

        _applied.Add(id);
    }

    float ResolveBaseQueenMaxSpeed(string raceId, float fallback)
    {
        if (database?.Find(raceId) is { } record)
            return record.GetInt("speed max skill", (int)fallback);

        return fallback;
    }

    void ClearCharacter(World world, CharacterId id)
    {
        _applied.Remove(id);
        if (!world.Characters.TryResolveNext(id, out int slot))
            return;

        if (world.Characters.Cold(slot)?.Stats is not null)
            world.Modifiers.ForCharacter(id).RemoveAll(ModifierKey);
    }
}
