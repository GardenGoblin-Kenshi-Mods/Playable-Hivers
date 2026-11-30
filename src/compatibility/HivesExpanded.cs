using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Hives Expanded</c> (<c>Hiver_Expansion.mod</c>, Workshop <c>1688546539</c>).
/// Clones its three genuinely new giant Praetorian castes (<c>1535109</c>, <c>1535117</c>, <c>1535116</c>)
/// into distinct runtime Playable Hivers races (<c>68</c>–<c>70-PlayableHivers.mod</c>) and birth-spawn
/// characters (<c>71</c>–<c>73-PlayableHivers.mod</c>), preserving all unique Praetorian stats, meshes,
/// editor limits, and equipment-slot restrictions while keeping original NPC records untouched.
/// </summary>
static class HivesExpanded
{
    public const string WesternPraetorianSpawnCharId = "71-PlayableHivers.mod";
    public const string SouthernPraetorianSpawnCharId = "72-PlayableHivers.mod";
    public const string DeadhivePraetorianSpawnCharId = "73-PlayableHivers.mod";

    const string WesternHiveGroupId = "42901-rebirth.mod";
    const string SouthernHiveGroupId = "1533856-rebirth.mod";
    const string DeadhiveGroupId = "44-PlayableHivers.mod";

    const string ExiledQueenStartId = "15-PlayableHivers.mod";
    const string ExiledTroupeStartId = "49-PlayableHivers.mod";
    const string DeadhiveQueenStartId = "67-PlayableHivers.mod";
    const string TheHiveExileStartId = "1533657-rebirth.mod";

    const string RawMeatId = "42243-rebirth.mod";
    const string FoulRawMeatId = "50567-rebirth.mod";
    const string HiverDialoguePackageId = "18104-Dialogue.mod";
    const string HiverPersonalityId = "48770-Dialogue.mod";

    readonly record struct PraetorianSpec(
        string SourceRaceId,
        string PlayableRaceId,
        string SpawnCharacterId,
        string DisplayName,
        string RaceGroupId,
        bool IncludeInDeadhiveStart);

    static readonly PraetorianSpec[] Specs =
    [
        new(
            HiverRaceRegistry.HivesExpandedWesternPraetorianId,
            HiverRaceRegistry.WesternPraetorianId,
            WesternPraetorianSpawnCharId,
            "Hive Praetorian",
            WesternHiveGroupId,
            IncludeInDeadhiveStart: false),
        new(
            HiverRaceRegistry.HivesExpandedSouthernPraetorianId,
            HiverRaceRegistry.SouthernPraetorianId,
            SouthernPraetorianSpawnCharId,
            "Southern Hive Praetorian",
            SouthernHiveGroupId,
            IncludeInDeadhiveStart: false),
        new(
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

    /// <summary>Returns whether any <c>Hiver_Expansion.mod</c> Praetorian race is loaded in <paramref name="data"/>.</summary>
    public static bool IsPresent(GameDatabase data) =>
        Specs.Any(spec => data.Find(spec.SourceRaceId) is { Type: FcsRecordType.Race });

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

        bool allowRawMeatDiet = allowRawMeatDietOverride ?? UserSettingsFile.ReadBoolOrDefault(
            session.ModId,
            nameof(HiveSettings.PlayableHiversRawMeatDiet),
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

                if (allowRawMeatDiet)
                {
                    HiverRaceData.EnsureSpecialFood(clone, FoulRawMeatId);
                    HiverRaceData.EnsureSpecialFood(clone, RawMeatId);
                }
                else
                {
                    HiverRaceData.RemoveSpecialFood(clone, FoulRawMeatId);
                    HiverRaceData.RemoveSpecialFood(clone, RawMeatId);
                }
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
