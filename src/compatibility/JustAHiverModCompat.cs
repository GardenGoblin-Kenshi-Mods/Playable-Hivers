using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Just a Hiver Mod</c> (<c>Just a Hiver Mod.mod</c>, Workshop <c>1394434292</c>,
/// also a dependency of <c>Ultimate Hive Mod</c>). Propagates its equipment-slot unlocks (<c>no hats = false</c>
/// on Soldiers and <c>no shirts = false</c> on Deadhive + Queens) onto Playable Hivers' vanilla-derived races
/// when <see cref="HiveSettings.ApplyJustAHiverModSlotUnlocks"/> is On (default).
/// </summary>
static class JustAHiverModCompat
{
    public const string ModFileName = "Just a Hiver Mod.mod";

    static readonly (string PlayableRaceId, string SourceRaceId, bool UnlockHats, bool UnlockShirts)[] SlotUnlockPairs =
    [
        (HiverRaceRegistry.WesternQueenId, HiverRaceRegistry.VanillaHiveQueenId, false, true),
        (HiverRaceRegistry.SouthernSoldierId, HiverRaceRegistry.VanillaSouthernSoldierId, true, false),
        (HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.VanillaHiveQueenId, false, true),
        (HiverRaceRegistry.DeadhiveWorkerId, HiverRaceRegistry.VanillaDeadhiveWorkerId, false, true),
        (HiverRaceRegistry.DeadhiveSoldierId, HiverRaceRegistry.VanillaDeadhiveSoldierId, true, true),
        (HiverRaceRegistry.DeadhivePrinceId, HiverRaceRegistry.VanillaDeadhivePrinceId, false, true),
        (HiverRaceRegistry.DeadhiveQueenId, HiverRaceRegistry.VanillaHiveQueenId, false, true),
    ];

    /// <summary>Returns whether <c>Just a Hiver Mod.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find(HiverRaceRegistry.VanillaSouthernSoldierId) is { Type: FcsRecordType.Race } southSoldier
                && southSoldier.ModifiedBy.Any(m => string.Equals(m, ModFileName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Data-phase: mirrors <c>Just a Hiver Mod.mod</c>'s <c>no hats = false</c> / <c>no shirts = false</c>
    /// unlocks onto Playable Hivers' vanilla-derived races when enabled.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? applyUnlocksOverride = null)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasJustAHiverMod = true;
        bool applyUnlocks = applyUnlocksOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyJustAHiverModSlotUnlocks),
            defaultValue: true);
        if (!applyUnlocks)
        {
            session.Log("compat JustAHiverMod: slot unlocks disabled by setting; preserving vanilla no hats / no shirts");
            return 0;
        }

        int updated = 0;
        foreach (var (playableId, sourceId, unlockHats, unlockShirts) in SlotUnlockPairs)
        {
            if (!session.HasRace(playableId) || session.Data.Find(sourceId) is not { Type: FcsRecordType.Race } source)
                continue;

            bool modified = false;
            if (unlockHats && !source.GetBool("no hats", true))
            {
                session.GetOrEdit(playableId).Bools["no hats"] = false;
                modified = true;
            }

            if (unlockShirts && !source.GetBool("no shirts", true))
            {
                session.GetOrEdit(playableId).Bools["no shirts"] = false;
                modified = true;
            }

            if (modified)
                updated++;
        }

        session.Log(FormattableString.Invariant(
            $"compat JustAHiverMod: applied equipment slot unlocks to {updated} Playable Hivers race(s)"));
        return updated;
    }
}
