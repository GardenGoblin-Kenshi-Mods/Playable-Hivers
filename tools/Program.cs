using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Construction;

const int WesternQueen = 33;
const int SouthernWorker = 34;
const int SouthernPraetorian = 35;
const int SouthernPrince = 36;
const int SouthernQueen = 37;
const int FogWorker = 38;
const int FogPraetorian = 39;
const int FogPrince = 40;
const int FogQueen = 41;
const int HiveBuildings = 47;
const int ExiledTroupeSquad = 48;
const int ExiledTroupeStart = 49;
const string RawMeat = "42243-rebirth.mod";
const string FoulRawMeat = "50567-rebirth.mod";
const string Book = "16855-nodes_otto1.mod";
const string BlueprintItem = "BLUEPRINT_ITEM";
const string BaseHiveWorker = "18960-gamedata.base";
const string BaseHiveSoldier = "18961-gamedata.base";
const string BaseHivePrince = "5346-stick_people.mod";
const string HiveCommuneHut = "40599-Newwworld.mod";
const string HiveQueenHut = "96344-Dialogue.mod";
const string HiveDoorA = "40615-Newwworld.mod";
const string HiveDoorB = "40618-Newwworld.mod";
const string HiveDoorC = "40619-Newwworld.mod";
const string HiveQueenThrone = "62859-Newwworld.mod";
const string HiveExileStart = "1533657-rebirth.mod";
const string SmallHouse = "1892-gamedata.base";
const int StormHouseBuildMaterials = 16;
// Vendor lists that sell building / tech blueprints in towns and on hiver caravans.
const string VendorConstructionGoods = "1502-gamedata.base";
const string VendorAdventureShop = "50386-rebirth.mod";
const string VendorAdventureShopLowFood = "1533537-__world reactions Slavers.mod";
const string VendorRareBlueprints = "56149-rebirth.mod";
const string VendorHive = "43323-rebirth.mod";
const string VendorCaravanSurvival = "43971-rebirth.mod";
const string VendorCaravanMats = "62816-rebirth.mod";

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: QueenBirthPackage <output .mod path>");
    return 2;
}

var mod = new FcsFile
{
    Author = "Kenshi Mods Factory",
    Description = "Meitou-native clean-room port for Queen Start with Birthing.",
    NextId = 50,
};
mod.Records.Add(Character(10, "Praetorian", BaseHiveSoldier));
mod.Records.Add(Character(11, "Hive Prince", BaseHivePrince));
mod.Records.Add(Character(12, "Worker Drone", BaseHiveWorker));
mod.Records.Add(StartQueen());
mod.Records.Add(Character(16, "Southern Hive Queen", Id(SouthernQueen)));
mod.Records.Add(Character(17, "Fog Queen", Id(FogQueen)));
mod.Records.Add(Character(18, "Southern Hive Worker Drone", Id(SouthernWorker)));
mod.Records.Add(Character(19, "Southern Hive Praetorian", Id(SouthernPraetorian)));
mod.Records.Add(Character(20, "Southern Hive Prince", Id(SouthernPrince)));
mod.Records.Add(Character(22, "Fog Worker Drone", Id(FogWorker)));
mod.Records.Add(Character(23, "Fog Praetorian", Id(FogPraetorian)));
mod.Records.Add(Character(24, "Fog Prince", Id(FogPrince)));
mod.Records.Add(Queen(WesternQueen, "Hive Queen"));
mod.Records.Add(PlayableRace(SouthernWorker, "57772-Newwworld.mod", "Southern Hive Worker Drone"));
mod.Records.Add(PlayableRace(SouthernPraetorian, "57771-Newwworld.mod", "Southern Hive Praetorian"));
mod.Records.Add(PlayableRace(SouthernPrince, "57770-Newwworld.mod", "Southern Hive Prince"));
// Southern/Fog Queens ship as Western Hive Queen visual clones; optional QueenRetexture rebind at data load.
mod.Records.Add(Queen(SouthernQueen, "Southern Hive Queen"));
mod.Records.Add(PlayableRace(FogWorker, "42027-rebirth.mod", "Fog Worker Drone"));
mod.Records.Add(PlayableRace(FogPraetorian, "42031-rebirth.mod", "Fog Praetorian"));
mod.Records.Add(PlayableRace(FogPrince, "18915-small_changes_otto.mod", "Fog Prince"));
mod.Records.Add(Queen(FogQueen, "Fog Queen"));
mod.Records.Add(Squad());
mod.Records.Add(Start());
mod.Records.Add(TroupeSquad());
mod.Records.Add(TroupeStart());
mod.Records.Add(HiveExileStartUnlock());
mod.Records.Add(HiveBuildingsResearch());
mod.Records.Add(BuildingCost(HiveCommuneHut, "Hive Commune Hut", StormHouseBuildMaterials));
mod.Records.Add(BuildingCost(HiveQueenHut, "Hive Queen Hut", StormHouseBuildMaterials));
mod.Records.Add(BuildingCost(HiveDoorA, "HIVE Door A", StormHouseBuildMaterials));
mod.Records.Add(BuildingCost(HiveDoorB, "HIVE Door B", StormHouseBuildMaterials));
mod.Records.Add(BuildingCost(HiveDoorC, "HIVE Door C", StormHouseBuildMaterials));
mod.Records.Add(BuildingCost(HiveQueenThrone, "Hive Queen Throne", StormHouseBuildMaterials));
// Rare weights: common building BPs sit at 25; adventure tents at 6–8; rare BPs at 100.
mod.Records.Add(VendorListAddBlueprint(VendorConstructionGoods, Id(HiveBuildings), 5));
mod.Records.Add(VendorListAddBlueprint(VendorAdventureShop, Id(HiveBuildings), 4));
mod.Records.Add(VendorListAddBlueprint(VendorAdventureShopLowFood, Id(HiveBuildings), 4));
mod.Records.Add(VendorListAddBlueprint(VendorRareBlueprints, Id(HiveBuildings), 20));
mod.Records.Add(VendorListAddBlueprint(VendorHive, Id(HiveBuildings), 5));
mod.Records.Add(VendorListAddBlueprint(VendorCaravanSurvival, Id(HiveBuildings), 3));
mod.Records.Add(VendorListAddBlueprint(VendorCaravanMats, Id(HiveBuildings), 3));
// Hive = western base forms + organic Queen only. Southern / Fog live in their own groups.
mod.Records.Add(HiveRaceGroup());
// Keep the vanilla Southern Hive button (avoids a duplicate group name) but replace its members:
// strip the NPC "Hive * South Hive" races and list only Playable Hivers' playable Southern clones.
mod.Records.Add(SouthernHiveRaceGroup());
mod.Records.Add(RaceGroup(44, "Fogmen", FogWorker, FogPraetorian, FogPrince, FogQueen));
FcsWriter.WriteFile(mod, args[0]);
return 0;

static FcsRecord Character(int id, string name, string race)
{
    var record = Record(FcsRecordType.Character, id, name);
    record.Bools.Add("assigns bounties", false);
    record.Bools.Add("dumb", false);
    record.Bools.Add("is trader", false);
    record.Bools.Add("named", false);
    record.Bools.Add("shaved", false);
    record.Bools.Add("unique", false);
    record.Bools.Add("wears uniform", false);
    record.Floats.Add("faction importance", 0.05f);
    record.Floats.Add("money item prob", 0);
    record.Ints.Add("NPC class", 4);
    References(record, "dialogue package", "18104-Dialogue.mod");
    References(record, "personality", "48770-Dialogue.mod");
    References(record, "race", race, 100);
    return record;
}

static FcsRecord StartQueen()
{
    var record = Record(FcsRecordType.Character, 13, "Hive Queen");
    record.Bools.Add("assigns bounties", false);
    record.Bools.Add("dumb", false);
    record.Bools.Add("is trader", false);
    record.Bools.Add("named", false);
    record.Bools.Add("shaved", false);
    record.Bools.Add("unique", false);
    record.Bools.Add("wears uniform", false);
    record.Floats.Add("faction importance", 1);
    record.Ints.Add("armour grade", 1);
    record.Ints.Add("combat stats", 1);
    record.Ints.Add("female chance", 100);
    record.Ints.Add("NPC class", 9);
    record.Ints.Add("wages", 2500);
    References(record, "dialogue package", "96109-Dialogue.mod");
    References(record, "dialogue package player", "96109-Dialogue.mod");
    References(record, "personality", "17196-Dialogue.mod");
    References(record, "race", Id(WesternQueen), 100);
    return record;
}

static FcsRecord Squad()
{
    var record = Record(FcsRecordType.SquadTemplate, 14, "startoff- Wanderer squad queen");
    record.Bools.Add("dont multiply", true);
    record.Bools.Add("regenerates", false);
    record.Ints.Add("num random chars", 0);
    record.Ints.Add("num random chars max", 0);
    References(record, "leader", Id(13), 1);
    References(record, "squad", Id(12), 1);
    return record;
}

static FcsRecord Start()
{
    var record = Record(FcsRecordType.NewGameStartoff, 15, "Exiled Queen");
    record.Bools.Add("force start pos", false);
    record.Ints.Add("money", 0);
    record.Ints.Add("start pos X", 4000);
    record.Ints.Add("start pos Z", 4000);
    record.Strings.Add("description",
        "Cast out from your brood with a single attendant drone and abandoned to the wastes. Build a new empire or perish.");
    record.Strings.Add("difficulty", "Default");
    record.Strings.Add("style", "RPG");
    record.References.Add("force race", AdultHiveForceRaces());
    record.References.Add("research", HiveStartResearch());
    References(record, "squad", Id(14));
    References(record, "town", "40631-Newwworld.mod");
    return record;
}

/// <summary>
/// Mixed western Hive starter squad: Worker leader with Praetorian and Prince attendants.
/// Character creation may use any adult Hive / Southern Hive / Fogmen form; the Kenshi Kids bridge
/// appends child races when that package is loaded.
/// </summary>
static FcsRecord TroupeSquad()
{
    var record = Record(FcsRecordType.SquadTemplate, ExiledTroupeSquad, "startoff- Exiled Troupe squad");
    record.Bools.Add("dont multiply", true);
    record.Bools.Add("regenerates", false);
    record.Ints.Add("num random chars", 0);
    record.Ints.Add("num random chars max", 0);
    References(record, "leader", Id(12), 1);
    record.References.Add("squad",
    [
        new FcsReference(Id(10), 1, 0, 0),
        new FcsReference(Id(11), 1, 0, 0),
    ]);
    return record;
}

static FcsRecord TroupeStart()
{
    var record = Record(FcsRecordType.NewGameStartoff, ExiledTroupeStart, "Exiled Troupe");
    record.Bools.Add("force start pos", false);
    record.Ints.Add("money", 0);
    record.Ints.Add("start pos X", 4000);
    record.Ints.Add("start pos Z", 4000);
    record.Strings.Add("description",
        "Three Hive castaways — Worker, Praetorian and Prince — left to scrap together a new brood in the wastes. " +
        "Any Hive, Southern Hive or Fogmen form is selectable (children too when Kenshi Kids and the bridge are loaded).");
    record.Strings.Add("difficulty", "Default");
    record.Strings.Add("style", "RPG");
    record.References.Add("force race", AdultHiveForceRaces());
    record.References.Add("research", HiveStartResearch());
    References(record, "squad", Id(ExiledTroupeSquad));
    References(record, "town", "40631-Newwworld.mod");
    return record;
}

/// <summary>Adult western / Southern / Fog forms offered on Exiled Queen and Exiled Troupe.</summary>
static List<FcsReference> AdultHiveForceRaces() =>
[
    new FcsReference(BaseHiveWorker, 0, 0, 0),
    new FcsReference(BaseHiveSoldier, 0, 0, 0),
    new FcsReference(BaseHivePrince, 0, 0, 0),
    new FcsReference(Id(WesternQueen), 0, 0, 0),
    new FcsReference(Id(SouthernWorker), 0, 0, 0),
    new FcsReference(Id(SouthernPraetorian), 0, 0, 0),
    new FcsReference(Id(SouthernPrince), 0, 0, 0),
    new FcsReference(Id(SouthernQueen), 0, 0, 0),
    new FcsReference(Id(FogWorker), 0, 0, 0),
    new FcsReference(Id(FogPraetorian), 0, 0, 0),
    new FcsReference(Id(FogPrince), 0, 0, 0),
    new FcsReference(Id(FogQueen), 0, 0, 0),
];

static FcsRecord HiveExileStartUnlock()
{
    var record = new FcsRecord
    {
        RecordType = FcsRecordType.NewGameStartoff,
        StringId = HiveExileStart,
        Name = "The Hive Exile",
        Flags = 1,
    };
    // Vanilla lists western Worker/Soldier/Prince only. Append Queen + Southern/Fog adults so all
    // exile starts share the same adult Hive / Southern Hive / Fogmen palette (kids come from KK/bridge).
    record.References.Add("force race",
    [
        new FcsReference(Id(WesternQueen), 0, 0, 0),
        new FcsReference(Id(SouthernWorker), 0, 0, 0),
        new FcsReference(Id(SouthernPraetorian), 0, 0, 0),
        new FcsReference(Id(SouthernPrince), 0, 0, 0),
        new FcsReference(Id(SouthernQueen), 0, 0, 0),
        new FcsReference(Id(FogWorker), 0, 0, 0),
        new FcsReference(Id(FogPraetorian), 0, 0, 0),
        new FcsReference(Id(FogPrince), 0, 0, 0),
        new FcsReference(Id(FogQueen), 0, 0, 0),
    ]);
    record.References.Add("research", HiveStartResearch());
    return record;
}

static List<FcsReference> HiveStartResearch() =>
[
    // Explicit list replaces the empty-list Default Start fallback, so include it and Small House
    // (Storm House) alongside Hive Buildings — same outdoor shell options Freedom Seekers get, plus hive.
    new FcsReference(ResearchGate.DefaultStartId, 0, 0, 0),
    new FcsReference(SmallHouse, 0, 0, 0),
    new FcsReference(Id(HiveBuildings), 0, 0, 0),
];

static FcsRecord HiveBuildingsResearch()
{
    var record = Record(FcsRecordType.Research, HiveBuildings, "Hive Buildings");
    record.Bools.Add("blueprint only", true);
    record.Bools.Add("is level upgrade", false);
    record.Ints.Add("level", 1);
    record.Ints.Add("money", 1200);
    record.Ints.Add("power capacity increase", 0);
    record.Ints.Add("power increase", 0);
    record.Ints.Add("repeats", 0);
    record.Ints.Add("time", 6);
    record.Floats.Add("production mult", 1);
    record.Floats.Add("repeat mult", 1);
    record.Strings.Add("category", "Core");
    record.Strings.Add("description",
        "Organic hive dwellings and fittings: commune hut, queen hut, doors and throne.");
    References(record, "cost", Book, 2);
    References(record, "blueprint item", BlueprintItem);
    record.References.Add("enable buildings",
    [
        new FcsReference(HiveCommuneHut, 0, 0, 0),
        new FcsReference(HiveQueenHut, 0, 0, 0),
        new FcsReference(HiveDoorA, 0, 0, 0),
        new FcsReference(HiveDoorB, 0, 0, 0),
        new FcsReference(HiveDoorC, 0, 0, 0),
        new FcsReference(HiveQueenThrone, 0, 0, 0),
    ]);
    return record;
}

static FcsRecord BuildingCost(string stringId, string name, int buildMaterials)
{
    var record = new FcsRecord
    {
        RecordType = FcsRecordType.Building,
        StringId = stringId,
        Name = name,
        Flags = 1,
    };
    record.Ints.Add("build materials", buildMaterials);
    return record;
}

/// <summary>
/// Merges Hive Buildings into an existing VENDOR_LIST's <c>blueprints</c> entries (Flags=1 keeps other
/// branches). The Mods-page option strips this entry from live rolls when Off.
/// </summary>
static FcsRecord VendorListAddBlueprint(string vendorListId, string researchId, int weight)
{
    var install = GameInstall.Locate() ?? throw new InvalidOperationException("Kenshi installation not found.");
    var source = GameDatabase.Load(LoadOrder.BaseGame(install)).Find(vendorListId)
        ?? throw new InvalidOperationException($"Vendor list not found: {vendorListId}.");
    var record = new FcsRecord
    {
        RecordType = FcsRecordType.VendorList,
        StringId = vendorListId,
        Name = source.Name,
        Flags = 1,
    };
    var blueprints = source.GetReferences("blueprints")
        .Select(r => new FcsReference(r.TargetStringId, r.Values.Value0, r.Values.Value1, r.Values.Value2))
        .ToList();
    if (blueprints.All(r => r.TargetStringId != researchId))
        blueprints.Add(new FcsReference(researchId, weight, 0, 0));
    record.References.Add("blueprints", blueprints);
    return record;
}

static FcsRecord PlayableRace(int id, string sourceId, string name)
{
    var record = Race(id, sourceId, name);
    record.Bools["playable"] = true;
    ApplyHiverTraits(record);
    return record;
}

static FcsRecord Queen(int id, string name)
{
    var record = Race(id, "57335-Newwworld.mod", name);
    record.Bools["is robot"] = false;
    record.Ints["speed min skill"] = 60;
    record.Ints["speed max skill"] = 90;
    ApplyHiverTraits(record);
    return record;
}

static void ApplyHiverTraits(FcsRecord record)
{
    var install = GameInstall.Locate() ?? throw new InvalidOperationException("Kenshi installation not found.");
    var hiver = GameDatabase.Load(LoadOrder.BaseGame(install)).Find("18960-gamedata.base")
        ?? throw new InvalidOperationException("Base Hive Worker Drone race not found.");

    foreach (var field in hiver.Ints.Where(field => field.Key.StartsWith("weather immunity", StringComparison.Ordinal)))
        record.Ints[field.Key] = field.Value;

    EnsureSpecialFood(record, FoulRawMeat);
    EnsureSpecialFood(record, RawMeat);
}

static void EnsureSpecialFood(FcsRecord record, string item)
{
    if (!record.References.TryGetValue("special food", out var food))
    {
        food = [];
        record.References.Add("special food", food);
    }

    if (food.Any(reference => reference.TargetStringId == item)) return;

    food.Add(new(item, 0, 0, 0));
}

static FcsRecord Race(int id, string sourceId, string name)
{
    var install = GameInstall.Locate() ?? throw new InvalidOperationException("Kenshi installation not found.");
    var source = GameDatabase.Load(LoadOrder.BaseGame(install)).Find(sourceId)
        ?? throw new InvalidOperationException($"Base race not found: {sourceId}.");
    var record = Record(FcsRecordType.Race, id, name);

    Copy(source, record);
    record.Bools["playable"] = true;
    return record;
}

static FcsRecord HiveRaceGroup()
{
    var record = new FcsRecord
    {
        RecordType = FcsRecordType.RaceGroup,
        StringId = "42901-rebirth.mod",
        Name = "Hive",
        Flags = 1,
    };
    // Faces+ (and similar) shove Southern / Deadhive NPC races into western Hive. Strip them so
    // Hive stays Worker / Soldier / Prince + our Queen; Southern and Fog keep their own groups.
    record.References.Add("races",
    [
        FcsReference.Removed("57770-Newwworld.mod"),
        FcsReference.Removed("57771-Newwworld.mod"),
        FcsReference.Removed("57772-Newwworld.mod"),
        FcsReference.Removed("18915-small_changes_otto.mod"),
        FcsReference.Removed("42031-rebirth.mod"),
        FcsReference.Removed("42027-rebirth.mod"),
        FcsReference.Removed("1535109-Hiver_Expansion.mod"),
        new FcsReference(Id(WesternQueen), 0, 0, 0),
    ]);
    return record;
}

static FcsRecord SouthernHiveRaceGroup()
{
    var record = new FcsRecord
    {
        RecordType = FcsRecordType.RaceGroup,
        StringId = "1533856-rebirth.mod",
        Name = "Southern Hive",
        Flags = 1,
    };
    // Vanilla Southern Hive lists NPC-only "Hive * South Hive" races. Appending our playable
    // clones beside them left duplicates in one RACE_GROUP. Remove the NPC entries; keep only
    // Playable Hivers' Southern Worker / Praetorian / Prince / Queen.
    record.References.Add("races",
    [
        FcsReference.Removed("57770-Newwworld.mod"),
        FcsReference.Removed("57771-Newwworld.mod"),
        FcsReference.Removed("57772-Newwworld.mod"),
        new FcsReference(Id(SouthernWorker), 0, 0, 0),
        new FcsReference(Id(SouthernPraetorian), 0, 0, 0),
        new FcsReference(Id(SouthernPrince), 0, 0, 0),
        new FcsReference(Id(SouthernQueen), 0, 0, 0),
    ]);
    return record;
}

static FcsRecord RaceGroup(int id, string name, params int[] races)
{
    var record = Record(FcsRecordType.RaceGroup, id, name);
    record.References.Add("races", [.. races.Select(race => new FcsReference(Id(race), 0, 0, 0))]);
    return record;
}

static void Copy(GameRecord source, FcsRecord target)
{
    foreach (var value in source.Bools) target.Bools.Add(value.Key, value.Value);
    foreach (var value in source.Floats) target.Floats.Add(value.Key, value.Value);
    foreach (var value in source.Ints) target.Ints.Add(value.Key, value.Value);
    foreach (var value in source.Vector3S) target.Vector3S.Add(value.Key, value.Value);
    foreach (var value in source.Vector4S) target.Vector4S.Add(value.Key, value.Value);
    foreach (var value in source.Strings) target.Strings.Add(value.Key, value.Value);
    foreach (var value in source.Filenames) target.Filenames.Add(value.Key, value.Value);

    foreach (var list in source.ReferenceLists)
        target.References.Add(list, [.. source.GetReferences(list)
            .Select(reference => new FcsReference(reference.TargetStringId, reference.Values.Value0, reference.Values.Value1, reference.Values.Value2))]);
}

static FcsRecord Record(FcsRecordType type, int id, string name) => new()
{
    RecordType = type,
    Id = id,
    Name = name,
    StringId = Id(id),
};

static string Id(int id) => $"{id}-PlayableHivers.mod";

static void References(FcsRecord record, string category, string target, int value0 = 0)
{
    record.References.Add(category, [new FcsReference(target, value0, 0, 0)]);
}
