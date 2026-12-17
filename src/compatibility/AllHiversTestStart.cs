using System.Globalization;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

namespace PlayableHivers.Compatibility;

/// <summary>
/// Builds a dynamic all-in-one sanity-check <c>NEW_GAME_STARTOFF</c> (<c>240-PlayableHivers.mod</c>,
/// <c>"All Hivers (Test)"</c>) in <c>EditLateData</c> that spawns exact 1 character of every active
/// Playable Hivers race and sub-race currently loaded in <see cref="CompatEditSession.Lineages"/>,
/// neatly grouped into one player squad per Hive at The Hub (<c>200-gamedata.base</c>).
/// On new-game launch (<see cref="ApplyOnNewGame"/>), renames each squad to its Hive name (instead of
/// <c>Nameless_0</c>), keeps each character's exact race name (<c>named = false</c>, no randomized names),
/// and resets every member's body sliders and head to the race's neutral default look for side-by-side comparison.
/// Hidden from New Game unless <see cref="HiveSettings.EnableAllHiversTestStart"/> is On (live toggle)
/// or <c>MEITOU_PLAYABLE_HIVERS_DEBUG=1</c> is set.
/// </summary>
static class AllHiversTestStart
{
    public const string StartId = "240-PlayableHivers.mod";
    public const string StartName = "All Hivers (Test)";

    const string TheHubTownId = "200-gamedata.base";
    const string HiverDialoguePackageId = "18104-Dialogue.mod";
    const string FogmanDialoguePackageId = "42043-rebirth.mod";
    const string HiverPersonalityId = "48770-Dialogue.mod";
    const string RandomPersonalityId = "17196-Dialogue.mod";
    const string ModSuffix = "-PlayableHivers.mod";

    const int SquadIdBase = 241;
    const int CharacterIdBase = 260;

    /// <summary>
    /// Creates one non-randomized <c>CHARACTER</c> (<c>named = false</c>) per active playable Hiver race,
    /// groups them into one Hive-named <c>SQUAD_TEMPLATE</c> per active Hive (<c>dont multiply = true</c>),
    /// and adds the <c>240-PlayableHivers.mod</c> <c>NEW_GAME_STARTOFF</c>. Idempotent.
    /// </summary>
    public static int EditLateData(CompatEditSession session)
    {
        if (session.Data.Find(StartId) is not null)
            return 0;

        var activeByHive = new SortedDictionary<int, List<(HiveCaste Caste, string RaceId, string RaceName)>>();
        var allActiveRaceIds = new List<string>();

        foreach (string raceId in session.Lineages.GetAllActivePlayableRaceIds())
        {
            if (session.Data.Find(raceId) is not { Type: FcsRecordType.Race } race)
                continue;

            if (!session.Lineages.TryGetPlayableHive(raceId, out var hive))
                continue;

            if (!session.Lineages.TryGetPlayableCaste(raceId, out var caste))
                caste = HiveCaste.Worker;

            int key = (int)hive;
            if (!activeByHive.TryGetValue(key, out var list))
            {
                list = [];
                activeByHive[key] = list;
            }

            string displayName = string.IsNullOrWhiteSpace(race.Name) ? raceId : race.Name.Trim();
            list.Add((caste, raceId, displayName));
            allActiveRaceIds.Add(raceId);
        }

        if (activeByHive.Count == 0)
            return 0;

        var squadRefs = new List<FcsReference>(activeByHive.Count);
        var usedCharIds = new HashSet<string>(StringComparer.Ordinal);
        int totalMembers = 0;

        string? fixedPraetorianBodyPath = PraetorianFixCompat.IsPresent(session.Data)
            && session.UserSettings.ReadBoolOrDefault(nameof(HiveSettings.ApplyPraetorianFixBodyMorph), defaultValue: true)
            ? PraetorianFixCompat.ResolveFixedBodyPath(session.Data)
            : null;

        foreach (var (hiveKey, members) in activeByHive)
        {
            var hive = (HiveId)hiveKey;
            members.Sort(static (a, b) =>
            {
                int casteCmp = CasteOrder(a.Caste).CompareTo(CasteOrder(b.Caste));
                return casteCmp != 0 ? casteCmp : StringComparer.Ordinal.Compare(a.RaceId, b.RaceId);
            });

            var memberCharIds = new List<string>(members.Count);
            int hiveCharBase = CharacterIdBase + (hiveKey * 10);
            foreach (var (caste, raceId, raceName) in members)
            {
                int numericId = hiveCharBase + CasteOrder(caste);
                string charId = FormattableString.Invariant($"{numericId}{ModSuffix}");
                while (!usedCharIds.Add(charId) || session.Data.Find(charId) is not null)
                {
                    numericId++;
                    charId = FormattableString.Invariant($"{numericId}{ModSuffix}");
                }

                var ch = session.AddRecord(charId, FcsRecordType.Character, raceName);
                ch.Bools["assigns bounties"] = false;
                ch.Bools["dumb"] = false;
                ch.Bools["is trader"] = false;
                ch.Bools["named"] = false;
                ch.Bools["shaved"] = false;
                ch.Bools["unique"] = false;
                ch.Bools["wears uniform"] = false;
                if (caste == HiveCaste.Queen)
                {
                    ch.Floats["faction importance"] = 1f;
                    ch.Ints["armour grade"] = 1;
                    ch.Ints["combat stats"] = 1;
                    ch.Ints["female chance"] = 100;
                    ch.Ints["NPC class"] = 9;
                    ch.Ints["wages"] = 2500;
                    ch.References["dialogue package"] = [new FcsReference("96109-Dialogue.mod", 0, 0, 0)];
                    ch.References["dialogue package player"] = [new FcsReference("96109-Dialogue.mod", 0, 0, 0)];
                    ch.References["personality"] = [new FcsReference("17196-Dialogue.mod", 0, 0, 0)];
                }
                else
                {
                    ch.Floats["faction importance"] = 0.05f;
                    ch.Floats["money item prob"] = 0f;
                    ch.Ints["NPC class"] = 4;
                    string dialoguePkg = hive is HiveId.Deadhive or HiveId.Ashen ? FogmanDialoguePackageId : HiverDialoguePackageId;
                    string personality = caste == HiveCaste.Prince ? RandomPersonalityId : HiverPersonalityId;
                    ch.References["dialogue package"] = [new FcsReference(dialoguePkg, 0, 0, 0)];
                    ch.References["personality"] = [new FcsReference(personality, 0, 0, 0)];
                }

                if (fixedPraetorianBodyPath is not null
                    && caste == HiveCaste.Praetorian
                    && PraetorianFixCompat.QualifiesForFixedBodyMorph(session.Data, raceId))
                {
                    ch.Filenames["body"] = fixedPraetorianBodyPath;
                }

                ch.References["race"] = [new FcsReference(raceId, 100, 0, 0)];
                memberCharIds.Add(charId);
                totalMembers++;
            }

            string squadId = FormattableString.Invariant($"{SquadIdBase + hiveKey}{ModSuffix}");
            var squad = session.AddRecord(squadId, FcsRecordType.SquadTemplate, HiveDisplayName(hive));
            squad.Bools["dont multiply"] = true;
            squad.Bools["force speed"] = false;
            squad.Ints["num random chars"] = 0;
            squad.Ints["num random chars max"] = 0;
            squad.References["leader"] = [new FcsReference(memberCharIds[0], 1, 0, 0)];

            if (memberCharIds.Count > 1)
            {
                var rest = new List<FcsReference>(memberCharIds.Count - 1);
                for (int i = 1; i < memberCharIds.Count; i++)
                    rest.Add(new FcsReference(memberCharIds[i], 1, 0, 0));
                squad.References["squad"] = rest;
            }

            squadRefs.Add(new FcsReference(squadId, 1, 0, 0));
        }

        var start = session.AddRecord(StartId, FcsRecordType.NewGameStartoff, StartName);
        start.Ints["money"] = 10000;
        start.Bools["force start pos"] = false;
        start.Strings["difficulty"] = "Test";
        start.Strings["style"] = "Sanity Check";
        start.Strings["description"] =
            "Test start spawning one of every loaded Hiver race at The Hub, grouped by Hive.";
        start.References["squad"] = squadRefs;
        if (session.Data.Find(TheHubTownId) is not null)
            start.References["town"] = [new FcsReference(TheHubTownId, 0, 0, 0)];

        allActiveRaceIds.Sort(StringComparer.Ordinal);
        start.References["force race"] = [.. allActiveRaceIds.Select(static id => new FcsReference(id, 0, 0, 0))];

        session.Lineages.RegisterHiveStart(StartId);
        session.Log(FormattableString.Invariant(
            $"compat AllHiversTestStart: generated '{StartName}' ({StartId}) with {totalMembers} race(s) across {squadRefs.Count} Hive squad(s)"));
        return totalMembers;
    }

    /// <summary>
    /// Runs during <see cref="IWorldReady.Ready"/> on a fresh new game (<c>!fromSave</c>):
    /// renames every <c>All Hivers (Test)</c> player squad from <c>Nameless_N</c> to its Hive display name,
    /// ensures each member carries its exact race name, and resets each member's body/head appearance to its
    /// race's neutral default look so all sub-races can be compared side-by-side at a glance.
    /// </summary>
    public static int ApplyOnNewGame(World world, PopulationData data, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);
        return ApplyToMatchingSquads(world, data, standardizedSquadIds: null, log);
    }

    /// <summary>
    /// Applies <see cref="ApplyOnNewGame"/> normalization to newly joined MP squads not yet in
    /// <paramref name="standardizedSquadIds"/>.
    /// </summary>
    internal static int ApplyToNewSquads(
        World world,
        PopulationData data,
        HashSet<int> standardizedSquadIds,
        Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(standardizedSquadIds);
        return ApplyToMatchingSquads(world, data, standardizedSquadIds, log);
    }

    static int ApplyToMatchingSquads(
        World world,
        PopulationData data,
        HashSet<int>? standardizedSquadIds,
        Action<string>? log)
    {
        if (world.Players.Factions.Count == 0)
            return 0;

        string? installRoot = null;
        int renamedSquads = 0;
        int standardizedMembers = 0;

        foreach (var squad in world.Squads.All)
        {
            if (squad.Dead || !PlayerFactionHelper.IsHumanPlayerFaction(world, squad.Faction))
                continue;

            if (standardizedSquadIds is not null && !standardizedSquadIds.Add(squad.Id))
                continue;

            if (!TryGetSquadHiveDisplayName(squad.TemplateId, out string hiveDisplayName))
                continue;

            installRoot ??= GameInstall.Locate()?.Root ?? "";
            squad.Name = hiveDisplayName;
            renamedSquads++;

            foreach (var memberId in squad.Members)
            {
                if (!world.Characters.TryResolveNext(memberId, out int slot) || !world.Characters.Next[slot].Alive)
                    continue;

                var cold = world.Characters.Cold(slot);
                if (cold is null)
                    continue;

                string raceId = cold.Race?.StringId ?? cold.Appearance?.Race?.StringId ?? "";
                if (data.Db.Find(raceId) is not { Type: FcsRecordType.Race } raceRecord)
                    continue;

                string raceName = string.IsNullOrWhiteSpace(raceRecord.Name) ? raceId : raceRecord.Name.Trim();
                cold.Name = raceName;

                if (TryApplyDefaultBody(data, installRoot, cold, raceRecord, raceName))
                    cold.LookEdited = true;

                standardizedMembers++;
            }
        }

        if (renamedSquads > 0)
        {
            log?.Invoke(FormattableString.Invariant(
                $"compat AllHiversTestStart: renamed {renamedSquads} squad(s) by Hive and standardized {standardizedMembers} character(s) to default names & bodies"));
        }

        return standardizedMembers;
    }

    /// <summary>
    /// Builds a clean, non-randomized <c>CHARACTER_APPEARANCE</c> record for <paramref name="raceRecord"/>
    /// with every editor slider at its neutral <c>Mid</c> default, poses at <c>0</c>, <c>Posture = 20</c>,
    /// neutral skin tone, no hair/beard, <c>idle_stand_normal</c>, and the race's first valid head.
    /// </summary>
    internal static FcsRecord BuildDefaultAppearanceRecord(
        GameDatabase db,
        string installRoot,
        GameRecord raceRecord,
        FcsRecord? existingAppearance,
        string characterName)
    {
        bool isFemale = existingAppearance is not null
            && existingAppearance.Bools.TryGetValue("sex female", out bool f)
            && f
            && !raceRecord.GetBool("single gender");

        var clean = new FcsRecord
        {
            RecordType = FcsRecordType.CharacterAppearance,
            Name = "default",
            StringId = "default",
        };
        clean.Bools["sex female"] = isFemale;
        clean.References["race"] = [new FcsReference(raceRecord.StringId, 0, 0, 0)];

        var draft = new CharacterDraft(db, installRoot, clean, characterName, raceRecord);
        draft.Reset();
        draft.Record.Strings["head"] = CharacterGenerator.HeadOptions(db, raceRecord, draft.Record)
            .FirstOrDefault().Item?.StringId ?? "";
        return draft.Record;
    }

    /// <summary>Resolves the clean Hive display name for a test-start squad template ID (<c>241</c>–<c>256-PlayableHivers.mod</c>).</summary>
    internal static bool TryGetSquadHiveDisplayName(string? templateId, out string displayName)
    {
        if (string.IsNullOrEmpty(templateId)
            || !templateId.EndsWith(ModSuffix, StringComparison.Ordinal))
        {
            displayName = "";
            return false;
        }

        ReadOnlySpan<char> numericPart = templateId.AsSpan(0, templateId.Length - ModSuffix.Length);
        if (!int.TryParse(numericPart, NumberStyles.None, CultureInfo.InvariantCulture, out int numericId))
        {
            displayName = "";
            return false;
        }

        int hiveIndex = numericId - SquadIdBase;
        if (hiveIndex < 0 || hiveIndex >= HiveLineageRegistry.AllHives.Length)
        {
            displayName = "";
            return false;
        }

        displayName = HiveDisplayName((HiveId)hiveIndex);
        return true;
    }

    internal static string HiveDisplayName(HiveId hive) => hive switch
    {
        HiveId.Western => "Western Hive",
        HiveId.Southern => "Southern Hive",
        HiveId.Deadhive => "Deadhive",
        _ => HiveLineageRegistry.TryGetExternalSpec(hive, out var spec) ? spec.DisplayName : hive.ToString(),
    };

    static bool TryApplyDefaultBody(
        PopulationData data,
        string installRoot,
        CharacterCold cold,
        GameRecord raceRecord,
        string raceName)
    {
        if (data.Appearances is null)
            return false;

        var existingRecord = cold.Appearance?.Loadout?.Appearance.Record ?? cold.Appearance?.Body?.Record;
        var defaultRecord = BuildDefaultAppearanceRecord(data.Db, installRoot, raceRecord, existingRecord, raceName);
        var sanitized = data.Appearances.Sanitize(defaultRecord, raceRecord) ?? defaultRecord;
        var worn = cold.Inventory is { } inventory ? SavedKit.FromInventory(inventory) : [];
        var kit = SavedKit.LoadoutOf(sanitized, worn, data.Db, seed: 0);
        if (kit is null)
            return false;

        SavedKit.SetLimbs(kit, cold.Medical, data.Db);
        if (data.Appearances.Create(cold.RecordId, kit, cold.Shaved) is not { } updated)
            return false;

        cold.Appearance = updated;
        if (cold.Inventory is not null)
            CharacterRefresh.Refresh(data, cold, CharacterRefreshKind.Equipment);
        return true;
    }

    static int CasteOrder(HiveCaste caste) => caste switch
    {
        HiveCaste.Queen => 0,
        HiveCaste.Prince => 1,
        HiveCaste.Praetorian => 2,
        HiveCaste.Soldier => 3,
        _ => 4,
    };
}
