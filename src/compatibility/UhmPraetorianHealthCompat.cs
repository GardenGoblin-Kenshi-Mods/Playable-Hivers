using Meitou.Data.Fcs;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Compatibility adapter for <c>Ultimate Hive Mod</c> (<c>Ultimate Hive Mod.mod</c>, Workshop <c>3178825357</c>)
/// Praetorian hitpoint normalization. UHM rebalances only the 4 Praetorians it touches (Western, Southern,
/// Deadhive, Dark) down to ~half of <c>Hives Expanded</c>'s <c>600</c> Head HP while leaving companion Praetorian
/// patches untouched at <c>600</c>–<c>650</c>. When UHM is loaded:
/// <list type="bullet">
///   <item><b><see cref="HiveSettings.UseUhmPraetorianHealth"/> = On (default):</b> normalizes every registered playable Praetorian (<c>68</c>–<c>70</c>, <c>104</c>, <c>114</c>, <c>124</c>, <c>134</c>, <c>144</c>, <c>214</c>, <c>224</c>) onto UHM's ~half-HP scale (<c>300/250</c> standard, <c>250/200</c> Deadhive, <c>350/300</c> Dark) regardless of load order and without double-halving.</item>
///   <item><b><see cref="HiveSettings.UseUhmPraetorianHealth"/> = Off:</b> restores any UHM-nerfed playable Praetorian (&lt;400 Head HP) back onto full <c>Hives Expanded</c> / standalone HP (<c>600/400/350/200/350</c> standard, <c>400/300/250/150/250</c> Deadhive, <c>500/400/350/300/200</c> Dark) so all Praetorians stay consistent regardless of load order.</item>
/// </list>
/// Never mutates external NPC records; preserves every body part's hit-chance weight (<c>Value0</c>).
/// </summary>
static class UhmPraetorianHealthCompat
{
    const string HeadPartId = "32-gamedata.quack";
    const string ChestPartId = "101-gamedata.quack";
    const string StomachPartId = "100-gamedata.quack";
    const string LeftArmPartId = "28-gamedata.quack";
    const string RightArmPartId = "29-gamedata.quack";
    const string LeftLegPartId = "30-gamedata.quack";
    const string RightLegPartId = "31-gamedata.quack";

    const int UhmNerfedHeadThreshold = 400;
    const string UhmNorthernTitanId = "22-Ultimate Hive Mod.mod";

    readonly record struct AnatomyProfile(int Head, int Chest, int Stomach, int Arms, int Legs);

    static readonly AnatomyProfile UhmStandard = new(Head: 300, Chest: 250, Stomach: 250, Arms: 250, Legs: 250);
    static readonly AnatomyProfile UhmDeadhive = new(Head: 250, Chest: 200, Stomach: 200, Arms: 200, Legs: 200);
    static readonly AnatomyProfile UhmDark = new(Head: 350, Chest: 300, Stomach: 300, Arms: 300, Legs: 300);

    static readonly AnatomyProfile FullStandard = new(Head: 600, Chest: 400, Stomach: 350, Arms: 200, Legs: 350);
    static readonly AnatomyProfile FullUweSouthern = new(Head: 650, Chest: 450, Stomach: 400, Arms: 250, Legs: 400);
    static readonly AnatomyProfile FullDeadhive = new(Head: 400, Chest: 300, Stomach: 250, Arms: 150, Legs: 250);
    static readonly AnatomyProfile FullDark = new(Head: 500, Chest: 400, Stomach: 350, Arms: 300, Legs: 200);

    /// <summary>
    /// Data-phase (runs after <see cref="ExternalHiveCompat"/> and <see cref="HivesExpanded"/>):
    /// normalizes <c>combat anatomy</c> hitpoints across every registered playable Praetorian when
    /// <c>Ultimate Hive Mod.mod</c> is present in the load order.
    /// </summary>
    public static int EditData(CompatEditSession session, bool? useUhmHealthOverride = null)
    {
        if (!session.Lineages.HasUltimateHiveMod)
            return 0;

        bool useUhmHealth = useUhmHealthOverride ?? session.UserSettings.ReadBoolOrDefault(
            nameof(HiveSettings.UseUhmPraetorianHealth),
            defaultValue: true);

        bool useUweRebalance = UniversalWastelandExpansionCompat.IsPresent(session.Data)
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.UseUweHiveRebalance), defaultValue: true);

        int normalized = 0;
        foreach (string raceId in session.Lineages.GetAllPlayablePraetorianIds())
        {
            if (!session.HasRace(raceId))
                continue;

            // Preserve UHM's own Northern Hive Titan (22-Ultimate Hive Mod.mod, native flat 275 HP self-healing)
            // in both On and Off states so Playable Hivers never mutates UHM's authored Titan balance.
            if (string.Equals(raceId, UhmNorthernTitanId, StringComparison.Ordinal))
                continue;

            session.Lineages.TryGetPlayableHive(raceId, out var hive);

            if (!useUhmHealth)
            {
                int currentHead = ReadEffectiveHeadHp(session, raceId);
                if (currentHead <= 0 || currentHead >= UhmNerfedHeadThreshold)
                    continue;
            }

            var record = session.GetOrEdit(raceId);
            if (!CompatRaceMechanics.TryGetMutableAnatomy(session, raceId, record, out var anatomy) || anatomy.Count == 0)
                continue;

            var target = useUhmHealth
                ? hive switch
                {
                    HiveId.Deadhive => UhmDeadhive,
                    HiveId.Dark => UhmDark,
                    _ => UhmStandard,
                }
                : hive switch
                {
                    HiveId.Deadhive => FullDeadhive,
                    HiveId.Dark => FullDark,
                    HiveId.Southern when useUweRebalance && string.Equals(raceId, HiverRaceRegistry.SouthernPraetorianId, StringComparison.Ordinal) => FullUweSouthern,
                    _ => FullStandard,
                };
            if (ApplyAnatomy(anatomy, target))
                normalized++;
        }

        session.Log(FormattableString.Invariant(
            $"compat UhmPraetorianHealth: normalized {normalized} registered Praetorian race(s) (uhmHalfHp={useUhmHealth})"));
        return normalized;
    }

    static int ReadEffectiveHeadHp(CompatEditSession session, string raceId)
    {
        if (session.PendingEdits.TryGetValue(raceId, out var pending)
            && pending.References.TryGetValue("combat anatomy", out var pendingAnatomy))
        {
            return ReadHeadHp(pendingAnatomy);
        }

        if (session.Data.Find(raceId) is { Type: FcsRecordType.Race } existing)
        {
            foreach (var entry in existing.GetReferences("combat anatomy"))
            {
                if (string.Equals(entry.TargetStringId, HeadPartId, StringComparison.Ordinal))
                    return entry.Values.Value1;
            }
        }

        return 0;
    }

    static int ReadHeadHp(List<FcsReference> anatomy)
    {
        foreach (var entry in anatomy)
        {
            if (string.Equals(entry.TargetStringId, HeadPartId, StringComparison.Ordinal))
                return entry.Value1;
        }

        return -1;
    }

    static bool ApplyAnatomy(List<FcsReference> anatomy, AnatomyProfile target)
    {
        bool changed = false;
        for (int i = 0; i < anatomy.Count; i++)
        {
            var entry = anatomy[i];
            int? desired = entry.TargetStringId switch
            {
                HeadPartId => target.Head,
                ChestPartId => target.Chest,
                StomachPartId => target.Stomach,
                LeftArmPartId or RightArmPartId => target.Arms,
                LeftLegPartId or RightLegPartId => target.Legs,
                _ => null,
            };

            if (desired is null || entry.Value1 == desired.Value)
                continue;

            anatomy[i] = new FcsReference(entry.TargetStringId, entry.Value0, desired.Value, entry.Value2);
            changed = true;
        }

        return changed;
    }
}
