using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Just a Hiver Mod</c> (<c>Just a Hiver Mod.mod</c>, Workshop <c>1394434292</c>,
/// also a dependency of <c>Ultimate Hive Mod</c>). Marks JHM available and propagates Hive Queen
/// <c>natural armour</c> (<c>Hiver Exoskeleton</c> &amp; <c>Hiver Shell</c>) via
/// <see cref="HiveSettings.ApplyHiverQueenNaturalArmour"/>; standardized Queen shirt-slot and Hiver-shirt
/// unlocking across all built-in and external Queens is reconciled automatically in
/// <see cref="CompatRaceMechanics.ReconcileHiverEquipmentSlots"/> and
/// <see cref="CompatRaceMechanics.ReconcileHiverHeadAndShirtRules"/>.
/// </summary>
static class JustAHiverModCompat
{
    public const string ModFileName = "Just a Hiver Mod.mod";

    /// <summary>Returns whether <c>Just a Hiver Mod.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            ModFileName,
            static db => db.Find(HiverRaceRegistry.VanillaSouthernSoldierId) is { Type: FcsRecordType.Race } southSoldier
                && southSoldier.ModifiedBy.Any(m => string.Equals(m, ModFileName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Data-phase: marks <c>Just a Hiver Mod</c> available and propagates Hive Queen <c>natural armour</c>
    /// (<c>Hiver Exoskeleton</c> &amp; <c>Hiver Shell</c>) when <see cref="HiveSettings.ApplyHiverQueenNaturalArmour"/>
    /// is On (default).
    /// </summary>
    public static int EditData(CompatEditSession session)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasJustAHiverMod = true;

        int naturalArmourUpdated = CompatRaceMechanics.ApplyQueenNaturalArmourIfEnabled(session);

        session.Log(FormattableString.Invariant(
            $"compat JustAHiverMod: applied Queen compat ({naturalArmourUpdated} natural armour update(s))"));
        return naturalArmourUpdated;
    }
}
