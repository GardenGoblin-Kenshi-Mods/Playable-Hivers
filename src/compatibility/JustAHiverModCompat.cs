using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Just a Hiver Mod</c> (<c>Just a Hiver Mod.mod</c>, Workshop <c>1394434292</c>,
/// also a dependency of <c>Ultimate Hive Mod</c>). Propagates its shirt-slot unlocks (<c>no shirts = false</c>
/// on Deadhive + Queens) onto Playable Hivers' vanilla-derived races when
/// <see cref="HiveSettings.ApplyJustAHiverModSlotUnlocks"/> is On (default).
/// Soldier/Praetorian <c>Hiver Shell</c> helmet unlocks are handled separately by
/// <see cref="CompatRaceMechanics.ApplyHiverShellHelmetCompatibility"/> under <see cref="HiveSettings.ApplyHiverShellHelmets"/>.
/// </summary>
static class JustAHiverModCompat
{
    public const string ModFileName = "Just a Hiver Mod.mod";

    static readonly (string PlayableRaceId, string SourceRaceId)[] ShirtUnlockPairs =
    [
        (HiverRaceRegistry.WesternQueenId, HiverRaceRegistry.VanillaHiveQueenId),
        (HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.VanillaHiveQueenId),
        (HiverRaceRegistry.DeadhiveWorkerId, HiverRaceRegistry.VanillaDeadhiveWorkerId),
        (HiverRaceRegistry.DeadhiveSoldierId, HiverRaceRegistry.VanillaDeadhiveSoldierId),
        (HiverRaceRegistry.DeadhivePrinceId, HiverRaceRegistry.VanillaDeadhivePrinceId),
        (HiverRaceRegistry.DeadhiveQueenId, HiverRaceRegistry.VanillaHiveQueenId),
    ];

    /// <summary>Returns whether <c>Just a Hiver Mod.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find(HiverRaceRegistry.VanillaSouthernSoldierId) is { Type: FcsRecordType.Race } southSoldier
                && southSoldier.ModifiedBy.Any(m => string.Equals(m, ModFileName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Data-phase: mirrors <c>Just a Hiver Mod.mod</c>'s shirt-slot unlocks (<c>no shirts = false</c>) onto
    /// Playable Hivers' vanilla-derived Deadhive and Queens when <see cref="HiveSettings.ApplyJustAHiverModSlotUnlocks"/>
    /// is On (default), applies standardized Soldier/Praetorian <c>Hiver Shell</c> helmet compatibility via
    /// <see cref="HiveSettings.ApplyHiverShellHelmets"/>, and propagates Hive Queen <c>natural armour</c>
    /// (<c>Hiver Exoskeleton</c> &amp; <c>Hiver Shell</c>) via <see cref="HiveSettings.ApplyHiverQueenNaturalArmour"/>.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? applyUnlocksOverride = null)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasJustAHiverMod = true;
        bool applyUnlocks = applyUnlocksOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.ApplyJustAHiverModSlotUnlocks),
            defaultValue: true);

        int updated = 0;
        if (applyUnlocks)
        {
            foreach (var (playableId, sourceId) in ShirtUnlockPairs)
            {
                if (!session.HasRace(playableId) || session.Data.Find(sourceId) is not { Type: FcsRecordType.Race } source)
                    continue;

                if (!source.GetBool("no shirts", true))
                {
                    session.GetOrEdit(playableId).Bools["no shirts"] = false;
                    updated++;
                }
            }
        }
        else
        {
            session.Log("compat JustAHiverMod: shirt slot unlocks disabled by setting; preserving vanilla no shirts");
        }

        int hiverShellUpdated = CompatRaceMechanics.ApplyHiverShellHelmetCompatibility(session);
        int naturalArmourUpdated = CompatRaceMechanics.ApplyQueenNaturalArmourIfEnabled(session);
        updated += hiverShellUpdated + naturalArmourUpdated;

        session.Log(FormattableString.Invariant(
            $"compat JustAHiverMod: applied slot unlocks/Hiver Shell/natural armour ({updated} update(s); shirts={applyUnlocks}, hiverShell={hiverShellUpdated}, queenNaturalArmour={naturalArmourUpdated})"));
        return updated;
    }
}
