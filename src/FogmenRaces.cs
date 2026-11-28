using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;

namespace PlayableHivers;

/// <summary>
/// Central registry of playable Fogmen races, vanilla NPC Deadhive races, and the vanilla Deadhive faction.
/// Optional bridge packages (such as Kenshi Kids compatibility layers) may register additional playable Fogmen races
/// keyed by <c>ownerModId</c>; registrations are cleaned up on <see cref="PlayableHiversMod.DependentFailed"/>.
/// </summary>
public static class FogmenRaces
{
    /// <summary>Playable Fog Worker Drone race record ID.</summary>
    public const string PlayableWorkerId = "38-PlayableHivers.mod";

    /// <summary>Playable Fog Praetorian race record ID.</summary>
    public const string PlayablePraetorianId = "39-PlayableHivers.mod";

    /// <summary>Playable Fog Prince race record ID.</summary>
    public const string PlayablePrinceId = "40-PlayableHivers.mod";

    /// <summary>Playable Fog Queen race record ID.</summary>
    public const string PlayableQueenId = "41-PlayableHivers.mod";

    /// <summary>Vanilla NPC Deadhive Worker race record ID.</summary>
    public const string NpcWorkerId = "42027-rebirth.mod";

    /// <summary>Vanilla NPC Deadhive Soldier race record ID.</summary>
    public const string NpcSoldierId = "42031-rebirth.mod";

    /// <summary>Vanilla NPC Deadhive Prince race record ID.</summary>
    public const string NpcPrinceId = "18915-small_changes_otto.mod";

    /// <summary>Vanilla Deadhive ("Fogmen") faction record ID.</summary>
    public const string DeadhiveFactionId = "18893-rebirth.mod";

    static readonly HashSet<string> s_builtInPlayableIds = new(StringComparer.Ordinal)
    {
        PlayableWorkerId,
        PlayablePraetorianId,
        PlayablePrinceId,
        PlayableQueenId,
    };

    static readonly HashSet<string> s_builtInPrinceOrQueenIds = new(StringComparer.Ordinal)
    {
        PlayablePrinceId,
        PlayableQueenId,
    };

    static readonly HashSet<string> s_npcFogmanIds = new(StringComparer.Ordinal)
    {
        NpcWorkerId,
        NpcSoldierId,
        NpcPrinceId,
    };

    static readonly Lock s_sync = new();
    static readonly List<(string OwnerModId, string RaceId, bool IsLeaderCaste)> s_extraPlayable = [];

    /// <summary>
    /// Registers an additional playable Fogman race (for example a child Fogman race from a bridge mod).
    /// </summary>
    public static void RegisterPlayableFogmanRace(string ownerModId, string raceId, bool isLeaderCaste = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerModId);
        ArgumentException.ThrowIfNullOrWhiteSpace(raceId);

        lock (s_sync)
        {
            s_extraPlayable.RemoveAll(entry =>
                string.Equals(entry.OwnerModId, ownerModId, StringComparison.Ordinal)
                && string.Equals(entry.RaceId, raceId, StringComparison.Ordinal));
            s_extraPlayable.Add((ownerModId, raceId, isLeaderCaste));
        }
    }

    /// <summary>Unregisters every extra Fogman race registered by <paramref name="ownerModId"/>.</summary>
    public static void UnregisterOwner(string ownerModId)
    {
        if (string.IsNullOrWhiteSpace(ownerModId))
            return;

        lock (s_sync)
        {
            s_extraPlayable.RemoveAll(entry =>
                string.Equals(entry.OwnerModId, ownerModId, StringComparison.Ordinal));
        }
    }

    /// <summary>Returns whether <paramref name="raceId"/> is a Playable Hivers (or registered bridge) playable Fogman race.</summary>
    public static bool IsPlayableFogman(string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;

        if (s_builtInPlayableIds.Contains(raceId))
            return true;

        lock (s_sync)
        {
            foreach (var entry in s_extraPlayable)
            {
                if (string.Equals(entry.RaceId, raceId, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    /// <summary>Returns whether <paramref name="race"/> is a playable Fogman race.</summary>
    public static bool IsPlayableFogman(RaceData? race) => race is not null && IsPlayableFogman(race.StringId);

    /// <summary>Returns whether <paramref name="raceId"/> is a playable Fog Prince or Fog Queen race.</summary>
    public static bool IsFogPrinceOrQueen(string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;

        if (s_builtInPrinceOrQueenIds.Contains(raceId))
            return true;

        lock (s_sync)
        {
            foreach (var entry in s_extraPlayable)
            {
                if (entry.IsLeaderCaste && string.Equals(entry.RaceId, raceId, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    /// <summary>Returns whether <paramref name="race"/> is a playable Fog Prince or Fog Queen race.</summary>
    public static bool IsFogPrinceOrQueen(RaceData? race) => race is not null && IsFogPrinceOrQueen(race.StringId);

    /// <summary>Returns whether <paramref name="raceId"/> is a vanilla NPC Deadhive (Fogman) race.</summary>
    public static bool IsNpcFogman(string? raceId) =>
        !string.IsNullOrEmpty(raceId) && s_npcFogmanIds.Contains(raceId);

    /// <summary>Returns whether <paramref name="race"/> is a vanilla NPC Deadhive (Fogman) race.</summary>
    public static bool IsNpcFogman(RaceData? race) => race is not null && IsNpcFogman(race.StringId);

    /// <summary>
    /// Maps a vanilla NPC Deadhive race ID to its matching Playable Hivers Fogman race ID
    /// (Fogman → Fog Worker Drone, Fog Heavy → Fog Praetorian, Fog Prince → Fog Prince).
    /// </summary>
    public static bool TryMapNpcToPlayable(string? npcRaceId, out string playableRaceId)
    {
        switch (npcRaceId)
        {
            case NpcWorkerId:
                playableRaceId = PlayableWorkerId;
                return true;
            case NpcSoldierId:
                playableRaceId = PlayablePraetorianId;
                return true;
            case NpcPrinceId:
                playableRaceId = PlayablePrinceId;
                return true;
            default:
                playableRaceId = "";
                return false;
        }
    }

    /// <summary>Returns whether <paramref name="raceId"/> is either a playable or vanilla NPC Fogman race.</summary>
    public static bool IsAnyFogman(string? raceId) => IsPlayableFogman(raceId) || IsNpcFogman(raceId);

    /// <summary>Returns whether <paramref name="race"/> is either a playable or vanilla NPC Fogman race.</summary>
    public static bool IsAnyFogman(RaceData? race) => race is not null && IsAnyFogman(race.StringId);

    /// <summary>Returns whether <paramref name="factionIndex"/> resolves to the vanilla Deadhive (<c>Fogmen</c>) faction.</summary>
    public static bool IsDeadhiveFaction(FactionRelations? relations, int factionIndex)
    {
        if (relations is null || !relations.Contains(factionIndex))
            return false;

        return string.Equals(relations.Factions[factionIndex].Id, DeadhiveFactionId, StringComparison.Ordinal);
    }
}
