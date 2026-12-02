using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using PlayableHivers.Compatibility;

namespace PlayableHivers.Tests.Compatibility;

/// <summary>
/// Builds minimal synthetic FCS load orders and executes Playable Hivers' post-merge
/// <see cref="CompatEditSession"/> passes deterministically in either load order (and repeatedly for idempotency).
/// </summary>
internal sealed class CompatTestHarness : IDisposable
{
    public const string VanillaHiveWorkerId = "18960-gamedata.base";
    public const string VanillaHiveSoldierId = "18961-gamedata.base";
    public const string VanillaHivePrinceId = "5346-stick_people.mod";
    public const string VanillaGreenlanderId = "17-gamedata.quack";
    public const string VanillaCannibalId = "1786-gamedata.base";
    public const string VanillaFishmanId = "1533880-rebirth.mod";
    public const string VanillaSkeletonMk2Id = "1533793-rebirth.mod";

    public const string WesternHiveGroupId = "42901-rebirth.mod";
    public const string SouthernHiveGroupId = "1533856-rebirth.mod";
    public const string DeadhiveGroupId = "44-PlayableHivers.mod";

    public const string RawMeatId = "42243-rebirth.mod";
    public const string FoulRawMeatId = "50567-rebirth.mod";
    public const string HumanTeethId = "51372-rebirth.mod";
    public const string HealLegsGoalId = "96153-rebirth.mod";

    public const string HiveShirt1Id = "1534050-rebirth.mod";
    public const string HiveShirt2Id = "1534053-rebirth.mod";
    public const string HiveShirt3Id = "1534061-rebirth.mod";
    public const string HiveShirt4Id = "1534062-rebirth.mod";
    public const string HumanShirtId = "64888-rebirth.mod";
    public const string HumanHelmetId = "2198-gamedata.base";

    public const string SoldierPlateArmorId = "1535099-Hiver_Expansion.mod";
    public const string HivePlateChestId = "1535080-Hiver_Expansion.mod";
    public const string UniversalHiveArmorId = "1535070-Hiver_Expansion.mod";

    public const string DeadhiveLine1Id = "42020-rebirth.mod";
    public const string DeadhiveLine2Id = "47089-rebirth.mod";
    public const string DeadhiveLine3Id = "47084-rebirth.mod";
    public const string WesternShopRejectLineId = "43329-rebirth.mod";

    public const string HiveExileStartId = "1533657-rebirth.mod";
    public const string ThirdPartyStartId = "9001-thirdparty.mod";

    readonly string _tempDir;

    public CompatTestHarness()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"ph-compat-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public GameDatabase Load(params (string ModName, FcsFile File)[] mods)
    {
        var order = new LoadOrder();
        int index = 0;
        foreach (var (modName, file) in mods)
        {
            string filePath = Path.Combine(_tempDir, $"{index++}_{modName}");
            FcsWriter.WriteFile(file, filePath);
            order.Entries.Add(new LoadOrderEntry(modName, filePath));
        }

        return GameDatabase.Load(order);
    }

    public static CompatRunResult RunDataPhase(
        GameDatabase db,
        bool allowRawMeatDiet = true,
        bool? unlockedSubracesRoboticQueen = null,
        bool? applyJustAHiverModUnlocks = null,
        IReadOnlyDictionary<HiveId, bool>? externalHiveEnables = null,
        bool? applyPraetorianFixShirtUnlocks = null,
        bool? useUhmPraetorianHealth = null,
        IReadOnlyDictionary<string, bool>? userSettings = null,
        GameDatabase? cleanBase = null)
    {
        var snapshot = UserSettingsSnapshot.FromDictionary(userSettings);
        var logs = new List<string>();
        var errors = new List<string>();
        var allEdits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var allAdded = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);

        // Pass 1: EditData (producer pass) + deterministic commit, mirroring Meitou's ModHost.
        var edits1 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var added1 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        FcsRecord Edit1(string stringId) => QueueEdit(db, edits1, stringId);
        FcsRecord Add1(string stringId, FcsRecordType type, string name) => QueueAdd(added1, stringId, type, name);

        PopulatePlayableHiverStubs(db, cleanBase ?? db, Edit1, allowRawMeatDiet);

        var session1 = new CompatEditSession(
            "playable-hivers",
            db,
            Edit1,
            Add1,
            logs.Add,
            errors.Add,
            edits1,
            snapshot);

        session1.TryRunPass("IncompatibleModDetector", () => IncompatibleModDetector.EditData(session1));
        session1.TryRunPass("ExternalHiveCompat", () => ExternalHiveCompat.EditData(session1, allowRawMeatDiet, externalHiveEnables));
        session1.TryRunPass("QueenRetexture", () => QueenRetexture.EditData(session1));
        session1.TryRunPass("PlayableRacesUnlocked", () => PlayableRacesUnlocked.EditData(session1));
        session1.TryRunPass("UnlockedSubraces", () => UnlockedSubraces.EditData(session1, unlockedSubracesRoboticQueen));
        session1.TryRunPass("HivesExpanded", () => HivesExpanded.EditData(session1, allowRawMeatDiet));
        session1.TryRunPass("PraetorianFixCompat", () => PraetorianFixCompat.EditData(session1, applyPraetorianFixShirtUnlocks));
        session1.TryRunPass("JustAHiverModCompat", () => JustAHiverModCompat.EditData(session1, applyJustAHiverModUnlocks));
        session1.TryRunPass("UniversalWastelandExpansionCompat", () => UniversalWastelandExpansionCompat.EditData(session1));
        session1.TryRunPass("UltimateHiveModCompat", () => UltimateHiveModCompat.EditData(session1));
        session1.TryRunPass("UhmPraetorianHealthCompat", () => UhmPraetorianHealthCompat.EditData(session1, useUhmPraetorianHealth));
        session1.TryRunPass("RawFoodsDiet", () => CompatRaceMechanics.ApplyRawFoodsDiet(session1, legacyGlobalOverride: allowRawMeatDiet ? null : false));

        CommitPass(db, added1, edits1, allAdded, allEdits);

        // Pass 2: EditLateData (consumer/reconciliation pass on a fresh CompatEditSession) + deterministic commit.
        var edits2 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var added2 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        FcsRecord Edit2(string stringId) => QueueEdit(db, edits2, stringId);
        FcsRecord Add2(string stringId, FcsRecordType type, string name) => QueueAdd(added2, stringId, type, name);

        var session2 = new CompatEditSession(
            "playable-hivers",
            db,
            Edit2,
            Add2,
            logs.Add,
            errors.Add,
            initialEdits: null,
            snapshot);

        session2.TryRunPass("EquipmentCompat", () => EquipmentCompat.EditLateData(session2));
        session2.TryRunPass("HiverShellEquipment", () => CompatRaceMechanics.ApplyHiverShellEquipmentRules(session2));
        session2.TryRunPass("DialogueCompat", () => DialogueCompat.EditLateData(session2));
        session2.TryRunPass("StartCompat", () => StartCompat.EditLateData(session2));
        session2.TryRunPass("BuildingModsCompat", () => BuildingModsCompat.EditLateData(session2));
        session2.TryRunPass("AllHiversTestStart", () => AllHiversTestStart.EditLateData(session2));
        session2.TryRunPass("DuplicateRaceChecker", () => DuplicateRaceChecker.AuditCreationDuplicates(session2));

        CommitPass(db, added2, edits2, allAdded, allEdits);

        return new CompatRunResult(logs, errors, allEdits, allAdded);
    }

    static FcsRecord QueueEdit(GameDatabase db, Dictionary<string, FcsRecord> edits, string stringId)
    {
        if (edits.TryGetValue(stringId, out var existing))
            return existing;
        var target = db.Find(stringId)
            ?? throw new InvalidOperationException($"Record '{stringId}' not found for edit.");
        var record = new FcsRecord { StringId = stringId, RecordType = target.Type, Name = target.Name };
        edits[stringId] = record;
        return record;
    }

    static FcsRecord QueueAdd(Dictionary<string, FcsRecord> added, string stringId, FcsRecordType type, string name)
    {
        if (added.TryGetValue(stringId, out var existing))
            return existing;
        var record = new FcsRecord { StringId = stringId, RecordType = type, Name = name };
        added[stringId] = record;
        return record;
    }

    static void CommitPass(
        GameDatabase db,
        Dictionary<string, FcsRecord> added,
        Dictionary<string, FcsRecord> edits,
        Dictionary<string, FcsRecord> allAdded,
        Dictionary<string, FcsRecord> allEdits)
    {
        foreach (string id in added.Keys.OrderBy(static k => k, StringComparer.Ordinal))
        {
            db.Change(added[id], "playable-hivers");
            allAdded[id] = added[id];
        }

        foreach (string id in edits.Keys.OrderBy(static k => k, StringComparer.Ordinal))
        {
            db.Change(edits[id], "playable-hivers");
            allEdits[id] = edits[id];
        }
    }

    static void PopulatePlayableHiverStubs(GameDatabase db, GameDatabase sourceDb, Func<string, FcsRecord> edit, bool allowRawMeatDiet)
    {
        var baseHiver = sourceDb.Find(VanillaHiveWorkerId);
        if (baseHiver is null)
            return;

        (string PlayableId, string SourceId, bool IsQueen)[] specs =
        [
            (HiverRaceRegistry.WesternQueenId, HiverRaceRegistry.VanillaHiveQueenId, true),
            (HiverRaceRegistry.SouthernWorkerId, HiverRaceRegistry.VanillaSouthernWorkerId, false),
            (HiverRaceRegistry.SouthernSoldierId, HiverRaceRegistry.VanillaSouthernSoldierId, false),
            (HiverRaceRegistry.SouthernPrinceId, HiverRaceRegistry.VanillaSouthernPrinceId, false),
            (HiverRaceRegistry.SouthernQueenId, HiverRaceRegistry.VanillaHiveQueenId, true),
            (HiverRaceRegistry.DeadhiveWorkerId, HiverRaceRegistry.VanillaDeadhiveWorkerId, false),
            (HiverRaceRegistry.DeadhiveSoldierId, HiverRaceRegistry.VanillaDeadhiveSoldierId, false),
            (HiverRaceRegistry.DeadhivePrinceId, HiverRaceRegistry.VanillaDeadhivePrinceId, false),
            (HiverRaceRegistry.DeadhiveQueenId, HiverRaceRegistry.VanillaHiveQueenId, true),
        ];

        foreach (var (playableId, sourceId, isQueen) in specs)
        {
            if (db.Find(playableId) is null || sourceDb.Find(sourceId) is not { Type: FcsRecordType.Race } source)
                continue;

            var record = edit(playableId);
            HiverRaceData.CopyFields(source, record);
            record.Bools["playable"] = true;
            if (playableId is HiverRaceRegistry.SouthernSoldierId or HiverRaceRegistry.DeadhiveSoldierId)
                record.Bools["no hats"] = true;
            if (isQueen)
            {
                record.Bools["is robot"] = false;
                record.Floats["hunger rate"] = 3.0f;
                record.Ints["speed min skill"] = 60;
                record.Ints["speed max skill"] = 90;
            }

            HiverRaceData.ApplyHiverTraits(record, baseHiver, allowRawMeatDiet);
        }
    }

    public static FcsFile BuildVanillaBase()
    {
        var mod = new FcsFile { Author = "Vanilla", Description = "Synthetic vanilla Kenshi base", NextId = 1 };

        // Items / AI Goals
        mod.Records.Add(new FcsRecord { StringId = RawMeatId, RecordType = FcsRecordType.Item, Name = "Raw Meat" });
        mod.Records.Add(new FcsRecord { StringId = FoulRawMeatId, RecordType = FcsRecordType.Item, Name = "Foul Raw Meat" });
        mod.Records.Add(new FcsRecord { StringId = HumanTeethId, RecordType = FcsRecordType.Item, Name = "Human Teeth" });
        mod.Records.Add(new FcsRecord { StringId = HealLegsGoalId, RecordType = FcsRecordType.AiTask, Name = "Heal my legs when crippled" });

        // Vanilla Western Hivers (playable)
        mod.Records.Add(MakeRace(VanillaHiveWorkerId, "Hive Worker Drone", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(VanillaHiveSoldierId, "Hive Soldier Drone", playable: true, weatherImmunity: 2, hungerRate: 0.6f, isRobot: false));
        mod.Records.Add(MakeRace(VanillaHivePrinceId, "Hive Prince", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));

        // Vanilla NPC Hivers (non-playable)
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaHiveQueenId, "Hive Queen", playable: false, weatherImmunity: 2, hungerRate: 0f, isRobot: true));
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaSouthernWorkerId, "Hive Worker Drone South", playable: false, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaSouthernSoldierId, "Hive Soldier Drone South", playable: false, weatherImmunity: 2, hungerRate: 0.6f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaSouthernPrinceId, "Hive Prince South", playable: false, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaDeadhiveWorkerId, "Hive Worker Drone", playable: false, weatherImmunity: 0, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaDeadhiveSoldierId, "Hive Soldier Drone", playable: false, weatherImmunity: 0, hungerRate: 0.6f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaDeadhivePrinceId, "Hive Prince", playable: false, weatherImmunity: 0, hungerRate: 0.5f, isRobot: false));

        // Non-Hiver races
        mod.Records.Add(MakeRace(VanillaGreenlanderId, "Greenlander", playable: true, weatherImmunity: 0, hungerRate: 1.0f, isRobot: false));
        mod.Records.Add(MakeRace(VanillaCannibalId, "Cannibal", playable: false, weatherImmunity: 0, hungerRate: 1.0f, isRobot: false));
        mod.Records.Add(MakeRace(VanillaFishmanId, "Fishman", playable: false, weatherImmunity: 0, hungerRate: 1.0f, isRobot: false));
        mod.Records.Add(MakeRace(VanillaSkeletonMk2Id, "Skeleton MkII", playable: false, weatherImmunity: 2, hungerRate: 0f, isRobot: true));

        // Race groups
        var westernGroup = new FcsRecord { StringId = WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive" };
        westernGroup.References["races"] =
        [
            new FcsReference(VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(westernGroup);

        var southernGroup = new FcsRecord { StringId = SouthernHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Southern Hive" };
        southernGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
        ];
        mod.Records.Add(southernGroup);

        // Vanilla equipment: Hive shirts (whitelist) + Human shirt/helmet (exclude)
        foreach (string shirtId in new[] { HiveShirt1Id, HiveShirt2Id, HiveShirt3Id, HiveShirt4Id })
        {
            var shirt = new FcsRecord { StringId = shirtId, RecordType = FcsRecordType.Armour, Name = "Hive Shirt" };
            shirt.References["races"] =
            [
                new FcsReference(VanillaHiveWorkerId, 0, 0, 0),
                new FcsReference(VanillaHiveSoldierId, 0, 0, 0),
                new FcsReference(VanillaHivePrinceId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
                new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
            ];
            mod.Records.Add(shirt);
        }

        var humanShirt = new FcsRecord { StringId = HumanShirtId, RecordType = FcsRecordType.Armour, Name = "Human Shirt" };
        humanShirt.References["races exclude"] =
        [
            new FcsReference(VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(humanShirt);

        var humanHelmet = new FcsRecord { StringId = HumanHelmetId, RecordType = FcsRecordType.Armour, Name = "Armoured Hood" };
        humanHelmet.References["races exclude"] =
        [
            new FcsReference(VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
        ];
        mod.Records.Add(humanHelmet);

        // Vanilla Deadhive dialogue lines referencing Deadhive NPC races
        var line1 = new FcsRecord { StringId = DeadhiveLine1Id, RecordType = FcsRecordType.DialogueLine, Name = "Fog reaction" };
        line1.References["target race"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(line1);

        var line2 = new FcsRecord { StringId = DeadhiveLine2Id, RecordType = FcsRecordType.DialogueLine, Name = "Fog subrace check" };
        line2.References["my subrace"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0)];
        mod.Records.Add(line2);

        var line3 = new FcsRecord { StringId = DeadhiveLine3Id, RecordType = FcsRecordType.DialogueLine, Name = "Fog my race check" };
        line3.References["my race"] = [new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0)];
        mod.Records.Add(line3);

        // Western Hive shopkeeper rejection line (only Western Hivers — must NOT gain Southern/Deadhive!)
        var shopReject = new FcsRecord { StringId = WesternShopRejectLineId, RecordType = FcsRecordType.DialogueLine, Name = "No trade hiveless" };
        shopReject.References["target race"] =
        [
            new FcsReference(VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(VanillaHivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(shopReject);

        // Vanilla The Hive Exile start
        var hiveExile = new FcsRecord { StringId = HiveExileStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "The Hive Exile" };
        hiveExile.References["force race"] =
        [
            new FcsReference(VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(VanillaHiveSoldierId, 0, 0, 0),
            new FcsReference(VanillaHivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(hiveExile);

        return mod;
    }

    public static FcsFile BuildPlayableHiversStub()
    {
        var mod = new FcsFile { Author = "Garden Goblin", Description = "Synthetic PH stubs", NextId = 74 };

        mod.Records.Add(MakeRace(HiverRaceRegistry.WesternQueenId, "Hive Queen", playable: true, weatherImmunity: 2, hungerRate: 3f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.SouthernWorkerId, "Southern Hive Worker Drone", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.SouthernSoldierId, "Southern Hive Soldier Drone", playable: true, weatherImmunity: 2, hungerRate: 0.6f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.SouthernPrinceId, "Southern Hive Prince", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.SouthernQueenId, "Southern Hive Queen", playable: true, weatherImmunity: 2, hungerRate: 3f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.DeadhiveWorkerId, "Deadhive Worker", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.DeadhiveSoldierId, "Deadhive Soldier", playable: true, weatherImmunity: 2, hungerRate: 0.6f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.DeadhivePrinceId, "Deadhive Prince", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false));
        mod.Records.Add(MakeRace(HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen", playable: true, weatherImmunity: 2, hungerRate: 3f, isRobot: false));

        var westernMerge = new FcsRecord { StringId = WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westernMerge.References["races"] = [new FcsReference(HiverRaceRegistry.WesternQueenId, 0, 0, 0)];
        mod.Records.Add(westernMerge);

        var southernMerge = new FcsRecord { StringId = SouthernHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Southern Hive", Flags = 1 };
        southernMerge.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.SouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.SouthernSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.SouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.SouthernQueenId, 0, 0, 0),
        ];
        mod.Records.Add(southernMerge);

        var deadhiveGroup = new FcsRecord { StringId = DeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Deadhive" };
        deadhiveGroup.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.DeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(deadhiveGroup);

        var exiledQueenStart = new FcsRecord { StringId = "15-PlayableHivers.mod", RecordType = FcsRecordType.NewGameStartoff, Name = "Exiled Queen" };
        exiledQueenStart.References["force race"] = [new FcsReference(HiverRaceRegistry.WesternQueenId, 0, 0, 0)];
        mod.Records.Add(exiledQueenStart);

        var exiledTroupeStart = new FcsRecord { StringId = "49-PlayableHivers.mod", RecordType = FcsRecordType.NewGameStartoff, Name = "Exiled Troupe" };
        exiledTroupeStart.References["force race"] = [new FcsReference(VanillaHiveWorkerId, 0, 0, 0)];
        mod.Records.Add(exiledTroupeStart);

        var deadhiveStart = new FcsRecord { StringId = "67-PlayableHivers.mod", RecordType = FcsRecordType.NewGameStartoff, Name = "Deadhive Queen" };
        deadhiveStart.References["force race"] =
        [
            new FcsReference(HiverRaceRegistry.DeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(deadhiveStart);

        return mod;
    }

    public static FcsFile BuildPruMod()
    {
        var mod = new FcsFile { Author = "PRU", Description = "Synthetic pru.mod", NextId = 30 };

        foreach (string id in new[]
        {
            HiverRaceRegistry.VanillaHiveQueenId,
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaSouthernPrinceId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
            HiverRaceRegistry.VanillaDeadhivePrinceId,
            VanillaCannibalId,
            VanillaFishmanId,
            VanillaSkeletonMk2Id,
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            mod.Records.Add(r);
        }

        var pruDeadhive = new FcsRecord { StringId = PlayableRacesUnlocked.DeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Deadhive" };
        pruDeadhive.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(pruDeadhive);

        var cannibalGroup = new FcsRecord { StringId = "12-pru.mod", RecordType = FcsRecordType.RaceGroup, Name = "Cannibal" };
        cannibalGroup.References["races"] = [new FcsReference(VanillaCannibalId, 0, 0, 0)];
        mod.Records.Add(cannibalGroup);

        var fishmanGroup = new FcsRecord { StringId = "13-pru.mod", RecordType = FcsRecordType.RaceGroup, Name = "Fishman" };
        fishmanGroup.References["races"] = [new FcsReference(VanillaFishmanId, 0, 0, 0)];
        mod.Records.Add(fishmanGroup);

        return mod;
    }

    public static FcsFile BuildUnlockedSubracesMod()
    {
        var mod = new FcsFile { Author = "US", Description = "Synthetic UnlockedSubraces.mod", NextId = 1535120 };

        // Southern & Deadhive Worker/Soldier get playable=true, Human Teeth, Raw Meat, Foul Raw Meat, weather immunity0=2, 96153 AI goal.
        foreach (string id in new[]
        {
            HiverRaceRegistry.VanillaSouthernWorkerId,
            HiverRaceRegistry.VanillaSouthernSoldierId,
            HiverRaceRegistry.VanillaDeadhiveWorkerId,
            HiverRaceRegistry.VanillaDeadhiveSoldierId,
        })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            r.Ints["weather immunity0"] = 2;
            r.References["special food"] =
            [
                new FcsReference(HumanTeethId, 0, 0, 0),
                new FcsReference(RawMeatId, 0, 0, 0),
                new FcsReference(FoulRawMeatId, 0, 0, 0),
            ];
            r.References["AI Goals"] = [new FcsReference(HealLegsGoalId, 4, 100, 0)];
            mod.Records.Add(r);
        }

        foreach (string id in new[] { HiverRaceRegistry.VanillaSouthernPrinceId, HiverRaceRegistry.VanillaDeadhivePrinceId })
        {
            var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = id, Flags = 1 };
            r.Bools["playable"] = true;
            r.Ints["weather immunity0"] = 2;
            mod.Records.Add(r);
        }

        // Competing robotic Hive Queen (1535114-UnlockRaces.mod)
        var usQueen = MakeRace(UnlockedSubraces.CompetingQueenId, "Hive Queen", playable: true, weatherImmunity: 2, hungerRate: 0f, isRobot: true);
        usQueen.Ints["speed min skill"] = 50;
        usQueen.Ints["speed max skill"] = 100;
        mod.Records.Add(usQueen);

        var westernMerge = new FcsRecord { StringId = WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westernMerge.References["races"] = [new FcsReference(UnlockedSubraces.CompetingQueenId, 0, 0, 0)];
        mod.Records.Add(westernMerge);

        var usDeadhive = new FcsRecord { StringId = UnlockedSubraces.DeadhiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Dead Hive" };
        usDeadhive.References["races"] =
        [
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(usDeadhive);

        // Non-Hiver unlocks preserved
        var skel = new FcsRecord { StringId = VanillaSkeletonMk2Id, RecordType = FcsRecordType.Race, Name = "Skeleton MkII", Flags = 1 };
        skel.Bools["playable"] = true;
        mod.Records.Add(skel);

        var skelGroup = new FcsRecord { StringId = "1535112-UnlockRaces.mod", RecordType = FcsRecordType.RaceGroup, Name = "Skeleton MkII" };
        skelGroup.References["races"] = [new FcsReference(VanillaSkeletonMk2Id, 0, 0, 0)];
        mod.Records.Add(skelGroup);

        return mod;
    }

    public static FcsFile BuildHivesExpandedMod()
    {
        var mod = new FcsFile { Author = "HE", Description = "Synthetic Hiver_Expansion.mod", NextId = 1535200 };

        FcsRecord MakePraetorian(string id, string name, int weatherImmunity)
        {
            var r = MakeRace(id, name, playable: false, weatherImmunity: weatherImmunity, hungerRate: 3.0f, isRobot: false);
            r.Filenames["male mesh"] = "data/character/meshes/praetorian.mesh";
            r.Filenames["editor limits"] = "data/character/praetorian.limits";
            r.Bools["no hats"] = true;
            r.Bools["no shirts"] = true;
            r.Bools["no shoes"] = true;
            r.Ints["blood"] = 600;
            r.Ints["arm health"] = 350;
            r.Ints["leg health"] = 350;
            r.Ints["head health"] = 350;
            r.Ints["chest health"] = 400;
            r.Ints["stomach health"] = 400;
            return r;
        }

        mod.Records.Add(MakePraetorian(HiverRaceRegistry.HivesExpandedWesternPraetorianId, "Hive Praetorian", weatherImmunity: 2));
        mod.Records.Add(MakePraetorian(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, "Hive Praetorian South", weatherImmunity: 2));
        mod.Records.Add(MakePraetorian(HiverRaceRegistry.HivesExpandedDeadhivePraetorianId, "Fog Praetorian", weatherImmunity: 0));

        // HE puts Western Praetorian in 42901 and Southern Praetorian in 1533856.
        var westernMerge = new FcsRecord { StringId = WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westernMerge.References["races"] = [new FcsReference(HiverRaceRegistry.HivesExpandedWesternPraetorianId, 0, 0, 0)];
        mod.Records.Add(westernMerge);

        var southernMerge = new FcsRecord { StringId = SouthernHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Southern Hive", Flags = 1 };
        southernMerge.References["races"] = [new FcsReference(HiverRaceRegistry.HivesExpandedSouthernPraetorianId, 0, 0, 0)];
        mod.Records.Add(southernMerge);

        // HE armors:
        // 1) Soldier Plate Armor: excludes Workers, Princes, Queen (allows Soldiers and Praetorians!)
        var soldierPlate = new FcsRecord { StringId = SoldierPlateArmorId, RecordType = FcsRecordType.Armour, Name = "Hive Soldier Plate" };
        soldierPlate.References["races exclude"] =
        [
            new FcsReference(VanillaHiveWorkerId, 0, 0, 0),
            new FcsReference(VanillaHivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaSouthernPrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.VanillaDeadhivePrinceId, 0, 0, 0),
        ];
        mod.Records.Add(soldierPlate);

        // 2) Hive Plate Chest: excludes only Queen (allows Workers, Soldiers, Princes, Praetorians)
        var hivePlate = new FcsRecord { StringId = HivePlateChestId, RecordType = FcsRecordType.Armour, Name = "Hive Plate Chest" };
        hivePlate.References["races exclude"] = [new FcsReference(HiverRaceRegistry.VanillaHiveQueenId, 0, 0, 0)];
        mod.Records.Add(hivePlate);

        // 3) Universal Hiver armor: no excludes
        var universal = new FcsRecord { StringId = UniversalHiveArmorId, RecordType = FcsRecordType.Armour, Name = "Hive Vest" };
        mod.Records.Add(universal);

        return mod;
    }

    static FcsRecord MakeRace(string id, string name, bool playable, int weatherImmunity, float hungerRate, bool isRobot)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = playable;
        r.Bools["is robot"] = isRobot;
        r.Ints["weather immunity0"] = weatherImmunity;
        r.Floats["hunger rate"] = hungerRate;
        r.Filenames["editor limits"] = "data/character/hive.limits";
        r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        return r;
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { }
    }
}

internal sealed record CompatRunResult(
    IReadOnlyList<string> Logs,
    IReadOnlyList<string> Errors,
    IReadOnlyDictionary<string, FcsRecord> Edits,
    IReadOnlyDictionary<string, FcsRecord> Added);
