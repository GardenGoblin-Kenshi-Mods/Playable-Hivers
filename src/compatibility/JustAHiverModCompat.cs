using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Just a Hiver Mod</c> (<c>Just a Hiver Mod.mod</c>, Workshop <c>1394434292</c>,
/// also a dependency of <c>Ultimate Hive Mod</c>). Mirrors <c>57335-Newwworld.mod</c>'s shirt-slot unlock onto
/// Playable Hivers' explicit Queen records (<c>33</c>, <c>37</c>, <c>41</c>) and propagates Hive Queen
/// <c>natural armour</c> (<c>Hiver Exoskeleton</c> &amp; <c>Hiver Shell</c>) via
/// <see cref="HiveSettings.ApplyHiverQueenNaturalArmour"/>.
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
    /// Data-phase: mirrors <c>Just a Hiver Mod.mod</c>'s Queen shirt-slot unlock from <c>57335-Newwworld.mod</c>
    /// onto Playable Hivers' 3 explicit Queens and propagates Hive Queen <c>natural armour</c>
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
