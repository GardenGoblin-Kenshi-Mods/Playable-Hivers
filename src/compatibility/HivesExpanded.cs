using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.World;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Hives Expanded</c> (<c>Hiver_Expansion.mod</c>, Workshop <c>1688546539</c>)
/// and <c>Universal Wasteland Expansion</c> (<c>Universal Wasteland Expansion.mod</c>, Workshop <c>2142406806</c>,
/// which bundles the same Hives Expanded Praetorian records and editor XML assets).
/// Header-gated on <c>Hiver_Expansion.mod</c> or <c>Universal Wasteland Expansion.mod</c> (preventing false
/// positives from <c>Pearl Hive.mod</c>'s embedded records). Clones the three giant Praetorian castes
/// (<c>1535109</c>, <c>1535117</c>, <c>1535116</c>) into distinct runtime Playable Hivers races
/// (<c>68</c>–<c>70-PlayableHivers.mod</c>) and birth-spawn characters (<c>71</c>–<c>73-PlayableHivers.mod</c>),
/// preserving unique stats, meshes, editor limits, and equipment-slot restrictions while keeping original NPC
/// records untouched.
/// </summary>
static class HivesExpanded
{
    public const string ModFileName = "Hiver_Expansion.mod";
    public const string UniversalWastelandExpansionModFileName = "Universal Wasteland Expansion.mod";
    public const string WesternPraetorianSpawnCharId = "71-PlayableHivers.mod";
    public const string SouthernPraetorianSpawnCharId = "72-PlayableHivers.mod";
    public const string DeadhivePraetorianSpawnCharId = "73-PlayableHivers.mod";

    static readonly string[] PrimaryProviderModFiles =
    [
        ModFileName,
        UniversalWastelandExpansionModFileName,
    ];

    const string WesternHiveGroupId = "42901-rebirth.mod";
    const string SouthernHiveGroupId = "1533856-rebirth.mod";
    const string DeadhiveGroupId = "44-PlayableHivers.mod";

    const string ExiledQueenStartId = "15-PlayableHivers.mod";
    const string ExiledTroupeStartId = "49-PlayableHivers.mod";
    const string DeadhiveQueenStartId = "67-PlayableHivers.mod";
    const string FogPrinceStartId = "81-PlayableHivers.mod";
    const string TheHiveExileStartId = "1533657-rebirth.mod";

    const string HiverDialoguePackageId = "18104-Dialogue.mod";
    const string FogmanDialoguePackageId = "42043-rebirth.mod";
    const string HiverPersonalityId = "48770-Dialogue.mod";

    // hivelife.mod (2041421799) hijacks vanilla Western Soldier head 18920-small_changes_otto.mod
    // for Ashland Hive's pale red-eyed head (albinoheavyfixed.dds) and redirects vanilla Western Soldier
    // onto 5007397/5007398-hivelife.mod, leaving Hives Expanded's Western Praetorian pointing at 18920.
    const string VanillaWesternSoldierHeadId = "18920-small_changes_otto.mod";
    const string HiveLifeRestoredWesternHeadMaleId = "5007397-hivelife.mod";
    const string HiveLifeRestoredWesternHeadFemaleId = "5007398-hivelife.mod";
    const string HiveLifeHijackedTextureMarker = "albinoheavyfixed.dds";

    readonly record struct PraetorianSpec(
        HiveId Hive,
        string SourceRaceId,
        string PlayableRaceId,
        string SpawnCharacterId,
        string DisplayName,
        string RaceGroupId,
        bool IncludeInDeadhiveStart);

    static readonly PraetorianSpec[] Specs =
    [
        new(
            HiveId.Western,
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.WesternPraetorianId,
            WesternPraetorianSpawnCharId,
            "Hive Praetorian",
            WesternHiveGroupId,
            IncludeInDeadhiveStart: false),
        new(
            HiveId.Southern,
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            SouthernPraetorianSpawnCharId,
            "Southern Hive Praetorian",
            SouthernHiveGroupId,
            IncludeInDeadhiveStart: false),
        new(
            HiveId.Deadhive,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId,
            DeadhivePraetorianSpawnCharId,
            "Deadhive Praetorian",
            DeadhiveGroupId,
            IncludeInDeadhiveStart: true),
    ];

    static readonly string[] AllHiveExileStartIds =
    [
        ExiledQueenStartId,
        ExiledTroupeStartId,
        TheHiveExileStartId,
    ];

    /// <summary>
    /// Returns whether <c>Hiver_Expansion.mod</c> or <c>Universal Wasteland Expansion.mod</c> is actually loaded
    /// in <paramref name="data"/>. Gates on <see cref="GameDatabase.Headers"/> (with headerless fallback for
    /// synthetic unit tests) so mods like <c>Pearl Hive.mod</c> that embed copied Hives Expanded records do not
    /// trigger false positives.
    /// </summary>
    public static bool IsPresent(GameDatabase data)
    {
        if (CompatEditSession.HasAnyModHeaderOrFallback(
            data,
            PrimaryProviderModFiles,
            static db => Specs.Any(spec => db.Find(spec.SourceRaceId) is { Type: FcsRecordType.Race } race && CompatEditSession.IsRealRecord(race))))
        {
            return true;
        }

        // Standalone Ultimate Hive Mod.mod ships complete playable 1535109/1535117/1535116 records and
        // editor_data_stick_praetorian.xml without requiring Hiver_Expansion.mod; verify at least one
        // valid Praetorian record (mesh + editor limits) is present so partial test stubs do not false-trigger.
        return CompatEditSession.HasModHeaderOrFallback(data, UltimateHiveModCompat.ModFileName, static _ => false)
            && Specs.Any(spec =>
                data.Find(spec.SourceRaceId) is { Type: FcsRecordType.Race } race
                && CompatEditSession.IsRealRecord(race)
                && IsValidPraetorianSource(race, out _));
    }

    /// <summary>
    /// Data-phase: validates and clones each present <c>Hiver_Expansion.mod</c> Praetorian race from the
    /// merged database onto Playable Hivers' runtime Praetorian IDs (<c>68</c>–<c>70</c>), creates runtime
    /// birth-spawn characters (<c>71</c>–<c>73</c>), places them into Western/Southern/Deadhive groups, and
    /// appends them to Hive exile starts' <c>force race</c> lists. Never mutates external NPC records.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? allowRawMeatDietOverride = null)
    {
        _ = allowRawMeatDietOverride;
        if (!IsPresent(session.Data))
            return 0;

        int updated = 0;
        foreach (var spec in Specs)
        {
            if (session.Data.Find(spec.SourceRaceId) is not { Type: FcsRecordType.Race } source
                || !CompatEditSession.IsRealRecord(source))
            {
                continue;
            }

            if (!IsValidPraetorianSource(source, out string reason))
            {
                session.LogError($"compat HivesExpanded: skipping {spec.SourceRaceId} ({source.Name}) — {reason}");
                continue;
            }

            // Modify the Hives Expanded Praetorian race record directly in-place (zero cloned race IDs).
            var edit = session.GetOrEdit(spec.SourceRaceId);
            string trimmedName = source.Name.Trim();
            if (!string.Equals(trimmedName, source.Name, StringComparison.Ordinal))
            {
                edit.Name = trimmedName;
                edit.Flags |= 2;
            }

            edit.Bools["playable"] = true;
            edit.Bools["no hats"] = true;
            if (spec.Hive == HiveId.Western)
                RepairHiveLifeHijackedWesternHead(session, source, edit);
            CompatRaceMechanics.AppendWeatherImmunity(session, spec.SourceRaceId, WeatherAffecting.Acid);

            if (session.Data.Find(spec.SpawnCharacterId) is null)
            {
                var spawnChar = session.AddRecord(spec.SpawnCharacterId, FcsRecordType.Character, spec.DisplayName);
                PopulateBirthCharacter(spawnChar, spec.SourceRaceId, spec.Hive == HiveId.Deadhive);
            }

            session.TryAppendReference(spec.RaceGroupId, "races", spec.SourceRaceId);

            foreach (string startId in AllHiveExileStartIds)
                session.TryAppendReference(startId, "force race", spec.SourceRaceId);

            if (spec.IncludeInDeadhiveStart)
            {
                session.TryAppendReference(DeadhiveQueenStartId, "force race", spec.SourceRaceId);
                session.TryAppendReference(FogPrinceStartId, "force race", spec.SourceRaceId);
            }

            session.Lineages.RegisterBuiltInPraetorian(spec.Hive, spec.SourceRaceId, spec.SourceRaceId);
            updated++;
        }

        session.Log(FormattableString.Invariant(
            $"compat HivesExpanded: configured {updated} playable Praetorian caste(s) directly in-place"));
        return updated;
    }

    /// <summary>
    /// Registers <c>Hiver_Expansion</c>'s NPC Deadhive Praetorian (<c>1535116</c>) and Playable Hivers'
    /// cloned playable Deadhive Praetorian (<c>70</c>) with <see cref="FogmenRaces"/> when both exist.
    /// </summary>
    public static bool RegisterDeadhivePraetorian(GameDatabase data, string ownerModId)
    {
        bool hasNpc = data.Find(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId) is { Type: FcsRecordType.Race };
        bool hasPlayable = data.Find(HiverRaceRegistry.DeadhivePraetorianId) is { Type: FcsRecordType.Race };
        if (!hasNpc || !hasPlayable)
            return false;

        FogmenRaces.RegisterNpcFogmanRace(
            ownerModId,
            HiverRaceRegistry.HivesExpandedDeadhivePraetorianId,
            HiverRaceRegistry.DeadhivePraetorianId);
        FogmenRaces.RegisterPlayableFogmanRace(
            ownerModId,
            HiverRaceRegistry.DeadhivePraetorianId,
            isLeaderCaste: false);
        return true;
    }

    static void RepairHiveLifeHijackedWesternHead(CompatEditSession session, GameRecord source, FcsRecord edit)
    {
        if (session.Data.Find(VanillaWesternSoldierHeadId) is not { } vanillaHead
            || !vanillaHead.GetPath("texture map").Contains(HiveLifeHijackedTextureMarker, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (session.Data.Find(HiveLifeRestoredWesternHeadMaleId) is null)
            return;

        string femaleReplacement = session.Data.Find(HiveLifeRestoredWesternHeadFemaleId) is not null
            ? HiveLifeRestoredWesternHeadFemaleId
            : HiveLifeRestoredWesternHeadMaleId;

        bool swappedMale = ReplaceHeadReference(source, edit, "heads male", VanillaWesternSoldierHeadId, HiveLifeRestoredWesternHeadMaleId);
        bool swappedFemale = ReplaceHeadReference(source, edit, "heads female", VanillaWesternSoldierHeadId, femaleReplacement);
        if (swappedMale || swappedFemale)
        {
            session.Log(
                "compat HivesExpanded: repaired Western Praetorian head (swapped hivelife.mod hijacked 18920-small_changes_otto.mod -> 5007397-hivelife.mod)");
        }
    }

    static bool ReplaceHeadReference(GameRecord source, FcsRecord edit, string category, string oldId, string newId)
    {
        GameReference? match = null;
        foreach (var entry in source.GetReferences(category))
        {
            if (string.Equals(entry.TargetStringId, oldId, StringComparison.Ordinal))
            {
                match = entry;
                break;
            }
        }

        if (match is not { } matchedReference)
            return false;

        if (!edit.References.TryGetValue(category, out var list))
        {
            list = [];
            edit.References[category] = list;
        }

        list.RemoveAll(entry => string.Equals(entry.TargetStringId, oldId, StringComparison.Ordinal));
        list.Add(FcsReference.Removed(oldId));
        if (!list.Any(entry => string.Equals(entry.TargetStringId, newId, StringComparison.Ordinal) && !entry.IsRemoved))
            list.Add(new FcsReference(newId, matchedReference.Values.Value0, matchedReference.Values.Value1, matchedReference.Values.Value2));

        return true;
    }

    static bool IsValidPraetorianSource(GameRecord source, out string reason)
    {
        if (source.GetPath("male mesh").Length == 0)
        {
            reason = "missing male mesh path";
            return false;
        }

        if (source.GetPath("editor limits").Length == 0)
        {
            reason = "missing editor limits path";
            return false;
        }

        reason = "";
        return true;
    }

    static void PopulateBirthCharacter(FcsRecord record, string raceId, bool isDeadhive)
    {
        record.Bools["assigns bounties"] = false;
        record.Bools["dumb"] = false;
        record.Bools["is trader"] = false;
        record.Bools["named"] = false;
        record.Bools["shaved"] = false;
        record.Bools["unique"] = false;
        record.Bools["wears uniform"] = false;
        record.Floats["faction importance"] = 0.05f;
        record.Floats["money item prob"] = 0f;
        record.Ints["NPC class"] = 4;
        record.References["dialogue package"] = [new FcsReference(isDeadhive ? FogmanDialoguePackageId : HiverDialoguePackageId, 0, 0, 0)];
        record.References["personality"] = [new FcsReference(HiverPersonalityId, 0, 0, 0)];
        record.References["race"] = [new FcsReference(raceId, 100, 0, 0)];
    }
}
