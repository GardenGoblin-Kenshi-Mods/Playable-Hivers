using System.Text;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Save;
using Meitou.Simulation;
using Meitou.Simulation.Population;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Stage 1 (pre-spawn) migration step executed during <c>SavedCharacters.Read</c> before
/// <c>IModSaveData.Read</c> has run. Must be strictly stateless and idempotent (fingerprint-driven
/// on retired/missing record IDs) so it works identically on initial save load and lazy mid-campaign
/// <c>PopulationRoaming</c> platoon streaming.
/// </summary>
public sealed record SaveCharacterMigrationStep(
    int TargetSchemaVersion,
    string FromVersionLabel,
    string ToVersionLabel,
    string Description,
    Func<SaveCharacter, GameDatabase, Action<string>?, bool> Migrate);

/// <summary>
/// Stage 2 (post-load) migration step executed during <see cref="IWorldReady.Ready"/> after
/// <see cref="Meitou.Modding.IModSaveData.Read"/> has restored the save's <c>PHM1</c> schema checkpoint. Runs
/// strictly when <c>loadedSchemaVersion &lt; TargetSchemaVersion</c>, assuming full interoperability
/// across all non-breaking mod versions sharing a schema checkpoint.
/// </summary>
public sealed record SaveWorldMigrationStep(
    int TargetSchemaVersion,
    string FromVersionLabel,
    string ToVersionLabel,
    string Description,
    Func<World, PopulationData, Action<string>?, int> Migrate);

/// <summary>Result of executing Stage 2 world-level sparse version-jump migrations.</summary>
public readonly record struct SaveWorldMigrationResult(
    int NextSchemaVersion,
    int AffectedCount,
    IReadOnlyList<string> AppliedJumps);

/// <summary>
/// Two-stage sparse explicit version-jump save migration pipeline matching Meitou's load lifecycle
/// (<c>SavedCharacters.Read</c> -&gt; <c>IModSaveData.Read</c> -&gt; <c>IWorldReady.Ready</c>):
/// <list type="bullet">
///   <item><b>Assumed interoperability between checkpoints:</b> Non-breaking releases keep
///   <see cref="CurrentSchemaVersion"/> unchanged and execute zero migration steps.</item>
///   <item><b>Explicit version jumps only when needed:</b> Breaking schema or record-ID changes append
///   a single step with a higher <c>TargetSchemaVersion</c> and bump <see cref="CurrentSchemaVersion"/>;
///   older saves chain only the jumps above their recorded checkpoint in ascending order.</item>
/// </list>
/// </summary>
internal static class SaveMigrationPipeline
{
    /// <summary>
    /// Current Playable Hivers save migration schema checkpoint:
    /// <list type="bullet">
    ///   <item><c>0</c>: pre-header saves (<c>v0.1.0</c>–<c>v0.1.1</c>) using cloned race IDs <c>34</c>–<c>40</c>, <c>68</c>–<c>70</c>, <c>100</c>–<c>224</c>.</item>
    ///   <item><c>1</c>: <c>v0.2.0+</c> direct base races &amp; direct external/Praetorian races.</item>
    /// </list>
    /// </summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>4-byte framing magic (<c>"PHM1"</c>) stored in <see cref="HiverCompatNormalizationSystem"/>'s <see cref="Meitou.Modding.IModSaveData"/> payload.</summary>
    public const uint SaveMagic = 0x50484D31;

    /// <summary>Binary payload format version for <c>PHM1</c>.</summary>
    public const int SaveFormatVersion = 1;

    static readonly SaveCharacterMigrationStep[] s_builtInCharacterSteps =
    [
        new(
            TargetSchemaVersion: 1,
            FromVersionLabel: "0.1.x",
            ToVersionLabel: "0.2.0",
            Description: "Migrate retired v0.1.x cloned Southern, Deadhive, Praetorian, and external Hiver race IDs onto direct base/source races",
            Migrate: MigrateLegacyClonedRaceId),
    ];

    static readonly SaveWorldMigrationStep[] s_builtInWorldSteps = [];

    /// <summary>Registered Stage 1 stateless character-load migration steps.</summary>
    public static IReadOnlyList<SaveCharacterMigrationStep> CharacterSteps => s_builtInCharacterSteps;

    /// <summary>Registered Stage 2 version-gated world-ready migration steps.</summary>
    public static IReadOnlyList<SaveWorldMigrationStep> WorldSteps => s_builtInWorldSteps;

    /// <summary>
    /// Runs all Stage 1 stateless pre-spawn character migration steps against <paramref name="savedCharacter"/>.
    /// Returns <c>true</c> if any explicit version-jump migration rewrote the character cleanly.
    /// </summary>
    public static bool TryMigrateSavedCharacter(
        SaveCharacter savedCharacter,
        GameDatabase database,
        Action<string>? log = null,
        IReadOnlyList<SaveCharacterMigrationStep>? steps = null)
    {
        var activeSteps = steps ?? s_builtInCharacterSteps;
        bool migrated = false;
        foreach (var step in activeSteps.OrderBy(static s => s.TargetSchemaVersion))
        {
            if (step.Migrate(savedCharacter, database, log))
                migrated = true;
        }

        return migrated;
    }

    /// <summary>
    /// Executes only Stage 2 world-level sparse version jumps whose <see cref="SaveWorldMigrationStep.TargetSchemaVersion"/>
    /// exceeds <paramref name="loadedSchemaVersion"/> in deterministic ascending order. Versions already at or above
    /// every registered jump execute zero steps (assumed interoperability).
    /// </summary>
    public static SaveWorldMigrationResult RunWorldMigrations(
        int loadedSchemaVersion,
        World world,
        PopulationData data,
        Action<string>? log = null,
        IReadOnlyList<SaveWorldMigrationStep>? steps = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);

        var activeSteps = steps ?? s_builtInWorldSteps;
        int effectiveVersion = Math.Max(0, loadedSchemaVersion);
        int affected = 0;
        List<string>? appliedJumps = null;

        foreach (var step in activeSteps.OrderBy(static s => s.TargetSchemaVersion))
        {
            if (step.TargetSchemaVersion <= effectiveVersion)
                continue;

            int changed = step.Migrate(world, data, log);
            affected += Math.Max(0, changed);
            string jumpLabel = FormattableString.Invariant($"{step.FromVersionLabel}->{step.ToVersionLabel}");
            appliedJumps ??= [];
            appliedJumps.Add(jumpLabel);
            effectiveVersion = step.TargetSchemaVersion;
            log?.Invoke(FormattableString.Invariant(
                $"save migration [{jumpLabel}]: {step.Description} ({changed} updated)"));
        }

        int finalVersion = Math.Max(effectiveVersion, CurrentSchemaVersion);
        return new SaveWorldMigrationResult(
            NextSchemaVersion: finalVersion,
            AffectedCount: affected,
            AppliedJumps: appliedJumps ?? (IReadOnlyList<string>)[]);
    }

    /// <summary>Serializes <paramref name="schemaVersion"/> into <paramref name="output"/> with <c>PHM1</c> framing.</summary>
    public static void WriteSchemaCheckpoint(Stream output, int schemaVersion)
    {
        ArgumentNullException.ThrowIfNull(output);
        using var writer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveMagic);
        writer.Write(SaveFormatVersion);
        writer.Write(Math.Max(0, schemaVersion));
    }

    /// <summary>
    /// Reads the persisted <c>PHM1</c> schema checkpoint from <paramref name="input"/>.
    /// Returns <c>0</c> (pre-header legacy save) if the stream is empty, truncated, or unrecognized.
    /// </summary>
    public static int ReadSchemaCheckpoint(Stream input)
    {
        if (input is null || !input.CanRead)
            return 0;

        try
        {
            using var reader = new BinaryReader(input, Encoding.UTF8, leaveOpen: true);
            if (input.CanSeek && input.Length - input.Position < sizeof(uint) + sizeof(int) + sizeof(int))
                return 0;

            uint magic = reader.ReadUInt32();
            if (magic != SaveMagic)
                return 0;

            int formatVersion = reader.ReadInt32();
            if (formatVersion < 1 || formatVersion > SaveFormatVersion)
                return 0;

            int schemaVersion = reader.ReadInt32();
            return schemaVersion >= 0 ? schemaVersion : 0;
        }
        catch (EndOfStreamException)
        {
            return 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    static bool MigrateLegacyClonedRaceId(SaveCharacter savedCharacter, GameDatabase database, Action<string>? log)
    {
        if (savedCharacter.Appearance is not { } appearance
            || !appearance.References.TryGetValue("race", out var raceRefs)
            || raceRefs.Count == 0)
        {
            return false;
        }

        string savedRaceId = raceRefs[0].TargetStringId;
        if (string.IsNullOrEmpty(savedRaceId)
            || !savedRaceId.EndsWith("-PlayableHivers.mod", StringComparison.Ordinal)
            || SavedHiverRecoveryRuntime.IsValidSurvivingRace(database, savedRaceId))
        {
            return false;
        }

        if (!HiveLineageRegistry.TryResolveDynamicRaceRecovery(
                savedRaceId,
                out _,
                out string[] preferredSourceIds,
                out _))
        {
            return false;
        }

        var lineages = HiveLineageRegistry.ForDatabase(database);
        foreach (string sourceId in preferredSourceIds)
        {
            if (!SavedHiverRecoveryRuntime.IsValidSurvivingRace(database, sourceId))
                continue;

            if (!lineages.TryGetPlayableHive(sourceId, out var migratedHive)
                || !lineages.IsHiveEnabled(migratedHive))
            {
                continue;
            }

            raceRefs[0] = new FcsReference(
                sourceId,
                raceRefs[0].Value0,
                raceRefs[0].Value1,
                raceRefs[0].Value2);
            log?.Invoke(FormattableString.Invariant(
                $"save migration [0.1.x->0.2.0]: migrated legacy character '{savedCharacter.Name}' race '{savedRaceId}' -> '{sourceId}' with stats/medical/prosthetics/inventory intact"));
            return true;
        }

        return false;
    }
}
