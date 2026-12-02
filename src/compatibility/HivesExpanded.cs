using Meitou.Data;
using Meitou.Data.Fcs;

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

    static readonly string[] ProviderModFiles =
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
    const string TheHiveExileStartId = "1533657-rebirth.mod";

    const string HiverDialoguePackageId = "18104-Dialogue.mod";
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
    public static bool IsPresent(GameDatabase data) =>
        CompatEditSession.HasAnyModHeaderOrFallback(
            data,
            ProviderModFiles,
            static db => Specs.Any(spec => db.Find(spec.SourceRaceId) is { Type: FcsRecordType.Race }));

    /// <summary>
    /// Data-phase: validates and clones each present <c>Hiver_Expansion.mod</c> Praetorian race from the
    /// merged database onto Playable Hivers' runtime Praetorian IDs (<c>68</c>–<c>70</c>), creates runtime
    /// birth-spawn characters (<c>71</c>–<c>73</c>), places them into Western/Southern/Deadhive groups, and
    /// appends them to Hive exile starts' <c>force race</c> lists. Never mutates external NPC records.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? allowRawMeatDietOverride = null)
    {
        if (!IsPresent(session.Data))
            return 0;

        bool allowRawMeatDiet = allowRawMeatDietOverride ?? session.UserSettings.ReadBoolOrDefault(
            "PlayableHiversRawMeatDiet",
            defaultValue: true);

        int cloned = 0;
        foreach (var spec in Specs)
        {
            if (session.Data.Find(spec.SourceRaceId) is not { Type: FcsRecordType.Race } source)
                continue;

            if (!IsValidPraetorianSource(source, out string reason))
            {
                session.LogError($"compat HivesExpanded: skipping {spec.SourceRaceId} ({source.Name}) — {reason}");
                continue;
            }

            if (session.Data.Find(spec.PlayableRaceId) is null)
            {
                var clone = session.AddRecord(spec.PlayableRaceId, FcsRecordType.Race, spec.DisplayName);
                HiverRaceData.CopyFields(source, clone);
                clone.Bools["playable"] = true;
                clone.Bools["no hats"] = true;
                if (spec.Hive == HiveId.Western)
                    RepairHiveLifeHijackedWesternHead(session, clone);
                HiverRaceData.EnsureAcidWeatherImmunity(clone);
                HiverRaceData.ApplyRawMeatDiet(clone, allowRawMeatDiet);
            }

            if (session.Data.Find(spec.SpawnCharacterId) is null)
            {
                var spawnChar = session.AddRecord(spec.SpawnCharacterId, FcsRecordType.Character, spec.DisplayName);
                PopulateBirthCharacter(spawnChar, spec.PlayableRaceId);
            }

            session.TryAppendReference(spec.RaceGroupId, "races", spec.PlayableRaceId);

            foreach (string startId in AllHiveExileStartIds)
                session.TryAppendReference(startId, "force race", spec.PlayableRaceId);

            if (spec.IncludeInDeadhiveStart)
                session.TryAppendReference(DeadhiveQueenStartId, "force race", spec.PlayableRaceId);

            session.Lineages.RegisterBuiltInPraetorian(spec.Hive, spec.SourceRaceId, spec.PlayableRaceId);
            cloned++;
        }

        session.Log(FormattableString.Invariant(
            $"compat HivesExpanded: cloned {cloned} playable Praetorian caste(s) from merged source records (rawMeatDiet={allowRawMeatDiet}); NPC records preserved"));
        return cloned;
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

    static void RepairHiveLifeHijackedWesternHead(CompatEditSession session, FcsRecord clone)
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

        bool swappedMale = ReplaceHeadReference(clone, "heads male", VanillaWesternSoldierHeadId, HiveLifeRestoredWesternHeadMaleId);
        bool swappedFemale = ReplaceHeadReference(clone, "heads female", VanillaWesternSoldierHeadId, femaleReplacement);
        if (swappedMale || swappedFemale)
        {
            session.Log(
                "compat HivesExpanded: repaired Western Praetorian head (swapped hivelife.mod hijacked 18920-small_changes_otto.mod -> 5007397-hivelife.mod)");
        }
    }

    static bool ReplaceHeadReference(FcsRecord clone, string category, string oldId, string newId)
    {
        if (!clone.References.TryGetValue(category, out var list) || list.Count == 0)
            return false;

        bool replaced = false;
        for (int i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (!string.Equals(entry.TargetStringId, oldId, StringComparison.Ordinal))
                continue;

            list[i] = new FcsReference(newId, entry.Value0, entry.Value1, entry.Value2);
            replaced = true;
        }

        return replaced;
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

    static void PopulateBirthCharacter(FcsRecord record, string raceId)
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
        record.References["dialogue package"] = [new FcsReference(HiverDialoguePackageId, 0, 0, 0)];
        record.References["personality"] = [new FcsReference(HiverPersonalityId, 0, 0, 0)];
        record.References["race"] = [new FcsReference(raceId, 100, 0, 0)];
    }
}
