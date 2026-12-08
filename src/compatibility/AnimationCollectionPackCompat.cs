using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>MEGA All-In-One Compatibility Pack</c>
/// (<c>Animation - Collection Pack.mod</c>, Steam Workshop <c>3066628535</c>, by Anrhaa)
/// and shared phantom-stub provenance helpers used across compatibility passes.
/// <list type="bullet">
///   <item><b>Phantom-stub isolation:</b> <c>Animation - Collection Pack.mod</c> pre-declares ~1,882 third-party
///   <c>Race</c> stubs (<c>Flags = 0xC040</c>) and ~6,327 <c>Armour</c> stubs (including <c>Hiver Head Shell</c>,
///   <c>QueenRetexture</c>, <c>Hives Expanded</c>, and external Hiver lineages) so animations and armor lists
///   merge without hard dependencies. <see cref="IsPhantomStub"/> rejects records contributed solely by
///   <c>Animation - Collection Pack.mod</c> or <c>Juryrigged - All Races Playable.mod</c> so uninstalled mods
///   never false-trigger external Hive lineages, companion patches, <c>QueenRetexture</c>, or <c>Hiver Shell</c>.</item>
///   <item><b>Load-order verification:</b> By Anrhaa's official load-order specification,
///   <c>Animation - Collection Pack.mod</c> must load near the top (above race, armor, and overhaul mods);
///   placing it below a Hiver mod merges its blank stub records over that mod's meshes, textures, and stats
///   (<c>RecordAlreadyDefined</c>). <see cref="EditData"/> detects misordered Hiver mods, logs an actionable
///   error, and queues a one-time localized player warning.</item>
///   <item><b>Explicit Queen animation inheritance:</b> <see cref="EditLateData"/> propagates <c>animation files</c>
///   added onto vanilla <c>57335-Newwworld.mod</c> (and real <c>QueenRetexture</c> donors) by
///   <c>Animation - Collection Pack.mod</c> or any standalone animation mod onto Playable Hivers' three explicit
///   Queens (<c>33</c>, <c>37</c>, <c>41-PlayableHivers.mod</c>).</item>
/// </list>
/// </summary>
static class AnimationCollectionPackCompat
{
    public const string ModFileName = "Animation - Collection Pack.mod";
    public const string JuryriggedModFileName = JuryriggedAllRacesPlayableCompat.ModFileName;

    public const string LoadOrderWarningMessage =
        "Load order warning: Animation - Collection Pack.mod is loaded after Hiver race/equipment mods. Move it above race and armor mods.";

    static readonly HashSet<string> s_stubPackModFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ModFileName,
        JuryriggedModFileName,
    };

    static readonly HashSet<string> s_baseFiles = new(LoadOrder.BaseFiles, StringComparer.OrdinalIgnoreCase);

    static readonly HashSet<string> s_monitoredHiverMods = BuildMonitoredHiverMods();

    static readonly FcsRecordType[] s_loadOrderAuditTypes =
    [
        FcsRecordType.Race,
        FcsRecordType.Armour,
        FcsRecordType.LimbReplacement,
        FcsRecordType.Item,
        FcsRecordType.Container,
    ];

    static readonly string[] s_explicitQueenIds =
    [
        HiverRaceRegistry.WesternQueenId,
        HiverRaceRegistry.SouthernQueenId,
        HiverRaceRegistry.DeadhiveQueenId,
    ];

    static HashSet<string> BuildMonitoredHiverMods()
    {
        var mods = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            HivesExpanded.ModFileName,
            HivesExpanded.UniversalWastelandExpansionModFileName,
            QueenRetexture.ModFileName,
            JustAHiverModCompat.ModFileName,
            PraetorianFixCompat.ModFileName,
            UltimateHiveModCompat.ModFileName,
            "Hive Prosthetics.mod",
            "Hiver Shell Experiment.mod",
            "Ashen_Hive.mod",
            "Visceral_hive.mod",
        };

        foreach (var spec in HiveLineageRegistry.ExternalSpecs)
        {
            if (!string.IsNullOrEmpty(spec.PrimaryModFile))
                mods.Add(spec.PrimaryModFile);
            if (!string.IsNullOrEmpty(spec.QueenPatchModFile))
                mods.Add(spec.QueenPatchModFile);
            if (!string.IsNullOrEmpty(spec.PraetorianPatchModFile))
                mods.Add(spec.PraetorianPatchModFile);
        }

        return mods;
    }

    /// <summary>Returns whether <c>Animation - Collection Pack.mod</c> is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasModHeaderOrFallback(data, ModFileName, static _ => false);

    /// <summary>Returns whether <paramref name="modFile"/> is a known stub-declaring mega-pack or unlocker file.</summary>
    public static bool IsStubPackModFile(string? modFile) =>
        !string.IsNullOrEmpty(modFile) && s_stubPackModFiles.Contains(modFile);

    /// <summary>
    /// Returns whether <paramref name="record"/> exists solely because a stub-declaring pack
    /// (<c>Animation - Collection Pack.mod</c> and/or <c>Juryrigged - All Races Playable.mod</c>)
    /// pre-declared or patched it without any real owning mod present in the load order.
    /// </summary>
    public static bool IsPhantomStub(GameRecord? record)
    {
        if (record is null || !IsStubPackModFile(record.DefinedBy))
            return false;

        foreach (string modifier in record.ModifiedBy)
        {
            if (!IsStubPackModFile(modifier))
                return false;
        }

        return true;
    }

    /// <summary>Returns whether <paramref name="record"/> is non-null and backed by at least one real (non-stub-pack) mod.</summary>
    public static bool IsRealRecord(GameRecord? record) => record is not null && !IsPhantomStub(record);

    /// <summary>
    /// Resolves the true owning mod filename for <paramref name="record"/>, looking past leading stub packs
    /// (<c>Animation - Collection Pack.mod</c> / <c>Juryrigged - All Races Playable.mod</c>) when they pre-declared
    /// the record before the real race/equipment mod loaded.
    /// </summary>
    public static string ResolveRealSourceModFile(GameRecord record, string fallbackModFile)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (!string.IsNullOrEmpty(record.DefinedBy) && !IsStubPackModFile(record.DefinedBy))
            return record.DefinedBy;

        foreach (string modifier in record.ModifiedBy)
        {
            if (!string.IsNullOrEmpty(modifier) && !IsStubPackModFile(modifier))
                return modifier;
        }

        return fallbackModFile;
    }

    /// <summary>
    /// Data-phase pass (<c>EditData</c>): logs detection of <c>Animation - Collection Pack.mod</c> and checks
    /// whether it was loaded below any supported Hiver race/equipment mod (which causes its <c>Flags = 0xC040</c> /
    /// <c>0xBD00</c> stubs to overwrite that mod's meshes, textures, and stats).
    /// </summary>
    public static int EditData(CompatEditSession session)
    {
        if (!IsPresent(session.Data))
            return 0;

        session.Lineages.HasAnimationCollectionPack = true;

        var clobberedMods = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var recordType in s_loadOrderAuditTypes)
        {
            foreach (var record in session.Data.OfType(recordType))
            {
                if (string.IsNullOrEmpty(record.DefinedBy)
                    || s_baseFiles.Contains(record.DefinedBy)
                    || IsStubPackModFile(record.DefinedBy)
                    || !s_monitoredHiverMods.Contains(record.DefinedBy))
                {
                    continue;
                }

                if (record.ModifiedBy.Any(static m => string.Equals(m, ModFileName, StringComparison.OrdinalIgnoreCase)))
                    clobberedMods.Add(record.DefinedBy);
            }
        }

        if (clobberedMods.Count > 0)
        {
            string orderedList = string.Join(", ", clobberedMods.OrderBy(static name => name, StringComparer.Ordinal));
            session.LogError(FormattableString.Invariant(
                $"LOAD ORDER WARNING: {ModFileName} (Workshop 3066628535) is loaded AFTER [{orderedList}], so its stub records overwrite those mods' meshes, textures, stats, and armors. Move {ModFileName} near the top of mods.cfg (above race, armor, and overhaul mods)."));
            session.Lineages.AddIncompatibleWarning(LoadOrderWarningMessage);
            return clobberedMods.Count;
        }

        session.Log(
            "compat AnimationCollectionPack: detected (3066628535) — phantom stubs isolated, real mod provenance preserved, and Queen animations will inherit from vanilla Hive Queen");
        return 0;
    }

    /// <summary>
    /// Late data-phase pass (<c>EditLateData</c>): propagates <c>animation files</c> references from vanilla
    /// <c>57335-Newwworld.mod</c> onto Playable Hivers' three explicit playable Queens (<c>33</c>, <c>37</c>,
    /// <c>41-PlayableHivers.mod</c>), plus any additional <c>animation files</c> from real <c>QueenRetexture</c>
    /// donors onto Southern (<c>37</c>) and Deadhive (<c>41</c>) Queens. Runs unconditionally so both
    /// <c>Animation - Collection Pack.mod</c> and standalone animation mods work on explicit Queens in any order.
    /// </summary>
    public static int EditLateData(CompatEditSession session)
    {
        int appended = 0;

        bool skipUweLeisureAnim = UniversalWastelandExpansionCompat.IsPresent(session.Data)
            && !session.UserSettings.ReadBoolOrDefault(
                nameof(HiveSettings.UseUweHiverCosmeticsAndAi),
                defaultValue: true);

        if (session.Data.Find(HiverRaceRegistry.VanillaHiveQueenId) is { Type: FcsRecordType.Race } vanillaQueen)
        {
            var animRefs = vanillaQueen.GetReferences("animation files")
                .Where(r => !string.IsNullOrEmpty(r.TargetStringId)
                    && !(skipUweLeisureAnim
                        && string.Equals(r.TargetStringId, UniversalWastelandExpansionCompat.LeisureAnimationFileId, StringComparison.Ordinal)))
                .OrderBy(static r => r.TargetStringId, StringComparer.Ordinal)
                .ToList();

            foreach (string queenId in s_explicitQueenIds)
            {
                if (!session.HasRace(queenId))
                    continue;

                foreach (var animRef in animRefs)
                {
                    if (session.TryAppendReference(
                        queenId,
                        "animation files",
                        animRef.TargetStringId,
                        animRef.Values.Value0,
                        animRef.Values.Value1,
                        animRef.Values.Value2))
                    {
                        appended++;
                    }
                }
            }
        }

        if (QueenRetexture.IsPresent(session.Data))
        {
            appended += CopyDonorAnimations(session, HiverRaceRegistry.QueenRetextureSouthernQueenId, HiverRaceRegistry.SouthernQueenId, skipUweLeisureAnim);
            appended += CopyDonorAnimations(session, HiverRaceRegistry.QueenRetextureDeadhiveQueenId, HiverRaceRegistry.DeadhiveQueenId, skipUweLeisureAnim);
        }

        if (appended > 0)
        {
            session.Log(FormattableString.Invariant(
                $"compat QueenAnimations: propagated {appended} animation file reference(s) onto explicit Playable Hivers Queens"));
        }

        return appended;
    }

    static int CopyDonorAnimations(CompatEditSession session, string donorId, string targetQueenId, bool skipUweLeisureAnim)
    {
        if (!session.HasRace(targetQueenId)
            || session.Data.Find(donorId) is not { Type: FcsRecordType.Race } donor
            || !IsRealRecord(donor))
        {
            return 0;
        }

        int appended = 0;
        foreach (var animRef in donor.GetReferences("animation files")
                     .Where(r => !string.IsNullOrEmpty(r.TargetStringId)
                         && !(skipUweLeisureAnim
                             && string.Equals(r.TargetStringId, UniversalWastelandExpansionCompat.LeisureAnimationFileId, StringComparison.Ordinal)))
                     .OrderBy(static r => r.TargetStringId, StringComparer.Ordinal))
        {
            if (session.TryAppendReference(
                targetQueenId,
                "animation files",
                animRef.TargetStringId,
                animRef.Values.Value0,
                animRef.Values.Value1,
                animRef.Values.Value2))
            {
                appended++;
            }
        }

        return appended;
    }
}
