using System.Numerics;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Items;
using Meitou.Simulation.Network;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using Meitou.Simulation.Replication;
using PlayableHivers.Compatibility;
using PlayableHivers.Packaging;
using PlayableHivers.Tests.Compatibility;
using PlayableHivers.Tests.Harness;

namespace PlayableHivers.Tests.Multiplayer;

/// <summary>
/// Zero-install <see cref="IAppearanceSource"/> wrapping Meitou's <see cref="GeneratedAppearances"/> and forwarding
/// the <see cref="IAppearanceSource"/> methods, falling back to <see cref="CharacterAppearance.Build"/> on synthetic characters
/// without a DB <c>CHARACTER</c> record and catching missing mesh files cleanly.
/// </summary>
internal sealed class SyntheticAppearanceSource(GameDatabase db) : IAppearanceSource
{
    readonly GameDatabase _db = db;
    readonly GeneratedAppearances _inner = new(db, string.Empty);

    public CharacterAppearance? Create(string recordId, string? factionId, int seed) =>
        _inner.Create(recordId, factionId, seed);

    public CharacterAppearance? Create(string recordId, string? factionId, int seed, string? templateId) =>
        _inner.Create(recordId, factionId, seed, templateId);

    public CharacterAppearance? Create(string recordId, string? factionId, int seed, string? templateId, string? raceId) =>
        _inner.Create(recordId, factionId, seed, templateId, raceId);

    public CharacterAppearance? Create(string recordId, string? factionId, int seed, string? templateId, SpawnOptions? options) =>
        _inner.Create(recordId, factionId, seed, templateId, options);

    public CharacterAppearance? Create(string recordId, Loadout loadout) =>
        Create(recordId, loadout, shaved: null);

    public CharacterAppearance? Create(string recordId, Loadout loadout, bool? shaved)
    {
        if (!string.IsNullOrEmpty(recordId) && _db.Find(recordId) is not null)
        {
            var built = _inner.Create(recordId, loadout, shaved);
            if (built is not null)
                return built;
        }

        if (loadout.Race is { StringId: { Length: > 0 } raceId })
        {
            try
            {
                return CharacterAppearance.Build(_db, string.Empty, raceId, new CharacterOptions { Loadout = loadout, Shaved = shaved });
            }
            catch (Exception e) when (e is IOException or FcsFormatException or KeyNotFoundException or InvalidDataException or UnauthorizedAccessException)
            {
                return new CharacterAppearance
                {
                    Race = loadout.Race,
                };
            }
        }

        return null;
    }

    public CharacterAppearance? CreateAnimal(string recordId, string? backpackId) =>
        _inner.CreateAnimal(recordId, backpackId);

    public string? RandomName(bool female, ulong roll) =>
        _inner.RandomName(female, roll);

    public FcsRecord? Sanitize(FcsRecord proposed, GameRecord race) =>
        _inner.Sanitize(proposed, race);
}

/// <summary>
/// Builds a rich, self-contained synthetic <see cref="GameDatabase"/> with non-zero <c>Factions[0].Index</c>,
/// exact production NPC Hive/Tech Hunter/Town Guard faction IDs, full <c>LOCATIONAL_DAMAGE</c>, all 9 base Hiver
/// races, vanilla starts, raw foods, dialogue packages/lines, distinct placed towns, and real
/// <see cref="PlayableHiversModBuilder.Build"/> records processed through <see cref="CompatTestHarness.RunDataPhase"/>.
/// </summary>
internal static class MultiplayerPopulationFixtures
{
    internal const string PlayerFactionId = "204-gamedata.base";
    internal const string TownGuardsFactionId = "town-guards-faction";
    internal const string AlliedFactionId = "allied-npc-faction";
    internal const string TechHuntersFactionId = "1233-gamedata.base";
    internal const string HumanStartId = "test-human-start";
    internal const string CompetingQueenStartId = "test-competing-queen-start";
    internal const string HumanLeaderCharId = "test-human-leader-char";
    internal const string DumbHiverCharId = "test-dumb-hiver-char";
    internal const string WildFogmanCharId = "test-wild-fogman-char";
    internal const string WildFogmanSeeEnemyDialogueId = "test-fogman-see-enemy-dlg";
    internal const string Town1Id = "40631-Newwworld.mod";
    internal const string Town2Id = "200-gamedata.base";

    internal static readonly Vector3 Town1Position = new(-20000f, 0f, -10000f);
    internal static readonly Vector3 Town2Position = new(-30000f, 0f, -10000f);

    static readonly (string Id, string Name, int BodyPartType, bool Death, int CollapsePart, bool Severance)[] LocationalParts =
    [
        ("101-gamedata.quack", "Head", 3, true, 0, false),
        ("29-gamedata.quack", "Chest", 0, true, 0, false),
        ("100-gamedata.quack", "Stomach", 0, true, 0, false),
        ("31-gamedata.quack", "Left Arm", 2, false, 4, true),
        ("28-gamedata.quack", "Right Arm", 2, false, 2, true),
        ("30-gamedata.quack", "Left Leg", 1, false, 0x20, true),
        ("32-gamedata.quack", "Right Leg", 1, false, 0x10, true),
    ];

    internal static List<TownPlacement> DefaultPlacements =>
    [
        new("town-1", Town1Id, Town1Position, StateId: null),
        new("town-2", Town2Id, Town2Position, StateId: null),
    ];

    internal static GameDatabase BuildSyntheticDatabase(
        Action<FcsFile>? configureBase = null,
        params (string ModName, FcsFile File)[] extraMods)
    {
        var baseFile = new FcsFile();
        SeedBaseRecords(baseFile);
        configureBase?.Invoke(baseFile);

        var phFile = PlayableHiversModBuilder.Build();
        var entries = new List<(string ModName, FcsFile File)>(2 + extraMods.Length)
        {
            ("gamedata.base", baseFile),
            ("PlayableHivers.mod", phFile),
        };
        entries.AddRange(extraMods);

        using var harness = new CompatTestHarness();
        var db = harness.Load([.. entries]);
        var run = CompatTestHarness.RunDataPhase(db);
        if (run.Errors.Count > 0)
            throw new InvalidOperationException($"CompatTestHarness.RunDataPhase failed: {string.Join("; ", run.Errors)}");

        return db;
    }

    static void SeedBaseRecords(FcsFile file)
    {
        // Insert NPC factions BEFORE 204-gamedata.base so Factions[0].Index > 0 (matching real Kenshi).
        var townGuards = new FcsRecord { Id = 1, StringId = TownGuardsFactionId, RecordType = FcsRecordType.Faction, Name = "Town Guards" };
        townGuards.Ints["fundamental type"] = (int)FundamentalType.LawEnforcement;
        townGuards.Bools["offers bounties"] = true;
        townGuards.References["relations"] = [new FcsReference(PlayerFactionId, 0, 0, 0)];
        file.Records.Add(townGuards);

        var alliedNpc = new FcsRecord { Id = 2, StringId = AlliedFactionId, RecordType = FcsRecordType.Faction, Name = "Allied Faction" };
        alliedNpc.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
        alliedNpc.References["relations"] = [new FcsReference(PlayerFactionId, 75, 0, 0)];
        file.Records.Add(alliedNpc);

        var techHunters = new FcsRecord { Id = 3, StringId = TechHuntersFactionId, RecordType = FcsRecordType.Faction, Name = "Tech Hunters" };
        techHunters.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
        techHunters.Bools["offers bounties"] = false;
        techHunters.References["relations"] = [new FcsReference(PlayerFactionId, 0, 0, 0)];
        file.Records.Add(techHunters);

        var deadhiveNpc = new FcsRecord { Id = 4, StringId = FogmenRaces.DeadhiveFactionId, RecordType = FcsRecordType.Faction, Name = "Deadhive" };
        deadhiveNpc.Ints["fundamental type"] = (int)FundamentalType.Bandit;
        deadhiveNpc.References["relations"] = [new FcsReference(PlayerFactionId, -100, 0, 0)];
        file.Records.Add(deadhiveNpc);

        var westernNpc = new FcsRecord { Id = 5, StringId = HiveLineageRegistry.WesternHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Western Hive" };
        westernNpc.Ints["fundamental type"] = (int)FundamentalType.Trader;
        westernNpc.References["relations"] = [new FcsReference(PlayerFactionId, 0, 0, 0)];
        file.Records.Add(westernNpc);

        var southernNpc = new FcsRecord { Id = 6, StringId = HiveLineageRegistry.SouthernHiveFactionId, RecordType = FcsRecordType.Faction, Name = "Southern Hive" };
        southernNpc.Ints["fundamental type"] = (int)FundamentalType.Bandit;
        southernNpc.References["relations"] = [new FcsReference(PlayerFactionId, -100, 0, 0)];
        file.Records.Add(southernNpc);

        var playerFaction = new FcsRecord { Id = 7, StringId = PlayerFactionId, RecordType = FcsRecordType.Faction, Name = "Nameless" };
        playerFaction.Ints["fundamental type"] = (int)FundamentalType.Adventurer;
        file.Records.Add(playerFaction);

        // Vanilla 7 LOCATIONAL_DAMAGE records
        var anatomyRefs = new List<FcsReference>(LocationalParts.Length);
        foreach (var part in LocationalParts)
        {
            var rec = new FcsRecord { StringId = part.Id, RecordType = FcsRecordType.LocationalDamage, Name = part.Name };
            rec.Ints["body part type"] = part.BodyPartType;
            rec.Bools["death"] = part.Death;
            rec.Ints["collapse part"] = part.CollapsePart;
            rec.Bools["severance"] = part.Severance;
            file.Records.Add(rec);
            anatomyRefs.Add(new FcsReference(part.Id, 100, 100, 0));
        }

        // All 9 base Hiver RACEs + 57335-Newwworld.mod + base Greenlander 17-gamedata.quack
        AddRace(file, "18960-gamedata.base", "Hive Worker Drone", anatomyRefs, isHiver: true, weatherImmunity: 2, bloodColour: 8388608);
        AddRace(file, "18961-gamedata.base", "Hive Soldier Drone", anatomyRefs, isHiver: true, bloodColour: 8388608);
        AddRace(file, "5346-stick_people.mod", "Hive Prince", anatomyRefs, isHiver: true, bloodColour: 8388608);
        AddRace(file, "57770-Newwworld.mod", "Southern Hive Prince", anatomyRefs, isHiver: true, bloodColour: 8388608);
        AddRace(file, "57771-Newwworld.mod", "Southern Hive Soldier", anatomyRefs, isHiver: true, bloodColour: 8388608);
        AddRace(file, "57772-Newwworld.mod", "Southern Hive Worker", anatomyRefs, isHiver: true, bloodColour: 8388608);
        AddRace(file, "42027-rebirth.mod", "Fogman", anatomyRefs, isHiver: true, bloodColour: 14990386);
        AddRace(file, "42031-rebirth.mod", "Fog Heavy", anatomyRefs, isHiver: true, bloodColour: 14990386);
        AddRace(file, "18915-small_changes_otto.mod", "Fog Prince", anatomyRefs, isHiver: true, bloodColour: 14990386);
        AddRace(file, "57335-Newwworld.mod", "Hive Queen", anatomyRefs, isHiver: true, bloodColour: 8388608);
        AddRace(file, CompatTestHarness.VanillaGreenlanderId, "Greenlander", anatomyRefs, isHiver: false, bloodColour: 0xCC1111);

        // Vanilla RACE_GROUPs
        var westernGroup = new FcsRecord { StringId = CompatTestHarness.WesternHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive" };
        westernGroup.References["races"] =
        [
            new FcsReference("18960-gamedata.base", 1, 0, 0),
            new FcsReference("18961-gamedata.base", 1, 0, 0),
            new FcsReference("5346-stick_people.mod", 1, 0, 0),
        ];
        file.Records.Add(westernGroup);

        var southernGroup = new FcsRecord { StringId = CompatTestHarness.SouthernHiveGroupId, RecordType = FcsRecordType.RaceGroup, Name = "Hive South" };
        southernGroup.References["races"] =
        [
            new FcsReference("57770-Newwworld.mod", 1, 0, 0),
            new FcsReference("57771-Newwworld.mod", 1, 0, 0),
            new FcsReference("57772-Newwworld.mod", 1, 0, 0),
        ];
        file.Records.Add(southernGroup);

        var humanGroup = new FcsRecord { StringId = "human-race-group", RecordType = FcsRecordType.RaceGroup, Name = "Human" };
        humanGroup.References["races"] = [new FcsReference(CompatTestHarness.VanillaGreenlanderId, 1, 0, 0)];
        file.Records.Add(humanGroup);

        // Vanilla Buildings & Raw Food items
        file.Records.Add(new FcsRecord { StringId = "40599-Newwworld.mod", RecordType = FcsRecordType.Building, Name = "Hive Hut" });
        file.Records.Add(new FcsRecord { StringId = "62859-Newwworld.mod", RecordType = FcsRecordType.Building, Name = "Hive Longhouse" });
        foreach (string foodId in new[] { CompatTestHarness.RawMeatId, CompatTestHarness.FoulRawMeatId, CompatTestHarness.HumanTeethId })
        {
            var food = new FcsRecord { StringId = foodId, RecordType = FcsRecordType.Item, Name = foodId };
            food.Ints["item function"] = 15;
            file.Records.Add(food);
        }

        // Base dialogue: 42043-rebirth.mod (Deadhive package + event 66 EV_I_SEE_ENEMY_PLAYER) & 42044/42045 eating sounds
        var seeEnemyLine = new FcsRecord { StringId = "test-fogman-see-enemy-line", RecordType = FcsRecordType.DialogueLine, Name = "Wreee" };
        seeEnemyLine.Ints["speaker"] = 0;
        seeEnemyLine.Floats["chance permanent"] = 100f;
        seeEnemyLine.Floats["chance temporary"] = 100f;
        seeEnemyLine.Strings["text0"] = "Wreee!";
        file.Records.Add(seeEnemyLine);

        var seeEnemyDlg = new FcsRecord { StringId = WildFogmanSeeEnemyDialogueId, RecordType = FcsRecordType.Dialogue, Name = "Fogman See Enemy" };
        seeEnemyDlg.Bools["monologue"] = true;
        seeEnemyDlg.Floats["chance permanent"] = 100f;
        seeEnemyDlg.Floats["chance temporary"] = 100f;
        seeEnemyDlg.References["lines"] = [new FcsReference(seeEnemyLine.StringId, 0, 0, 0)];
        file.Records.Add(seeEnemyDlg);

        var deadhivePkg = new FcsRecord { StringId = "42043-rebirth.mod", RecordType = FcsRecordType.DialoguePackage, Name = "Deadhive Dialogue" };
        deadhivePkg.References["dialogs"] = [new FcsReference(seeEnemyDlg.StringId, 66, 0, 0)];
        file.Records.Add(deadhivePkg);

        var eatLine = new FcsRecord { StringId = "42045-rebirth.mod", RecordType = FcsRecordType.DialogueLine, Name = "Chomp" };
        eatLine.Ints["speaker"] = 0;
        eatLine.Floats["chance permanent"] = 100f;
        eatLine.Floats["chance temporary"] = 100f;
        eatLine.Strings["text0"] = "*chomp*";
        file.Records.Add(eatLine);

        var eatDlg = new FcsRecord { StringId = "42044-rebirth.mod", RecordType = FcsRecordType.Dialogue, Name = "Eating Sounds" };
        eatDlg.Bools["monologue"] = true;
        eatDlg.Floats["chance permanent"] = 100f;
        eatDlg.Floats["chance temporary"] = 100f;
        eatDlg.References["lines"] = [new FcsReference(eatLine.StringId, 0, 0, 0)];
        file.Records.Add(eatDlg);

        // CHARACTER templates (never point SQUAD_TEMPLATE leader directly at a RACE!)
        var hiveWorkerChar = new FcsRecord { StringId = "test-hive-worker-char", RecordType = FcsRecordType.Character, Name = "Hiver" };
        hiveWorkerChar.References["race"] = [new FcsReference("18960-gamedata.base", 1, 0, 0)];
        file.Records.Add(hiveWorkerChar);

        var humanLeaderChar = new FcsRecord { StringId = HumanLeaderCharId, RecordType = FcsRecordType.Character, Name = "Human" };
        humanLeaderChar.References["race"] = [new FcsReference(CompatTestHarness.VanillaGreenlanderId, 1, 0, 0)];
        file.Records.Add(humanLeaderChar);

        var dumbHiverChar = new FcsRecord { StringId = DumbHiverCharId, RecordType = FcsRecordType.Character, Name = "Dumb Hiver" };
        dumbHiverChar.Bools["dumb"] = true;
        dumbHiverChar.References["race"] = [new FcsReference("18960-gamedata.base", 1, 0, 0)];
        file.Records.Add(dumbHiverChar);

        var wildFogmanChar = new FcsRecord { StringId = WildFogmanCharId, RecordType = FcsRecordType.Character, Name = "Wild Fogman" };
        wildFogmanChar.References["race"] = [new FcsReference("42027-rebirth.mod", 1, 0, 0)];
        wildFogmanChar.References["dialogue package"] = [new FcsReference(deadhivePkg.StringId, 0, 0, 0)];
        file.Records.Add(wildFogmanChar);

        var competingQueenChar = new FcsRecord { StringId = "test-competing-queen-char", RecordType = FcsRecordType.Character, Name = "Competing Queen" };
        competingQueenChar.References["race"] = [new FcsReference("57335-Newwworld.mod", 1, 0, 0)];
        file.Records.Add(competingQueenChar);

        // SQUAD_TEMPLATEs & starts
        var hiveExileSq = new FcsRecord { StringId = "test-hive-exile-sq", RecordType = FcsRecordType.SquadTemplate, Name = "Hive Exile Squad" };
        hiveExileSq.References["leader"] = [new FcsReference(hiveWorkerChar.StringId, 1, 0, 0)];
        file.Records.Add(hiveExileSq);

        var hiveExileStart = new FcsRecord { StringId = CompatTestHarness.HiveExileStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "The Hive Exile" };
        hiveExileStart.References["squad"] = [new FcsReference(hiveExileSq.StringId, 1, 0, 0)];
        hiveExileStart.References["faction"] = [new FcsReference(PlayerFactionId, 0, 0, 0)];
        hiveExileStart.References["force race"] =
        [
            new FcsReference("18960-gamedata.base", 0, 0, 0),
            new FcsReference("18961-gamedata.base", 0, 0, 0),
            new FcsReference("5346-stick_people.mod", 0, 0, 0),
        ];
        file.Records.Add(hiveExileStart);

        var wandererSq = new FcsRecord { StringId = "45550-gamedata.base", RecordType = FcsRecordType.SquadTemplate, Name = "Wanderer Squad" };
        wandererSq.References["leader"] = [new FcsReference(humanLeaderChar.StringId, 1, 0, 0)];
        file.Records.Add(wandererSq);

        // Human start with EMPTY force race so CreationRaces allows Human -> Hiver EditCharacter(EditKind.Creation)
        var humanStart = new FcsRecord { StringId = HumanStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "Test Human" };
        humanStart.References["squad"] = [new FcsReference(wandererSq.StringId, 1, 0, 0)];
        humanStart.References["faction"] = [new FcsReference(PlayerFactionId, 0, 0, 0)];
        file.Records.Add(humanStart);

        var competingQueenSq = new FcsRecord { StringId = "test-competing-queen-sq", RecordType = FcsRecordType.SquadTemplate, Name = "Competing Queen Squad" };
        competingQueenSq.References["leader"] = [new FcsReference(competingQueenChar.StringId, 1, 0, 0)];
        file.Records.Add(competingQueenSq);

        var competingQueenStart = new FcsRecord { StringId = CompetingQueenStartId, RecordType = FcsRecordType.NewGameStartoff, Name = "Test Competing Queen" };
        competingQueenStart.References["squad"] = [new FcsReference(competingQueenSq.StringId, 1, 0, 0)];
        competingQueenStart.References["faction"] = [new FcsReference(PlayerFactionId, 0, 0, 0)];
        file.Records.Add(competingQueenStart);

        // Distinct placed TownType.Town towns
        var town1 = new FcsRecord { StringId = Town1Id, RecordType = FcsRecordType.Town, Name = "Waystation" };
        town1.Ints["type"] = (int)TownType.Town;
        town1.References["faction"] = [new FcsReference(TownGuardsFactionId, 0, 0, 0)];
        file.Records.Add(town1);

        var town2 = new FcsRecord { StringId = Town2Id, RecordType = FcsRecordType.Town, Name = "The Hub" };
        town2.Ints["type"] = (int)TownType.Town;
        town2.References["faction"] = [new FcsReference(TownGuardsFactionId, 0, 0, 0)];
        file.Records.Add(town2);
    }

    internal static void AddRace(
        FcsFile file,
        string id,
        string name,
        IReadOnlyList<FcsReference> anatomyRefs,
        bool isHiver,
        int weatherImmunity = 0,
        int bloodColour = 0xCC1111)
    {
        var race = new FcsRecord { StringId = id, RecordType = FcsRecordType.Race, Name = name };
        race.Bools["playable"] = true;
        race.Bools["single gender"] = isHiver;
        race.Floats["bleed rate"] = 1.0f;
        race.Ints["blood colour"] = bloodColour;
        if (weatherImmunity != 0)
            race.Ints["weather immunity0"] = weatherImmunity;
        race.Filenames["editor limits"] = "test_limits.xml";
        race.Filenames["male mesh"] = "human_male.mesh";
        race.References["combat anatomy"] = [.. anatomyRefs];
        file.Records.Add(race);
    }
}

/// <summary>
/// Faithful per-seat client replica decoder mirroring <c>FanOut.cs</c> (<c>_hasGlobal</c>,
/// <c>_baselineFaction</c>, <c>_baselineSeat</c>, <c>_epoch</c>, <c>_heldZones</c>, <c>_zonesStale</c>,
/// <c>OwnZones</c> union, <c>ZoneLeave</c>, non-empty segment guards, <see cref="ReplicaAssembler"/>, and
/// <c>ModExtras</c> decode-cache tracking).
/// </summary>
internal sealed class ReplicatedSeatClient
{
    readonly ReplicaAssembler _assembler;
    readonly HashSet<int> _heldZones = [];
    bool _hasGlobal;
    int _baselineFaction = -1;
    int _baselineSeat = -1;
    int _epoch = -1;
    ReplicationSend? _lastSend;
    bool _zonesStale;
    IReadOnlyList<ModExtraBlob>? _lastModExtras;

    internal ReplicatedSeatClient(int seatId, GameDatabase db)
    {
        if (seatId < 1)
            throw new ArgumentOutOfRangeException(nameof(seatId), "Replicated clients require seat.Id >= 1.");

        SeatId = seatId;
        _assembler = new ReplicaAssembler(seatId, new DatabaseRecords(db));
    }

    internal int SeatId { get; }
    internal int DecodeCount { get; private set; }
    internal WorldSnapshot? Snapshot => _assembler.Current;
    internal WorldSnapshot? LastSnapshot { get; private set; }
    internal IReadOnlyList<object> DecodedExtras { get; private set; } = [];
    internal IReadOnlyList<ModExtraBlob>? LastModExtras => _lastModExtras;

    internal WorldSnapshot Apply(
        World world,
        ReplicationSend send,
        ReplicationSend? previousServerSend,
        ModSnapshotExtras extras,
        HashSet<int>? extraZones = null)
    {
        var seat = world.Players.Seats.First(s => s.Id == SeatId);
        int faction = seat.Faction.Index;

        if (send.Epoch != _epoch)
        {
            _hasGlobal = false;
            _baselineFaction = -1;
            _baselineSeat = -1;
            _heldZones.Clear();
            _zonesStale = false;
        }
        else if (!ReferenceEquals(previousServerSend, _lastSend))
        {
            _hasGlobal = false;
            _baselineFaction = -1;
            _baselineSeat = -1;
            _zonesStale = true;
        }

        var writer = new WireWriter();
        ReplicationFrame.WriteHeader(writer, send.Epoch, send.Tick);

        if (!_hasGlobal)
        {
            var payload = send.GlobalKeyframe();
            if (!payload.IsEmpty)
            {
                ReplicationFrame.WriteSegment(writer, new FrameSegment(SegmentKind.Global, 0, true, payload));
                _hasGlobal = true;
            }
        }
        else
        {
            var payload = send.Global();
            if (!payload.IsEmpty)
                ReplicationFrame.WriteSegment(writer, new FrameSegment(SegmentKind.Global, 0, false, payload));
        }

        if (faction >= 0)
        {
            bool keyframe = _baselineFaction != faction;
            var payload = keyframe ? send.FactionKeyframe(faction) : send.Faction(faction);
            if (!payload.IsEmpty)
            {
                ReplicationFrame.WriteSegment(writer, new FrameSegment(SegmentKind.Faction, faction, keyframe, payload));
                _baselineFaction = faction;
            }
        }

        {
            bool keyframe = _baselineSeat != SeatId;
            var payload = keyframe ? send.SeatKeyframe(SeatId) : send.Seat(SeatId);
            if (!payload.IsEmpty)
            {
                ReplicationFrame.WriteSegment(writer, new FrameSegment(SegmentKind.Seat, SeatId, keyframe, payload));
                _baselineSeat = SeatId;
            }
        }

        var wanted = new HashSet<int>();
        if (extraZones is not null)
            wanted.UnionWith(extraZones);
        wanted.UnionWith(send.OwnZones(faction));

        foreach (int held in _heldZones.ToArray())
        {
            if (!wanted.Contains(held) || !send.Zones.Contains(held))
            {
                _heldZones.Remove(held);
                ReplicationFrame.WriteSegment(writer, new FrameSegment(SegmentKind.ZoneLeave, held, false, ReadOnlyMemory<byte>.Empty));
            }
        }

        foreach (int z in wanted)
        {
            if (!send.Zones.Contains(z))
                continue;

            bool isNew = !_heldZones.Contains(z);
            bool keyframe = isNew || _zonesStale;
            var payload = keyframe ? send.ZoneKeyframe(z) : send.ZoneDelta(z);
            if (!payload.IsEmpty)
            {
                ReplicationFrame.WriteSegment(writer, new FrameSegment(SegmentKind.Zone, z, keyframe, payload));
                _heldZones.Add(z);
            }
        }

        _zonesStale = false;
        _epoch = send.Epoch;
        _lastSend = send;

        _assembler.Apply(writer.Written);
        var snap = _assembler.Current!;
        if (!ReferenceEquals(snap.ModExtras, _lastModExtras))
        {
            DecodedExtras = snap.ModExtras.Count == 0 ? [] : extras.Decode(snap.ModExtras).ToArray();
            _lastModExtras = snap.ModExtras;
            DecodeCount++;
        }

        LastSnapshot = snap with { Extras = DecodedExtras };
        return LastSnapshot;
    }

    internal T? GetExtra<T>() where T : class =>
        DecodedExtras.OfType<T>().FirstOrDefault();
}

/// <summary>
/// Full authoritative multiplayer server harness wired with <see cref="StandardSystems.Build"/>,
/// <c>SynchronousPaths</c>, all 6 Playable Hivers systems at exact production anchors, all 8 runtime
/// <c>Bind</c> calls, <see cref="CommandWire"/> / <see cref="CommandGate"/>, and per-seat
/// <see cref="ReplicatedSeatClient"/> replication.
/// </summary>
internal sealed class MultiplayerTestServer : IDisposable
{
    readonly bool _resetSharedStateOnDispose;
    readonly Dictionary<int, ReplicatedSeatClient> _clients = [];
    int _seatSeq;
    ReplicationSend? _previousServerSend;

    internal GameDatabase Db { get; }
    internal PopulationData PopulationData { get; }
    internal World World { get; }
    internal StandardSystemSet Systems { get; }
    internal SimulationExtensions Extensions { get; }
    internal CommandWire CommandWire { get; }
    internal CommandGate CommandGate { get; }
    internal SettingsBridge Bridge { get; }
    internal HiveSettings Settings { get; }
    internal PlayableHiversTranslator Translator { get; }
    internal OffspringHub Offspring { get; }
    internal ReplicationSend? LastServerSend => _previousServerSend;

    internal List<string> Logs { get; } = [];

    internal BirthSystem Birth => World.SystemOf<BirthSystem>()!;
    internal FogmenFeedSystem Feed => World.SystemOf<FogmenFeedSystem>()!;
    internal FogmenRecognitionSystem Recognition => World.SystemOf<FogmenRecognitionSystem>()!;
    internal HiverModifierSystem Modifiers => World.SystemOf<HiverModifierSystem>()!;
    internal HiverCompatNormalizationSystem Normalizer => World.SystemOf<HiverCompatNormalizationSystem>()!;
    internal HiveTalkOrderTaker TalkOrders => World.SystemOf<HiveTalkOrderTaker>()!;

    internal MultiplayerTestServer(
        GameDatabase? db = null,
        IEnumerable<TownPlacement>? placements = null,
        PlayerMode mode = PlayerMode.FreeClans,
        HiveSettings? settings = null,
        OffspringHub? offspring = null,
        bool isServer = true,
        ServerScaling? serverScaling = null,
        BodyOptions? bodyOptions = null,
        DialogueSettings? dialogueSettings = null,
        StandardParts parts = StandardParts.All,
        int threads = 1,
        int minPartitionSize = 32,
        int seed = 1337,
        string? startId = null,
        bool skipStartAndReady = false,
        bool resetSharedStateOnDispose = true,
        bool publishSnapshots = true,
        Action<SimulationExtensions>? configureExtensions = null,
        BiomeMap? biomes = null)
    {
        _resetSharedStateOnDispose = resetSharedStateOnDispose;
        Db = db ?? MultiplayerPopulationFixtures.BuildSyntheticDatabase();
        var effectivePlacements = placements ?? (db is null ? MultiplayerPopulationFixtures.DefaultPlacements : []);
        PopulationData = PopulationData.Create(
            Db,
            effectivePlacements,
            appearances: new SyntheticAppearanceSource(Db),
            biomes: biomes,
            bodyOptions: bodyOptions);

        Settings = settings ?? new HiveSettings();
        var lineages = HiveLineageRegistry.ForDatabase(Db);
        HiveLineageRegistry.BindRuntime(lineages);
        Settings.ApplyAvailability(
            lineages,
            hasQueenRetexture: QueenRetexture.IsPresent(Db),
            hasUnlockedSubraces: UnlockedSubraces.IsPresent(Db),
            hasHivesExpanded: HivesExpanded.IsPresent(Db));

        Bridge = new SettingsBridge(Settings);
        Translator = PlayableHiversTranslator.English;
        Offspring = offspring ?? new OffspringHub();

        VendorBlueprintPatch.Bind(Bridge);
        HiveCreationAndStartsRuntime.Bind(Bridge, Translator);
        FogmenAggroRuntime.Bind(Bridge, PopulationData);
        FogmenCaptiveSpareRuntime.Bind(Bridge, PopulationData);
        FogmenTalkRuntime.Bind(Bridge, Logs.Add, Translator);
        FogmenTalkRuntime.BindRelations(PopulationData.Relations);
        FogmenTradeRuntime.Bind(Bridge, PopulationData);
        FogmenFeedBloodRuntime.Bind(Bridge, Logs.Add);
        if (Settings.HivesExpandedAvailable)
            HivesExpanded.RegisterDeadhivePraetorian(Db, PlayableHiversMod.ModId);

        Extensions = new SimulationExtensions();
        Extensions.DialogueConditions[HiveDialogueConditions.WesternHiveRejectsOtherHivesCode] =
            check => HiveDialogueConditions.EvaluateWesternHiveRejectsOtherHives(Bridge, check);
        Extensions.DialogueConditions[HiveDialogueConditions.FogmanSpeakerRecruitmentCode] =
            check => HiveDialogueConditions.EvaluateFogmanSpeakerRecruitment(Bridge, Db, check);
        Extensions.DialogueConditions[HiveDialogueConditions.TargetIsHiveQueenCode] =
            check => HiveDialogueConditions.EvaluateTargetIsHiveQueen(Db, check);
        Extensions.JobTypes[FogmenFeedTypes.FeedTaskType] = FogmenFeedTypes.TaskBarCaption;
        Extensions.TaskOwners[FogmenFeedTypes.FeedTaskType] = PlayableHiversMod.ModId;
        PlayableHiversNetCodecs.RegisterCommands(Extensions.Commands.Add);
        PlayableHiversNetCodecs.RegisterSnapshotExtras(Extensions.SnapshotExtras.Add);

        Extensions.Systems.Add(new SystemFactory(
            PlayableHiversMod.ModId,
            "compat-normalize",
            SystemAnchor.AfterPart(StandardParts.Dialogue),
            build => new HiverCompatNormalizationSystem(build.Data, Logs.Add, Translator, Bridge)));
        Extensions.Systems.Add(new SystemFactory(
            PlayableHiversMod.ModId,
            "hive-talk-order",
            SystemAnchor.AfterPart(StandardParts.Player),
            build => new HiveTalkOrderTaker(build.Data, build.Find<DialogueSystem>(), Bridge)));
        Extensions.Systems.Add(new SystemFactory(
            PlayableHiversMod.ModId,
            "birth",
            SystemAnchor.AfterPart(StandardParts.Player),
            build => new BirthSystem(build.Find<PopulationSystem>(), openCharacterEditor: null, Logs.Add, Offspring, Bridge, Translator)));
        Extensions.Systems.Add(new SystemFactory(
            PlayableHiversMod.ModId,
            "player-modifiers",
            SystemAnchor.AfterPart(StandardParts.Player),
            _ => new HiverModifierSystem(Db, Bridge)));
        Extensions.Systems.Add(new SystemFactory(
            PlayableHiversMod.ModId,
            "fogmen-feed",
            SystemAnchor.AfterPart(StandardParts.Player),
            build => new FogmenFeedSystem(build.Data, Bridge, Logs.Add, translator: Translator)));
        Extensions.Systems.Add(new SystemFactory(
            PlayableHiversMod.ModId,
            "fogmen-recognition",
            SystemAnchor.AfterPart(StandardParts.Player),
            build =>
            {
                var data = build.Data ?? PopulationData;
                return new FogmenRecognitionSystem(data.Relations, build.Find<DialogueSystem>(), Bridge, data);
            }));

        configureExtensions?.Invoke(Extensions);

        var walkability = new FlatWalkability();
        var sysOptions = new StandardSystemOptions
        {
            Parts = parts,
            SynchronousPaths = true,
            Dialogue = dialogueSettings,
            Extensions = Extensions,
        };
        Systems = StandardSystems.Build(PopulationData, walkability, sysOptions);

        var worldSettings = new WorldSettings
        {
            Seed = (ulong)seed,
            StartHours = 12.0,
            Threads = threads,
            MinPartitionSize = minPartitionSize,
            Server = isServer ? (serverScaling ?? ServerScaling.Default) : null,
            PublishSnapshots = publishSnapshots,
        };
        World = new World(worldSettings, walkability, Systems.Systems);

        CommandWire = new CommandWire(Extensions.Commands);
        CommandGate = new CommandGate(CommandWire);

        if (!skipStartAndReady)
        {
            string effectiveStart = startId ?? (Db.Find(MultiplayerPopulationFixtures.HumanStartId) is not null
                ? MultiplayerPopulationFixtures.HumanStartId
                : NewGameStart.DefaultName);
            var start = NewGameStart.Find(NewGameStart.LoadAll(Db), effectiveStart)
                ?? throw new InvalidOperationException($"NewGameStart not found: {effectiveStart}");

            Systems.Population!.StartPlayer(World, start);
            World.TellReady(new WorldStart(WorldStartKind.NewGame));

            if (mode == PlayerMode.FreeClans)
            {
                World.Commands.Enqueue(new PlayerModeCommand(PlayerMode.FreeClans) { Tick = World.Tick });
                World.ApplyPausedInterfaceCommands();
            }
        }
    }

    internal ReplicatedSeatClient ClientOf(int seatId)
    {
        if (!_clients.TryGetValue(seatId, out var client))
        {
            client = new ReplicatedSeatClient(seatId, Db);
            _clients[seatId] = client;
        }
        return client;
    }

    internal void SendHostCommand(SimCommand command)
    {
        if (command.Seat != 0)
            throw new ArgumentException("Host commands must originate from Seat 0.", nameof(command));
        World.Commands.Enqueue(command);
    }

    internal CommandVerdict SendFromSeat(int seatId, SimCommand command, bool paused = false, bool admin = false)
    {
        var writer = new WireWriter();
        CommandWire.Encode(writer, command);
        var reader = new WireReader();
        reader.Reset(writer.Written.ToArray());
        if (!CommandWire.TryDecode(reader, seatId, out var decoded, out _) || decoded is null)
            return CommandVerdict.NotAllowed;

        var verdict = CommandGate.Admit(World, decoded, admin, out var admitted);
        if (verdict == CommandVerdict.Accepted)
        {
            World.Commands.Enqueue(admitted);
            if (paused)
                World.ApplyPausedInterfaceCommands();
        }
        return verdict;
    }

    internal static BiomeMap BuildSyntheticPvpBiomeMap(Vector3 pvpPoint)
    {
        var bast = new BiomeGroupData { Id = "bast", Name = "Bast" };
        int[] cells = new int[WeatherAreas.Cells * WeatherAreas.Cells];
        Array.Fill(cells, -1);
        var (cx, cz) = WeatherAreas.CellOf(pvpPoint.X, pvpPoint.Z);
        cells[cz * WeatherAreas.Cells + cx] = 0;
        return new BiomeMap([bast], cells);
    }

    internal static CharacterId[]? GetCreationMembers(PlayerSeat seat) =>
        typeof(PlayerSeat).GetProperty("CreationMembers", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
            ?.GetValue(seat) as CharacterId[];

    internal PlayerSeat JoinFreeClan(
        string? startId = null,
        string? clanId = null,
        string? clanName = null,
        string? playerId = null,
        bool assignDefaultPlayerId = true)
    {
        int seq = ++_seatSeq;
        string? effectivePlayerId = playerId ?? (assignDefaultPlayerId ? $"player-{seq}" : null);
        string? effectiveClanName = clanId is not null ? clanName : (clanName ?? $"Clan {seq}");
        SendHostCommand(new SeatJoinCommand(clanId, effectiveClanName, startId)
        {
            PlayerId = effectivePlayerId,
            PlayerName = $"Player {seq}",
            Tick = World.Tick,
        });
        World.ApplyPausedInterfaceCommands();
        return World.Players.Seats[^1];
    }

    internal PlayerSeat JoinCoopSeat(string? playerId = null, string? playerName = null)
    {
        int seq = ++_seatSeq;
        string effectivePlayerId = playerId ?? $"coop-player-{seq}";
        SendHostCommand(new SeatJoinCommand()
        {
            PlayerId = effectivePlayerId,
            PlayerName = playerName ?? $"Coop {seq}",
            Tick = World.Tick,
        });
        World.ApplyPausedInterfaceCommands();
        return World.Players.Seats.Last(s => s.PlayerId == effectivePlayerId);
    }

    internal Dictionary<int, WorldSnapshot> ReplicateAll(HashSet<int>? extraZones = null)
    {
        var send = ReplicationSend.Encode(World, _previousServerSend);
        var results = new Dictionary<int, WorldSnapshot>();

        foreach (var seat in World.Players.Seats)
        {
            if (seat.Id < 1)
                continue;

            var client = ClientOf(seat.Id);
            results[seat.Id] = client.Apply(World, send, _previousServerSend, Extensions.SnapshotExtras, extraZones);
        }

        _previousServerSend = send;
        return results;
    }

    internal CharacterId SpawnPlayerMember(
        PlayerFaction faction,
        Squad squad,
        string raceId,
        Vector3 position,
        float hunger = 2.5f,
        string? charRecordId = null,
        string? name = null)
    {
        var raceRecord = Db.Find(raceId) ?? throw new InvalidOperationException($"Missing RACE {raceId}");
        var template = charRecordId is not null ? Db.Find(charRecordId) : null;
        var (raceData, stats, medical) = PopulationData.Bodies.Create(
            raceRecord,
            template,
            World.Settings.Seed,
            (ulong)(World.Characters.HighWater + 1));
        medical.Hunger = hunger;
        string effectiveCharId = charRecordId
            ?? (Db.Find(MultiplayerPopulationFixtures.HumanLeaderCharId) is not null
                ? MultiplayerPopulationFixtures.HumanLeaderCharId
                : Db.OfType(FcsRecordType.Character).First().StringId);
        var appearance = PopulationData.Appearances!.Create(
            effectiveCharId,
            factionId: null,
            seed: 42 + World.Characters.HighWater,
            templateId: null,
            raceId: raceId);

        var hot = new CharacterHot { Alive = true, Position = position, MaxSpeed = 50f, WalkSpeed = 20f };
        var cold = new CharacterCold
        {
            Name = name ?? raceRecord.Name,
            RecordId = charRecordId ?? string.Empty,
            Race = raceData,
            Stats = stats,
            Appearance = appearance,
            Medical = medical,
            Inventory = new Inventory(10, 10),
            Faction = faction.Index,
            IsPlayer = true,
            SquadId = squad.Id,
            SpawnedTick = World.Tick,
        };
        var id = World.Characters.Spawn(hot, cold, World.Tick);
        squad.Members.Add(id);
        if (squad.Leader.IsNone)
            squad.Leader = id;
        return id;
    }

    internal (Squad Squad, CharacterId MemberId) SpawnNpc(
        int factionIndex,
        string raceId,
        Vector3 position,
        string? charRecordId = null,
        float yawRadians = 0f,
        bool isTrader = false,
        float hunger = 2.5f,
        string? name = null)
    {
        var raceRecord = Db.Find(raceId) ?? throw new InvalidOperationException($"Missing RACE {raceId}");
        var template = charRecordId is not null ? Db.Find(charRecordId) : null;
        var (raceData, stats, medical) = PopulationData.Bodies.Create(
            raceRecord,
            template,
            World.Settings.Seed,
            (ulong)(World.Characters.HighWater + 1));
        medical.Hunger = hunger;
        string effectiveCharId = charRecordId
            ?? (Db.Find(MultiplayerPopulationFixtures.HumanLeaderCharId) is not null
                ? MultiplayerPopulationFixtures.HumanLeaderCharId
                : Db.OfType(FcsRecordType.Character).First().StringId);
        var appearance = PopulationData.Appearances!.Create(
            effectiveCharId,
            factionId: null,
            seed: 100 + World.Characters.HighWater,
            templateId: null,
            raceId: raceId);

        var squad = new Squad
        {
            Id = World.Squads.NextId(),
            TemplateId = string.Empty,
            Name = name ?? "NPC Squad",
            Faction = factionIndex,
        };
        World.Squads.Add(squad);

        var hot = new CharacterHot { Alive = true, Position = position, Yaw = yawRadians, MaxSpeed = 50f, WalkSpeed = 20f };
        var cold = new CharacterCold
        {
            Name = name ?? raceRecord.Name,
            RecordId = charRecordId ?? string.Empty,
            Race = raceData,
            Stats = stats,
            Appearance = appearance,
            Medical = medical,
            Inventory = new Inventory(10, 10),
            Faction = factionIndex,
            IsPlayer = false,
            SquadId = squad.Id,
            NpcClass = isTrader ? FundamentalType.Trader : FundamentalType.Adventurer,
            SpawnedTick = World.Tick,
        };
        var id = World.Characters.Spawn(hot, cold, World.Tick);
        squad.Members.Add(id);
        squad.Leader = id;
        return (squad, id);
    }

    public void Dispose()
    {
        World.Dispose();
        foreach (var system in Systems.Systems)
        {
            if (system is IDisposable disposable)
                disposable.Dispose();
        }
        if (_resetSharedStateOnDispose)
            HarmonyTestScope.ResetSharedRuntimeState();
    }
}
