using Meitou.Data;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Juryrigged - All Races Playable</c>
/// (<c>Juryrigged - All Races Playable.mod</c>, Steam Workshop <c>3544471746</c>, by Wirlocke).
/// <c>Juryrigged - All Races Playable.mod</c> depends on <c>Animation - Collection Pack.mod</c> and sets
/// <c>playable = true</c> across 1,116 race records. All Hiver unlocks overlap natively with Playable Hivers'
/// direct base-race edits and character-creation filters (<see cref="HiverRaceRegistry"/> +
/// <c>PlayableRaces.Of</c>), so competing Queens (<c>57335</c>, <c>QueenRetexture</c>) and duplicate variants
/// are suppressed non-destructively, live <c>Playable Queens</c> / <c>Playable Praetorians</c> toggles remain
/// authoritative, phantom stub records for uninstalled Hiver mods are ignored via
/// <see cref="AnimationCollectionPackCompat.IsPhantomStub"/>, and all non-Hiver race unlocks stay untouched.
/// </summary>
static class JuryriggedAllRacesPlayableCompat
{
    public const string ModFileName = "Juryrigged - All Races Playable.mod";

    /// <summary>Returns whether <c>Juryrigged - All Races Playable.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(data, ModFileName, static _ => false);

    /// <summary>Logs detection status during data phase (all Hiver unlocks are deduplicated automatically).</summary>
    public static void EditData(CompatEditSession session)
    {
        if (!IsPresent(session.Data))
            return;

        session.Log(
            "compat JuryriggedAllRacesPlayable: detected (3544471746) — duplicate Hiver/Queen unlocks suppressed in character creation, phantom stubs isolated, and non-Hiver race unlocks preserved");
    }
}
