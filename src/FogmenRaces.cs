using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;

namespace PlayableHivers;

/// <summary>
/// Central registry of playable Deadhive races, vanilla/external NPC Deadhive races, and the vanilla Deadhive faction.
/// Optional bridge packages (such as Kenshi Kids compatibility layers) and compatibility modules (such as Hives Expanded)
/// may register additional playable or NPC Deadhive races keyed by <c>ownerModId</c>; registrations are cleaned up on
/// <see cref="PlayableHiversMod.DependentFailed"/>.
/// </summary>
public static class FogmenRaces
{
    /// <summary>Playable Deadhive Worker race record ID (base Deadhive Worker marked playable).</summary>
    public const string PlayableWorkerId = NpcWorkerId;

    /// <summary>Playable Deadhive Soldier race record ID (base Deadhive Soldier marked playable).</summary>
    public const string PlayableSoldierId = NpcSoldierId;

    /// <summary>Playable Deadhive Prince race record ID (base Deadhive Prince marked playable).</summary>
    public const string PlayablePrinceId = NpcPrinceId;

    /// <summary>Playable Deadhive Queen race record ID (runtime-added).</summary>
    public const string PlayableQueenId = "41-PlayableHivers.mod";

    /// <summary>Vanilla NPC Deadhive Worker race record ID.</summary>
    public const string NpcWorkerId = "42027-rebirth.mod";

    /// <summary>Vanilla NPC Deadhive Soldier race record ID.</summary>
    public const string NpcSoldierId = "42031-rebirth.mod";

    /// <summary>Vanilla NPC Deadhive Prince race record ID.</summary>
    public const string NpcPrinceId = "18915-small_changes_otto.mod";

    /// <summary>Vanilla Deadhive (<c>Fogmen</c>) faction record ID.</summary>
    public const string DeadhiveFactionId = "18893-rebirth.mod";

    static readonly HashSet<string> s_builtInPlayableIds = new(StringComparer.Ordinal)
    {
        PlayableWorkerId,
        PlayableSoldierId,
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
    static readonly List<(string OwnerModId, string NpcRaceId, string PlayableRaceId)> s_extraNpc = [];

    /// <summary>
    /// Registers an additional playable Deadhive race (for example a child Deadhive race from a bridge mod
    /// or a cloned Hives Expanded Deadhive Praetorian).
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

    /// <summary>
    /// Registers an external NPC Deadhive race (for example Hives Expanded's <c>1535116-Hiver_Expansion.mod</c>)
    /// mapped to its playable Deadhive equivalent.
    /// </summary>
    public static void RegisterNpcFogmanRace(string ownerModId, string npcRaceId, string playableRaceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerModId);
        ArgumentException.ThrowIfNullOrWhiteSpace(npcRaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(playableRaceId);

        lock (s_sync)
        {
            s_extraNpc.RemoveAll(entry =>
                string.Equals(entry.OwnerModId, ownerModId, StringComparison.Ordinal)
                && string.Equals(entry.NpcRaceId, npcRaceId, StringComparison.Ordinal));
            s_extraNpc.Add((ownerModId, npcRaceId, playableRaceId));
        }
    }

    /// <summary>Unregisters every extra playable and NPC Deadhive race registered by <paramref name="ownerModId"/>.</summary>
    public static void UnregisterOwner(string ownerModId)
    {
        if (string.IsNullOrWhiteSpace(ownerModId))
            return;

        lock (s_sync)
        {
            s_extraPlayable.RemoveAll(entry =>
                string.Equals(entry.OwnerModId, ownerModId, StringComparison.Ordinal));
            s_extraNpc.RemoveAll(entry =>
                string.Equals(entry.OwnerModId, ownerModId, StringComparison.Ordinal));
        }
    }

    /// <summary>Returns whether <paramref name="raceId"/> is a Playable Hivers (or registered) playable Deadhive race.</summary>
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

    /// <summary>Returns whether <paramref name="race"/> is a playable Deadhive race.</summary>
    public static bool IsPlayableFogman(RaceData? race) => race is not null && IsPlayableFogman(race.StringId);

    /// <summary>Returns whether <paramref name="raceId"/> is a playable Deadhive Prince or Deadhive Queen race.</summary>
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

    /// <summary>Returns whether <paramref name="race"/> is a playable Deadhive Prince or Deadhive Queen race.</summary>
    public static bool IsFogPrinceOrQueen(RaceData? race) => race is not null && IsFogPrinceOrQueen(race.StringId);

    /// <summary>Returns whether <paramref name="raceId"/> is a vanilla or registered external NPC Deadhive race.</summary>
    public static bool IsNpcFogman(string? raceId)
    {
        if (string.IsNullOrEmpty(raceId))
            return false;

        if (s_npcFogmanIds.Contains(raceId))
            return true;

        lock (s_sync)
        {
            foreach (var entry in s_extraNpc)
            {
                if (string.Equals(entry.NpcRaceId, raceId, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    /// <summary>Returns whether <paramref name="race"/> is a vanilla or registered external NPC Deadhive race.</summary>
    public static bool IsNpcFogman(RaceData? race) => race is not null && IsNpcFogman(race.StringId);

    /// <summary>
    /// Maps a vanilla or registered external NPC Deadhive race ID to its matching Playable Hivers Deadhive race ID.
    /// </summary>
    public static bool TryMapNpcToPlayable(string? npcRaceId, out string playableRaceId)
    {
        switch (npcRaceId)
        {
            case NpcWorkerId:
                playableRaceId = PlayableWorkerId;
                return true;
            case NpcSoldierId:
                playableRaceId = PlayableSoldierId;
                return true;
            case NpcPrinceId:
                playableRaceId = PlayablePrinceId;
                return true;
        }

        if (!string.IsNullOrEmpty(npcRaceId))
        {
            lock (s_sync)
            {
                foreach (var entry in s_extraNpc)
                {
                    if (string.Equals(entry.NpcRaceId, npcRaceId, StringComparison.Ordinal))
                    {
                        playableRaceId = entry.PlayableRaceId;
                        return true;
                    }
                }
            }
        }

        playableRaceId = "";
        return false;
    }

    /// <summary>Returns whether <paramref name="raceId"/> is either a playable or NPC Deadhive race.</summary>
    public static bool IsAnyFogman(string? raceId) => IsPlayableFogman(raceId) || IsNpcFogman(raceId);

    /// <summary>Returns whether <paramref name="race"/> is either a playable or NPC Deadhive race.</summary>
    public static bool IsAnyFogman(RaceData? race) => race is not null && IsAnyFogman(race.StringId);

    /// <summary>Returns whether <paramref name="factionIndex"/> resolves to the vanilla Deadhive (<c>Fogmen</c>) faction.</summary>
    public static bool IsDeadhiveFaction(FactionRelations? relations, int factionIndex)
    {
        if (relations is null || !relations.Contains(factionIndex))
            return false;

        return string.Equals(relations.Factions[factionIndex].Id, DeadhiveFactionId, StringComparison.Ordinal);
    }
}
