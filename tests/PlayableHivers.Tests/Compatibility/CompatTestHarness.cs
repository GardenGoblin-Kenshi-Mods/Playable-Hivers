using System.Globalization;
using System.Security.Cryptography;
using System.Text;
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
    public const string WesternShopRejectLineId = "43366-rebirth.mod";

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

    public static CompatEditSession CreateSession(GameDatabase db, IReadOnlyDictionary<string, bool>? userSettings = null)
    {
        var edits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var added = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var queue = new List<FcsRecord>();
        return new CompatEditSession(
            "playable-hivers",
            db,
            id => QueueEdit(db, edits, queue, id),
            (id, type, name) => QueueAdd(db, added, queue, id, type, name),
            _ => { },
            _ => { },
            edits,
            UserSettingsSnapshot.FromDictionary(userSettings),
            baseGameData: null);
    }

    public static CompatRunResult RunDataPhase(
        GameDatabase db,
        bool? allowRawMeatDiet = null,
        bool? unlockedSubracesRoboticQueen = null,
        IReadOnlyDictionary<HiveId, bool>? externalHiveEnables = null,
        bool? useUhmPraetorianHealth = null,
        IReadOnlyDictionary<string, bool>? userSettings = null,
        GameDatabase? cleanBase = null,
        string modFileName = "PlayableHivers.mod")
    {
        var snapshot = UserSettingsSnapshot.FromDictionary(userSettings);
        var logs = new List<string>();
        var errors = new List<string>();
        var allEdits = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var allAdded = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        int issuesBefore = db.Issues.Count;

        // Pass 1: EditData (producer pass) + ModHost-faithful validation & commit in exact queue order.
        var edits1 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var added1 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var queue1 = new List<FcsRecord>();
        FcsRecord Edit1(string stringId) => QueueEdit(db, edits1, queue1, stringId);
        FcsRecord Add1(string stringId, FcsRecordType type, string name) => QueueAdd(db, added1, queue1, stringId, type, name);

        var session1 = new CompatEditSession(
            "playable-hivers",
            db,
            Edit1,
            Add1,
            logs.Add,
            errors.Add,
            edits1,
            snapshot,
            cleanBase);

        if (db.Find(HiverRaceRegistry.WesternQueenId) is not null && (cleanBase ?? db).Find(VanillaHiveWorkerId) is not null)
        {
            HiverRaceData.PopulateFromSource(
                cleanBase ?? db,
                session1,
                cleanBase is not null ? "vanilla base game" : "merged data");
        }

        PlayableHiversMod.RunEditDataPasses(
            session1,
            allowRawMeatDietOverride: allowRawMeatDiet,
            unlockedSubracesRoboticQueen: unlockedSubracesRoboticQueen,
            externalHiveEnables: externalHiveEnables,
            useUhmPraetorianHealth: useUhmPraetorianHealth);

        bool pass1Applied = CommitPass(db, queue1, added1, edits1, allAdded, allEdits, modFileName, errors);
        if (!pass1Applied)
            return new CompatRunResult(logs, errors, allEdits, allAdded, db.Issues.Skip(issuesBefore).ToList());

        // Pass 2: EditLateData (consumer/reconciliation pass on a fresh CompatEditSession) + commit.
        var edits2 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var added2 = new Dictionary<string, FcsRecord>(StringComparer.Ordinal);
        var queue2 = new List<FcsRecord>();
        FcsRecord Edit2(string stringId) => QueueEdit(db, edits2, queue2, stringId);
        FcsRecord Add2(string stringId, FcsRecordType type, string name) => QueueAdd(db, added2, queue2, stringId, type, name);

        var session2 = new CompatEditSession(
            "playable-hivers",
            db,
            Edit2,
            Add2,
            logs.Add,
            errors.Add,
            initialEdits: null,
            snapshot,
            cleanBase);

        PlayableHiversMod.RunEditLateDataPasses(session2);

        CommitPass(db, queue2, added2, edits2, allAdded, allEdits, modFileName, errors);

        var newIssues = db.Issues.Skip(issuesBefore).ToList();
        return new CompatRunResult(logs, errors, allEdits, allAdded, newIssues);
    }

    static FcsRecord QueueEdit(
        GameDatabase db,
        Dictionary<string, FcsRecord> edits,
        List<FcsRecord> queue,
        string stringId)
    {
        if (edits.TryGetValue(stringId, out var existing))
            return existing;
        var target = db.Find(stringId)
            ?? throw new ArgumentException($"no record {stringId} is loaded", nameof(stringId));
        var record = new FcsRecord { StringId = stringId, RecordType = target.Type, Name = target.Name, Flags = 1 };
        edits[stringId] = record;
        queue.Add(record);
        return record;
    }

    static FcsRecord QueueAdd(
        GameDatabase db,
        Dictionary<string, FcsRecord> added,
        List<FcsRecord> queue,
        string stringId,
        FcsRecordType type,
        string name)
    {
        if (db.Find(stringId) is not null)
            throw new ArgumentException($"record {stringId} is loaded already", nameof(stringId));
        if (added.TryGetValue(stringId, out var existing))
            return existing;
        var record = new FcsRecord { StringId = stringId, RecordType = type, Name = name };
        added[stringId] = record;
        queue.Add(record);
        return record;
    }

    static bool CommitPass(
        GameDatabase db,
        List<FcsRecord> queue,
        Dictionary<string, FcsRecord> added,
        Dictionary<string, FcsRecord> edits,
        Dictionary<string, FcsRecord> allAdded,
        Dictionary<string, FcsRecord> allEdits,
        string modFileName,
        List<string> errors)
    {
        if (queue.Count == 0)
            return true;

        // Mirror Meitou's ModDataChanges.Snapshot + ModDataChanges.Problem refusal gate before committing anything.
        string? problem = ValidateChangesLikeModHost(queue);
        if (problem is not null)
        {
            errors.Add($"ModHost data-phase refusal: {problem}");
            return false;
        }

        foreach (var record in queue)
            db.Change(record, modFileName);

        db.CodeEdits.Add(ComputeFingerprintLikeModHost("playable-hivers", queue));

        foreach (var (id, rec) in added)
            allAdded[id] = rec;
        foreach (var (id, rec) in edits)
            allEdits[id] = rec;
        return true;
    }

    /// <summary>Mirrors <c>Meitou.Modding.ModDataChanges.Problem</c> so malformed changes fail loudly like production.</summary>
    internal static string? ValidateChangesLikeModHost(IReadOnlyList<FcsRecord> changes)
    {
        for (int i = 0; i < changes.Count; i++)
        {
            var r = changes[i];
            if (string.IsNullOrEmpty(r.StringId)) return $"change {i + 1}: no string id";
            if (r.Name is null) return $"change {i + 1} ({r.StringId}): no name";
            if (r.Strings.Any(v => v.Value is null)) return $"change {i + 1} ({r.StringId}): a string field without a value";
            if (r.Filenames.Any(v => v.Value is null)) return $"change {i + 1} ({r.StringId}): a file field without a value";

            foreach (var (list, refs) in r.References)
            {
                if (refs is null) return $"change {i + 1} ({r.StringId}): reference list '{list}' is null";
                if (refs.Any(x => string.IsNullOrEmpty(x.TargetStringId)))
                    return $"change {i + 1} ({r.StringId}): reference list '{list}' has an entry without a target";
            }

            foreach (var instance in r.Instances)
            {
                if (instance is null || string.IsNullOrEmpty(instance.Id) || instance.Target is null)
                    return $"change {i + 1} ({r.StringId}): an instance without an id or target";
                if (instance.States.Any(s => s is null))
                    return $"change {i + 1} ({r.StringId}): instance '{instance.Id}' has a null state";
            }
        }

        return null;
    }

    static string ComputeFingerprintLikeModHost(string modId, IReadOnlyList<FcsRecord> changes)
    {
        static StringBuilder AppendText(StringBuilder sb, string value) =>
            sb.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);

        static string FloatBits(params float[] values) =>
            string.Join(',', values.Select(v => BitConverter.SingleToInt32Bits(v).ToString("x8", CultureInfo.InvariantCulture)));

        var text = new StringBuilder();
        foreach (var r in changes)
        {
            AppendText(text.Append('R'), r.StringId)
                .Append(r.Type.ToString(CultureInfo.InvariantCulture)).Append(';')
                .Append(r.Flags.ToString(CultureInfo.InvariantCulture)).Append(';');
            if (!r.IsModified || r.IsRenamed)
                AppendText(text.Append('N'), r.Name);
            foreach (var (k, v) in r.Bools)
                AppendText(text.Append('b'), k).Append(v ? "1;" : "0;");
            foreach (var (k, v) in r.Ints)
                AppendText(text.Append('i'), k).Append(v.ToString(CultureInfo.InvariantCulture)).Append(';');
            foreach (var (k, v) in r.Floats)
                AppendText(AppendText(text.Append('f'), k), FloatBits(v));
            foreach (var (k, v) in r.Vector3S)
                AppendText(AppendText(text.Append('v'), k), FloatBits(v.X, v.Y, v.Z));
            foreach (var (k, v) in r.Vector4S)
                AppendText(AppendText(text.Append('w'), k), FloatBits(v.X, v.Y, v.Z, v.W));
            foreach (var (k, v) in r.Strings)
                AppendText(AppendText(text.Append('s'), k), v);
            foreach (var (k, v) in r.Filenames)
                AppendText(AppendText(text.Append('p'), k), v);
            foreach (var (list, refs) in r.References)
            {
                foreach (var x in refs)
                {
                    AppendText(AppendText(text.Append('r'), list), x.TargetStringId)
                        .Append(x.Value0.ToString(CultureInfo.InvariantCulture)).Append(';')
                        .Append(x.Value1.ToString(CultureInfo.InvariantCulture)).Append(';')
                        .Append(x.Value2.ToString(CultureInfo.InvariantCulture)).Append(';');
                }
            }

            foreach (var x in r.Instances)
            {
                var (p, q) = (x.Position, x.Rotation);
                AppendText(AppendText(AppendText(text.Append('n'), x.Id), x.Target), FloatBits(p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W))
                    .Append(x.States.Count.ToString(CultureInfo.InvariantCulture)).Append(';');
                foreach (string state in x.States)
                    AppendText(text, state);
            }
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));
        return $"data phase {modId} {Convert.ToHexString(hash)}";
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
        var westWorker = MakeRace(VanillaHiveWorkerId, "Hive Worker Drone", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false, noShoes: true);
        westWorker.References["special food"] = [new FcsReference(HumanTeethId, 0, 0, 0), new FcsReference(FoulRawMeatId, 0, 0, 0), new FcsReference(RawMeatId, 0, 0, 0)];
        mod.Records.Add(westWorker);

        var westSoldier = MakeRace(VanillaHiveSoldierId, "Hive Soldier Drone", playable: true, weatherImmunity: 2, hungerRate: 0.6f, isRobot: false, noShoes: true);
        westSoldier.Bools["no hats"] = true;
        westSoldier.References["special food"] = [new FcsReference(FoulRawMeatId, 0, 0, 0), new FcsReference(RawMeatId, 0, 0, 0), new FcsReference(HumanTeethId, 0, 0, 0)];
        mod.Records.Add(westSoldier);

        var westPrince = MakeRace(VanillaHivePrinceId, "Hive Prince", playable: true, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false, noShoes: true);
        westPrince.References["special food"] = [new FcsReference(RawMeatId, 0, 0, 0)];
        mod.Records.Add(westPrince);

        // Vanilla NPC Hivers (non-playable)
        var vanillaQueen = MakeRace(HiverRaceRegistry.VanillaHiveQueenId, "Hive Queen", playable: false, weatherImmunity: 2, hungerRate: 0f, isRobot: true, noShoes: true);
        vanillaQueen.Bools["no hats"] = true;
        mod.Records.Add(vanillaQueen);

        var southWorker = MakeRace(HiverRaceRegistry.VanillaSouthernWorkerId, "Hive Worker Drone South", playable: false, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false, noShoes: true);
        southWorker.References["special food"] = [new FcsReference(FoulRawMeatId, 0, 0, 0), new FcsReference(RawMeatId, 0, 0, 0)];
        mod.Records.Add(southWorker);

        var southSoldier = MakeRace(HiverRaceRegistry.VanillaSouthernSoldierId, "Hive Soldier Drone South", playable: false, weatherImmunity: 2, hungerRate: 0.6f, isRobot: false, noShoes: true);
        southSoldier.Bools["no hats"] = true;
        southSoldier.References["special food"] = [new FcsReference(FoulRawMeatId, 0, 0, 0), new FcsReference(RawMeatId, 0, 0, 0)];
        mod.Records.Add(southSoldier);

        var southPrince = MakeRace(HiverRaceRegistry.VanillaSouthernPrinceId, "Hive Prince South", playable: false, weatherImmunity: 2, hungerRate: 0.5f, isRobot: false, noShoes: true);
        southPrince.References["special food"] = [new FcsReference(RawMeatId, 0, 0, 0)];
        mod.Records.Add(southPrince);
        mod.Records.Add(MakeRace(HiverRaceRegistry.VanillaDeadhiveWorkerId, "Hive Worker Drone", playable: false, weatherImmunity: 0, hungerRate: 0.5f, isRobot: false, noShoes: true));
        var deadSoldier = MakeRace(HiverRaceRegistry.VanillaDeadhiveSoldierId, "Hive Soldier Drone", playable: false, weatherImmunity: 0, hungerRate: 0.6f, isRobot: false, noShoes: true);
        deadSoldier.Bools["no hats"] = true;
        mod.Records.Add(deadSoldier);
        var deadhivePrince = MakeRace(HiverRaceRegistry.VanillaDeadhivePrinceId, "Hive Prince", playable: false, weatherImmunity: 0, hungerRate: 0.5f, isRobot: false, noShoes: true);
        deadhivePrince.Ints["blood colour"] = 14990386;
        deadhivePrince.Ints["blood horizontal"] = 1;
        deadhivePrince.Floats["blood vertical"] = 0.15f;
        mod.Records.Add(deadhivePrince);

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

        // Vanilla equipment: Hive shirts (slot 8 whitelist) + Human shirt/helmet (slot 8 / slot 3 exclude)
        foreach (string shirtId in new[] { HiveShirt1Id, HiveShirt2Id, HiveShirt3Id, HiveShirt4Id })
        {
            var shirt = new FcsRecord { StringId = shirtId, RecordType = FcsRecordType.Armour, Name = "Hive Shirt" };
            shirt.Ints["slot"] = 8;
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
        humanShirt.Ints["slot"] = 8;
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
        humanHelmet.Ints["slot"] = 3;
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
        var mod = new FcsFile { Author = "Garden Goblin", Description = "Synthetic PH direct-base mod", NextId = 80 };

        // Explicit Queens mirror production PlayableHivers.mod (complete with heads, blood, no shirts, and
        // combat anatomy so HiverRaceData exercises its real production non-backfill path by default).
        foreach (var (queenId, queenName) in new[]
        {
            (HiverRaceRegistry.WesternQueenId, "Hive Queen"),
            (HiverRaceRegistry.SouthernQueenId, "Southern Hive Queen"),
            (HiverRaceRegistry.DeadhiveQueenId, "Deadhive Queen"),
        })
        {
            var queen = MakeRace(queenId, queenName, playable: true, weatherImmunity: 2, hungerRate: 3f, isRobot: false, noShoes: true);
            queen.Bools["no hats"] = true;
            queen.Bools["no shirts"] = true;
            queen.Ints["blood colour"] = queenId == HiverRaceRegistry.DeadhiveQueenId ? 14990386 : 8388608;
            queen.Ints["blood horizontal"] = 1;
            queen.Floats["blood vertical"] = 0.15f;
            queen.Floats["min blood"] = 50f;
            queen.Floats["max blood"] = 50f;
            queen.References["heads male"] = [new FcsReference("57337-Newwworld.mod", 0, 0, 0)];
            queen.References["heads female"] = [new FcsReference("57337-Newwworld.mod", 0, 0, 0)];
            queen.References["combat anatomy"] =
            [
                new FcsReference("32-gamedata.quack", 200, 100, 0),
                new FcsReference("101-gamedata.quack", 200, 100, 0),
            ];
            queen.References["special food"] = [new FcsReference(RawMeatId, 0, 0, 0)];
            mod.Records.Add(queen);
        }

        foreach (var (vanillaId, vanillaName, extraFoods) in new (string Id, string Name, string[] ExtraFoods)[]
        {
            (HiverRaceRegistry.VanillaSouthernWorkerId, "Hive Worker Drone South", [HumanTeethId]),
            (HiverRaceRegistry.VanillaSouthernSoldierId, "Hive Soldier Drone South", [HumanTeethId]),
            (HiverRaceRegistry.VanillaSouthernPrinceId, "Hive Prince South", []),
            (HiverRaceRegistry.VanillaDeadhiveWorkerId, "Hive Worker Drone", [FoulRawMeatId, RawMeatId, HumanTeethId]),
            (HiverRaceRegistry.VanillaDeadhiveSoldierId, "Hive Soldier Drone", [FoulRawMeatId, RawMeatId, HumanTeethId]),
            (HiverRaceRegistry.VanillaDeadhivePrinceId, "Hive Prince", [RawMeatId]),
        })
        {
            var unlock = new FcsRecord { StringId = vanillaId, RecordType = FcsRecordType.Race, Name = vanillaName, Flags = 1 };
            unlock.Bools["playable"] = true;
            if (extraFoods.Length > 0)
            {
                unlock.References["special food"] = [.. extraFoods.Select(static id => new FcsReference(id, 0, 0, 0))];
            }
            mod.Records.Add(unlock);
        }

        var westernMerge = new FcsRecord { StringId = WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive", Flags = 1 };
        westernMerge.References["races"] = [new FcsReference(HiverRaceRegistry.WesternQueenId, 0, 0, 0)];
        mod.Records.Add(westernMerge);

        var southernMerge = new FcsRecord { StringId = SouthernHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Southern Hive", Flags = 1 };
        southernMerge.References["races"] =
        [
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

        var fogPrinceStart = new FcsRecord { StringId = "81-PlayableHivers.mod", RecordType = FcsRecordType.NewGameStartoff, Name = "Fog Prince" };
        fogPrinceStart.References["force race"] =
        [
            new FcsReference(HiverRaceRegistry.DeadhiveWorkerId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveSoldierId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhivePrinceId, 0, 0, 0),
            new FcsReference(HiverRaceRegistry.DeadhiveQueenId, 0, 0, 0),
        ];
        mod.Records.Add(fogPrinceStart);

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

    static FcsRecord MakeRace(string id, string name, bool playable, int weatherImmunity, float hungerRate, bool isRobot, bool noShoes = false)
    {
        var r = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        r.Bools["playable"] = playable;
        r.Bools["is robot"] = isRobot;
        if (noShoes)
            r.Bools["no shoes"] = true;
        r.Ints["weather immunity0"] = weatherImmunity;
        r.Floats["hunger rate"] = hungerRate;
        r.Filenames["editor limits"] = "data/character/hive.limits";
        r.Filenames["male mesh"] = "data/character/meshes/hiver.mesh";
        return r;
    }

    public void Dispose()
    {
        HiveLineageRegistry.ResetRuntime();
        HiveCreationAndStartsRuntime.Reset();
        SavedHiverRecoveryRuntime.Bind(null);
        SavedHiverRecoveryRuntime.ResetPendingCountForTests();
        try
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

internal sealed record CompatRunResult(
    IReadOnlyList<string> Logs,
    IReadOnlyList<string> Errors,
    IReadOnlyDictionary<string, FcsRecord> Edits,
    IReadOnlyDictionary<string, FcsRecord> Added,
    IReadOnlyList<GameDataIssue>? NewIssues = null);
