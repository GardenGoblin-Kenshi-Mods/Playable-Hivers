using System.Reflection;
using Meitou.Simulation;
using Meitou.Simulation.Player;

namespace PlayableHivers;

/// <summary>
/// Shared phase-aware character resolution, multi-faction classification, and squad-role ownership checks
/// supporting single-player, <c>SharedCoop</c>, and <c>FreeClans</c> multiplayer worlds.
/// </summary>
static class PlayerFactionHelper
{
    /// <summary>
    /// Resolves <paramref name="id"/> against the currently authoritative character buffer:
    /// <see cref="CharacterTable.IsAlive"/> between ticks (<see cref="TablePhase.Outside"/>, where newly
    /// spawned characters reside in <c>Previous</c>) and <see cref="CharacterTable.TryResolveNext"/> during ticks.
    /// </summary>
    internal static bool TryResolveCurrent(CharacterTable table, CharacterId id, out int slot)
    {
        if (table.Phase != TablePhase.Outside)
            return table.TryResolveNext(id, out slot);

        if (table.IsAlive(id))
        {
            slot = id.Slot;
            return true;
        }

        slot = -1;
        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="id"/> currently occupies a valid live/held slot in
    /// <paramref name="table"/> (including characters temporarily suspended by <c>OfflineProtection</c>).
    /// Never reads <c>internal</c> <c>CharacterCold.Id</c>.
    /// </summary>
    internal static bool IsHeldInTable(CharacterTable table, CharacterId id)
    {
        if (id.IsNone)
            return false;

        int slot = id.Slot;
        if ((uint)slot >= (uint)table.HighWater || table.Cold(slot) is null)
            return false;

        int tableGen = table.Phase != TablePhase.Outside
            ? table.Next[slot].Generation
            : table.Previous[slot].Generation;
        return tableGen == id.Generation;
    }

    /// <summary>
    /// Returns whether any slot in <paramref name="table"/> currently holds <paramref name="lastingId"/>
    /// (including characters suspended by <c>OfflineProtection</c>).
    /// </summary>
    internal static bool IsHeldInTable(CharacterTable table, LastingId lastingId)
    {
        if (lastingId.IsNone)
            return false;

        int highWater = table.HighWater;
        for (int slot = 0; slot < highWater; slot++)
        {
            if (table.Cold(slot) is { } cold && cold.LastingId == lastingId)
                return true;
        }

        return false;
    }

    static readonly PropertyInfo? s_creationMembersProp =
        typeof(PlayerSeat).GetProperty("CreationMembers", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    static readonly PropertyInfo? s_ownsFactionCreationProp =
        typeof(PlayerSeat).GetProperty("OwnsFactionCreation", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    static readonly PropertyInfo? s_starterProp =
        typeof(PlayerSeat).GetProperty("Starter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    internal static bool IsCreationSeatAccessorsReady =>
        s_starterProp is not null
        && s_creationMembersProp is not null
        && s_ownsFactionCreationProp is not null;

    internal static CharacterId[]? TryReadCreationMembers(PlayerSeat seat) =>
        s_creationMembersProp?.GetValue(seat) as CharacterId[];

    internal static bool TryReadOwnsFactionCreation(PlayerSeat seat) =>
        s_ownsFactionCreationProp?.GetValue(seat) is true;

    internal static CharacterId TryReadSeatStarter(PlayerSeat seat) =>
        s_starterProp?.GetValue(seat) is CharacterId id ? id : CharacterId.None;

    /// <summary>
    /// Resolves the <see cref="PlayerFaction"/> owning <paramref name="cold"/> (mirroring
    /// <c>PlayerRoster.OfCharacter</c>: active faction index first, else <c>Factions[0]</c> when <c>IsPlayer</c>).
    /// </summary>
    internal static PlayerFaction? ResolveHumanFaction(World world, CharacterCold? cold)
    {
        if (cold is null)
            return null;

        return world.Players.Of(cold.Faction)
            ?? (cold.IsPlayer && world.Players.Factions.Count > 0 ? world.Players.Factions[0] : null);
    }

    /// <summary>
    /// Returns whether <paramref name="feederCold"/> and <paramref name="targetCold"/> belong to the same
    /// human player faction (never matching rival <c>FreeClans</c> clans or factionless NPCs).
    /// </summary>
    internal static bool IsSamePlayerFaction(World world, CharacterCold feederCold, CharacterCold targetCold)
    {
        var feederFaction = ResolveHumanFaction(world, feederCold);
        if (feederFaction is { Exists: true })
            return feederFaction == ResolveHumanFaction(world, targetCold);

        return (feederCold.IsPlayer && targetCold.IsPlayer)
            || (feederCold.Faction >= 0 && feederCold.Faction == targetCold.Faction);
    }

    /// <summary>
    /// Returns whether <paramref name="id"/> (or its <paramref name="faction"/>) is currently held in character
    /// creation (mirroring <c>OfflineProtection.FindHeld</c> including <c>ApplyPausedInterfaceCommands</c>).
    /// </summary>
    internal static bool IsHeldInCreation(World world, CharacterId id, PlayerFaction? faction)
    {
        if (world.Settings.Server is not null
            && world.Players.Factions.Count > 0
            && faction is not null
            && faction == world.Players.Factions[0]
            && faction.InCreation)
        {
            return true;
        }

        foreach (var seat in world.Players.Seats)
        {
            if (!TryReadOwnsFactionCreation(seat) && TryReadCreationMembers(seat) is { Length: > 0 } members)
            {
                if (!id.IsNone && Array.IndexOf(members, id) >= 0)
                    return true;
            }
            else if (seat.Id > 0 && faction is not null && seat.Faction == faction && !TryReadSeatStarter(seat).IsNone)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="faction"/> is suspended by server <c>FreezeOffline</c> because no remote
    /// non-away seat currently plays it (mirroring <c>OfflineProtection.FindOffline</c>).
    /// </summary>
    internal static bool IsOfflineFrozen(World world, PlayerFaction? faction)
    {
        if (world.Settings.Server?.FreezeOffline != true || faction is not { Exists: true, Dissolved: false })
            return false;

        foreach (var seat in world.Players.Seats)
        {
            if (seat.Faction == faction && seat.Id > 0 && !seat.Away)
                return false;
        }

        return true;
    }

    /// <summary>Returns whether <paramref name="cold"/> belongs to any active (non-dissolved) human player faction.</summary>
    internal static bool IsHumanPlayerCharacter(World world, CharacterCold? cold) =>
        cold is not null
        && (cold.Faction >= 0 && world.Players.Of(cold.Faction) is { } faction
            ? !faction.Dissolved
            : cold.IsPlayer);

    /// <summary>Returns whether <paramref name="faction"/> is an active (non-dissolved) human player faction.</summary>
    internal static bool IsHumanPlayerFaction(World world, int faction) =>
        faction >= 0 && world.Players.Of(faction) is { Dissolved: false };

    /// <summary>
    /// Validates that <paramref name="command"/> originates from a valid seat whose faction owns
    /// <paramref name="cold"/> and whose squad-role permissions allow controlling <paramref name="cold"/>'s squad.
    /// </summary>
    internal static bool IsCommandFromOwner(World world, SimCommand command, CharacterCold? cold)
    {
        if (cold is null || world.Players.SeatOf(command) is not { } seat || seat.Faction.Dissolved)
            return false;

        if (!seat.Faction.Includes(cold))
            return false;

        return seat.Id == 0 || seat.Faction.Roles.MayControl(cold.SquadId, seat.MemberKey);
    }

    /// <summary>
    /// Host-thread ownership and squad-role filter mirroring <c>OverviewSquadsTab.ViewerControls</c>.
    /// Rejects non-player characters up front so spectator or default <c>Viewer.Faction &lt; 0</c> snapshots
    /// never match wild NPCs.
    /// </summary>
    internal static bool IsViewerControlled(WorldSnapshot? snapshot, CharacterSnapshot character)
    {
        if (!character.IsPlayer)
            return false;

        if (snapshot is null)
            return true;

        if (snapshot.Viewer.SeatId > 0 && snapshot.Viewer.Faction < 0)
            return false;

        if (snapshot.Viewer.Faction >= 0 && character.Faction != snapshot.Viewer.Faction)
            return false;

        if (snapshot.Viewer.SeatId > 0 && character.SquadId >= 0 && snapshot.PlayerSquads.Count > 0)
        {
            bool isOwner = false;
            foreach (var listing in snapshot.Players)
            {
                if (listing.Seat == snapshot.Viewer.SeatId && listing.Role == FactionRole.Owner)
                {
                    isOwner = true;
                    break;
                }
            }

            foreach (var squad in snapshot.PlayerSquads)
            {
                if (squad.Id == character.SquadId)
                    return squad.ControlledBy(snapshot.Viewer.SeatId, isOwner);
            }

            return false;
        }

        return true;
    }
}
