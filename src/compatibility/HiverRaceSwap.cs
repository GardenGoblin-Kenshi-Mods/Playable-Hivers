using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Idempotent, player-only race conversion engine mapping recruited or save-loaded player Hivers from
/// external/vanilla NPC race IDs onto Playable Hivers' playable equivalents while preserving stats,
/// injuries, limb health, fitted prosthetics, worn gear, appearance sliders, and save persistence.
/// </summary>
public static class HiverRaceSwap
{
    /// <summary>Safe hunger assigned when converting a starved zero-hunger robot Queen onto a hunger-enabled Queen.</summary>
    const float RobotToOrganicDefaultHunger = 2.5f;

    /// <summary>
    /// Converts a player-faction character at <paramref name="slot"/> from a mapped source race ID to its
    /// Playable Hivers equivalent. Returns <c>false</c> without mutating state for non-player NPCs,
    /// already-converted characters, or unmapped races.
    /// </summary>
    public static bool TrySwapPlayerCharacter(
        World world,
        PopulationData data,
        int slot,
        Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);

        var characters = world.Characters;
        if (slot < 0 || slot >= characters.Next.Length)
            return false;

        var cold = characters.Cold(slot);
        if (cold is null)
            return false;

        bool isPlayerFaction = cold.IsPlayer
            || (world.Player.Faction >= 0 && cold.Faction == world.Player.Faction);
        if (!isPlayerFaction)
            return false;

        string currentRaceId = cold.Race?.StringId ?? cold.Appearance?.Race?.StringId ?? "";
        if (!HiverRaceRegistry.TryMapToPlayable(data.Db, currentRaceId, out string? targetRaceId))
            return false;

        if (string.Equals(currentRaceId, targetRaceId, StringComparison.Ordinal))
            return false;

        if (data.Db.Find(targetRaceId) is not { Type: FcsRecordType.Race } targetRaceRecord)
            return false;

        var previousRace = cold.Race;
        var targetRaceData = data.Bodies.Race(targetRaceRecord);

        // Keep Stats, Medical (injuries/blood/limbs/prosthetics), and Inventory in-place so all
        // progression and fitted prosthetics (e.g. Hive Prosthetics) survive conversion intact.
        cold.Race = targetRaceData;
        cold.FootprintRadius = targetRaceData.PathfindFootprintRadius;
        characters.Next[slot].WalkSpeed = targetRaceData.WalkSpeed;

        bool isHungerEnabledUpgrade = targetRaceData.HungerRate > 0f && (!targetRaceData.IsRobot || previousRace?.HungerRate <= 0f || previousRace?.IsRobot == true);
        if (isHungerEnabledUpgrade && cold.Medical is { } medical && medical.Hunger <= 0f)
            medical.Hunger = RobotToOrganicDefaultHunger;

        bool isAppearanceUpdated = TryRebuildAppearance(data, cold, targetRaceRecord);
        cold.LookEdited = true;

        if (cold.Inventory is not null)
            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);

        log?.Invoke(FormattableString.Invariant(
            $"compat race swap: {cold.Name} {currentRaceId} -> {targetRaceId} (appearanceUpdated={isAppearanceUpdated}, hungerUpgrade={isHungerEnabledUpgrade})"));
        return true;
    }

    static bool TryRebuildAppearance(PopulationData data, CharacterCold cold, GameRecord targetRaceRecord)
    {
        if (cold.Appearance is not { } look)
            return false;

        var baseRecord = look.Loadout?.Appearance.Record ?? look.Body?.Record;
        if (baseRecord is null)
            return false;

        var proposed = CharacterDraft.Copy(baseRecord);
        proposed.References["race"] = [new FcsReference(targetRaceRecord.StringId, 0, 0, 0)];

        var sanitized = data.Appearances?.Sanitize(proposed, targetRaceRecord) ?? proposed;
        var worn = cold.Inventory is { } inventory ? SavedKit.FromInventory(inventory) : [];
        var kit = SavedKit.LoadoutOf(sanitized, worn, data.Db, look.Loadout?.Seed ?? 0);
        if (kit is null)
            return false;

        SavedKit.SetLimbs(kit, cold.Medical, data.Db);
        if (data.Appearances?.Create(cold.RecordId, kit, cold.Shaved) is not { } updated)
            return false;

        cold.Appearance = updated;
        return true;
    }
}
