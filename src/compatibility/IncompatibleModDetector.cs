using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Detects hard-incompatible birthing mods — RE_Kenshi native DLL mods (<c>QueenBirth.mod</c> /
/// <c>DarkHiveBirthing.mod</c>) and conflicting Meitou code-mod ports (<c>QueenBirthing.mod</c>, Workshop
/// <c>3844431111</c>) — plus benign/redundant collection patches (<c>Dark Hive_Hiver Expansion compatibility patch.mod</c>).
/// Logs actionable errors unconditionally via <c>context.LogError</c> and records one-time player notices
/// for <see cref="HiverCompatNormalizationSystem.Ready"/>.
/// </summary>
static class IncompatibleModDetector
{
    public const string QueenBirthModFile = "QueenBirth.mod";
    public const string QueenBirthStartId = "11-test.mod";

    public const string QueenBirthingPortModFile = "QueenBirthing.mod";
    public const string QueenBirthingPortWarningMessage =
        "Incompatible mod detected: QueenBirthing.mod ([Meitou Client] Queen Birthing Port). Disable it — Playable Hivers replaces it natively.";

    public const string DarkHiveBirthingModFile = "DarkHiveBirthing.mod";
    public const string DarkHiveQueenSourceId = "5007287-Dark Hive.mod";
    public const string DarkHiveBirthingCorruptedQueenName = "Dark Hive DQuen";

    public const string DarkHiveHeCompatPatchModFile = "Dark Hive_Hiver Expansion compatibility patch.mod";
    public const string PlayableHivePraetorianUnlockerModFile = "Playable Hive Praetorian Race for Hives Expanded.mod";

    /// <summary>Returns whether original RE_Kenshi <c>QueenBirth.mod</c> (<c>3777203526</c>) is loaded.</summary>
    public static bool IsQueenBirthPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            QueenBirthModFile,
            db => db.Find(QueenBirthStartId) is { Type: FcsRecordType.NewGameStartoff } start
                && string.Equals(start.Name, "Exiled Queen", StringComparison.Ordinal));

    /// <summary>Returns whether conflicting Meitou code-mod port <c>QueenBirthing.mod</c> (<c>3844431111</c>, <c>[Meitou Client] Queen Birthing Port</c>) is loaded.</summary>
    public static bool IsQueenBirthingPortPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(data, QueenBirthingPortModFile, static _ => false);

    /// <summary>Returns whether RE_Kenshi <c>DarkHiveBirthing.mod</c> (<c>3786129514</c>) is loaded.</summary>
    public static bool IsDarkHiveBirthingPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            DarkHiveBirthingModFile,
            db => db.Find(DarkHiveQueenSourceId) is { Type: FcsRecordType.Race } race
                && string.Equals(race.Name, DarkHiveBirthingCorruptedQueenName, StringComparison.Ordinal));

    /// <summary>Returns whether benign/redundant <c>Dark Hive_Hiver Expansion compatibility patch.mod</c> (<c>1910886039</c>) is loaded.</summary>
    public static bool IsDarkHiveHePatchPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(data, DarkHiveHeCompatPatchModFile, static _ => false);

    /// <summary>Returns whether overlapping/redundant <c>Playable Hive Praetorian Race for Hives Expanded.mod</c> (<c>1850402269</c>) is loaded.</summary>
    public static bool IsPlayablePraetorianUnlockerPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(
            data,
            PlayableHivePraetorianUnlockerModFile,
            static db => db.Find(HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId) is { Type: FcsRecordType.RaceGroup });

    /// <summary>
    /// Runs in <c>EditData</c>: logs errors for incompatible RE_Kenshi DLL mods, queues one-time player warnings,
    /// suppresses conflicting edits (e.g. <c>DarkHiveBirthing.mod</c>'s <c>Dark Hive DQuen</c> rename), and notes
    /// redundant collection patches cleanly.
    /// </summary>
    public static int EditData(CompatEditSession session)
    {
        int hardConflicts = 0;

        if (IsQueenBirthPresent(session.Data))
        {
            hardConflicts++;
            session.LogError(
                "INCOMPATIBLE MOD DETECTED: QueenBirth.mod (Workshop 3777203526, RE_Kenshi native DLL) conflicts with Playable Hivers. Disable QueenBirth.mod in mods.cfg — Playable Hivers is a complete Meitou-native replacement.");
            session.Lineages.AddIncompatibleWarning(
                "Incompatible mod detected: QueenBirth.mod (RE_Kenshi). Disable it — Playable Hivers replaces it natively.");
        }

        if (IsQueenBirthingPortPresent(session.Data))
        {
            hardConflicts++;
            session.LogError(
                "INCOMPATIBLE MOD DETECTED: QueenBirthing.mod (Workshop 3844431111, [Meitou Client] Queen Birthing Port) conflicts with Playable Hivers (competing Queen birthing UI, commands, and Exiled Queen mechanics). Disable QueenBirthing.mod (and QueenBirth.mod) in mods.cfg — Playable Hivers replaces it natively.");
            session.Lineages.AddIncompatibleWarning(QueenBirthingPortWarningMessage);
        }

        if (IsDarkHiveBirthingPresent(session.Data))
        {
            hardConflicts++;
            session.LogError(
                "INCOMPATIBLE MOD DETECTED: DarkHiveBirthing.mod (Workshop 3786129514, RE_Kenshi native DLL) conflicts with Playable Hivers. Disable DarkHiveBirthing.mod in mods.cfg — Playable Hivers handles Dark Hive Queen birthing natively.");
            session.Lineages.AddIncompatibleWarning(
                "Incompatible mod detected: DarkHiveBirthing.mod (RE_Kenshi). Disable it — Playable Hivers handles Dark Hive Queen birthing natively.");
        }

        if (IsDarkHiveHePatchPresent(session.Data))
        {
            session.Log(
                "compat DarkHive_HivesExpandedPatch: detected redundant collection patch (1910886039) — safe to keep or disable; Playable Hivers handles Hives Expanded armor compatibility automatically while preserving NPC loadouts");
        }

        if (IsPlayablePraetorianUnlockerPresent(session.Data))
        {
            session.Lineages.SuppressRaceGroupInCreation(HiveLineageRegistry.PlayablePraetorianModDeadhiveGroupId);
            session.Log(
                "compat PlayableHivePraetorianUnlocker: detected redundant unlocker (1850402269) — duplicate Deadhive group suppressed cleanly; safe to disable because Playable Hivers natively makes Hives Expanded Praetorians playable and birthable");
        }

        return hardConflicts;
    }
}
