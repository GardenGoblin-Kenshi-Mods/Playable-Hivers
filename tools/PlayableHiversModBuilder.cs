using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;

namespace PlayableHivers.Packaging;

internal static class PlayableHiversModBuilder
{
    const int WesternQueen = 33;
    // 34-36 and 38-40 are retired legacy cloned IDs (migrated automatically on save load to vanilla base IDs).
    const int SouthernQueen = 37;
    const int DeadhiveQueen = 41;
    const int HiveBuildings = 47;
    const int ExiledTroupeSquad = 48;
    const int ExiledTroupeStart = 49;
    const int RejectOtherHivesCondition = 50;
    const int HiveShopSeeRejectOtherHives = 51;
    const int HiveShopTalkRejectOtherHives = 52;
    const int HiveRoboShopSeeRejectOtherHives = 53;
    const int HiveRoboShopTalkRejectOtherHives = 54;
    const int DeadhiveRecruitCondition = 55;
    const int DeadhiveRecruitJoinEffect = 56;
    const int DeadhiveRecruitRootLine = 57;
    const int DeadhiveRecruitReplyLine = 58;
    const int DeadhiveRecruitAcceptLine = 59;
    const int DeadhiveRecruitLeaveLine = 60;
    const int DeadhiveRecruitDialogue = 61;
    const int DeadhiveStartQueenStats = 62;
    const int DeadhiveStartSoldierStats = 63;
    const int DeadhiveStartQueen = 64;
    const int DeadhiveStartSoldier = 65;
    const int DeadhiveQueenSquadId = 66;
    const int DeadhiveQueenStartId = 67;
    // 68-73 are reserved for runtime-cloned Hives Expanded Praetorian races (68-70) & birth chars (71-73).
    const int GenericHiveRecruitCondition = 74;
    const int GenericHiveRecruitRootLine = 75;
    const int GenericHiveRecruitReplyLine = 76;
    const int GenericHiveRecruitAcceptLine = 77;
    const int GenericHiveRecruitLeaveLine = 78;
    const int GenericHiveRecruitDialogue = 79;
    const int FogPrinceSquadId = 80;
    const int FogPrinceStartId = 81;
    const int FogIslandsStartX = -71560;
    const int FogIslandsStartZ = -40153;
    const float DeadhiveQueenStartStatLevel = 14f;
    const float DeadhiveSoldierStartStatLevel = 33f;
    const int RejectOtherHivesConditionCode = 400000;
    const int FogmanSpeakerRecruitmentConditionCode = 400001;
    const int DialogueActionJoinSquadWithEdit = 3;
    const int DialogueEventPlayerTalkToMe = 1;
    const string FogmanDialoguePackage = "42043-rebirth.mod";
    const string PlayerFaction = "204-gamedata.base";
    const string RaceNameHiveLine = "43342-rebirth.mod";
    const string RaceNameHiveHivelessLine = "47135-Dialogue.mod";
    const string HiveShopkeepSees = "43329-rebirth.mod";
    const string HiveShopkeepSeesFollowUp = "43347-rebirth.mod";
    const string HiveShopTalk = "43349-rebirth.mod";
    const string HiveRoboShopkeepSees = "96223-__Southern hive.mod";
    const string HiveRoboShopkeepSeesFollowUp = "96258-__Southern hive.mod";
    const string HiveRoboShopTalk = "96266-__Southern hive.mod";
    const string Book = "16855-nodes_otto1.mod";
    const string BlueprintItem = "BLUEPRINT_ITEM";
    const string BaseHiveWorker = "18960-gamedata.base";
    const string BaseHiveSoldier = "18961-gamedata.base";
    const string BaseHivePrince = "5346-stick_people.mod";
    const string BaseSouthernWorker = "57772-Newwworld.mod";
    const string BaseSouthernSoldier = "57771-Newwworld.mod";
    const string BaseSouthernPrince = "57770-Newwworld.mod";
    const string BaseDeadhiveWorker = "42027-rebirth.mod";
    const string BaseDeadhiveSoldier = "42031-rebirth.mod";
    const string BaseDeadhivePrince = "18915-small_changes_otto.mod";
    const string RawMeatItem = "42243-rebirth.mod";
    const string FoulRawMeatItem = "50567-rebirth.mod";
    const string HumanTeethItem = "51372-rebirth.mod";
    const string HiveCommuneHut = "40599-Newwworld.mod";
    const string HiveQueenThrone = "62859-Newwworld.mod";
    const string HiveExileStart = "1533657-rebirth.mod";
    const int StormHouseBuildMaterials = 16;
    const int DefaultQueenBloodColour = 8388608;
    const int DeadhivePrinceBloodColour = 14990386;
    // Vendor lists that sell building / tech blueprints in towns and on hiver caravans.
    const string VendorConstructionGoods = "1502-gamedata.base";
    const string VendorAdventureShop = "50386-rebirth.mod";
    const string VendorAdventureShopLowFood = "1533537-__world reactions Slavers.mod";
    const string VendorRareBlueprints = "56149-rebirth.mod";
    const string VendorHive = "43323-rebirth.mod";
    const string VendorCaravanSurvival = "43971-rebirth.mod";
    const string VendorCaravanMats = "62816-rebirth.mod";

    public static FcsFile Build()
    {
        var mod = new FcsFile
        {
            Author = "Garden Goblin",
            Description = "Playable Western, Southern, and Deadhive Hivers & Queens with birthing, predatory feeding, Hive building blueprints, and compatibility with Hiver Workshop mods.",
            NextId = 82,
        };
        mod.Records.Add(Character(10, "Hive Soldier Drone", BaseHiveSoldier));
        mod.Records.Add(Character(11, "Hive Prince", BaseHivePrince, isPrince: true));
        mod.Records.Add(Character(12, "Worker Drone", BaseHiveWorker));
        mod.Records.Add(StartQueen());
        mod.Records.Add(QueenCharacter(16, "Southern Hive Queen", Id(SouthernQueen)));
        mod.Records.Add(QueenCharacter(17, "Deadhive Queen", Id(DeadhiveQueen)));
        mod.Records.Add(Character(18, "Southern Hive Worker Drone", BaseSouthernWorker));
        mod.Records.Add(Character(19, "Southern Hive Soldier Drone", BaseSouthernSoldier));
        mod.Records.Add(Character(20, "Southern Hive Prince", BaseSouthernPrince, isPrince: true));
        mod.Records.Add(Character(22, "Deadhive Worker", BaseDeadhiveWorker, isDeadhive: true));
        mod.Records.Add(Character(23, "Deadhive Soldier", BaseDeadhiveSoldier, isDeadhive: true));
        mod.Records.Add(Character(24, "Deadhive Prince", BaseDeadhivePrince, isPrince: true, isDeadhive: true));
        // Complete explicit Queen RACE records (full vanilla 57335-Newwworld.mod + rebirth.mod data set with
        // Playable Hivers' organic/speed/acid/diet overrides so FCS inspectors see complete, valid definitions).
        mod.Records.Add(CompleteQueenRace(WesternQueen, "Hive Queen"));
        mod.Records.Add(CompleteQueenRace(SouthernQueen, "Southern Hive Queen"));
        mod.Records.Add(CompleteQueenRace(DeadhiveQueen, "Deadhive Queen", DeadhivePrinceBloodColour));
        // Direct Flags=1 unlocks on the 6 vanilla Southern Hive and Deadhive non-Queen races (zero clones),
        // standardized to the caste special-food pattern (Workers/Soldiers: Foul Raw Meat + Raw Meat + Human Teeth;
        // Princes/Queens: Raw Meat only).
        mod.Records.Add(UnlockBaseRace(BaseSouthernWorker, "Hive Worker Drone South Hive", HumanTeethItem));
        mod.Records.Add(UnlockBaseRace(BaseSouthernSoldier, "Hive Soldier Drone South Hive", HumanTeethItem));
        mod.Records.Add(UnlockBaseRace(BaseSouthernPrince, "Hive Prince South Hive"));
        mod.Records.Add(UnlockBaseRace(BaseDeadhiveWorker, "Deadhive Worker", FoulRawMeatItem, RawMeatItem, HumanTeethItem));
        mod.Records.Add(UnlockBaseRace(BaseDeadhiveSoldier, "Deadhive Soldier", FoulRawMeatItem, RawMeatItem, HumanTeethItem));
        mod.Records.Add(UnlockBaseRace(BaseDeadhivePrince, "Deadhive Prince", RawMeatItem));
        mod.Records.Add(TroupeSquad());
        mod.Records.Add(TroupeStart());
        mod.Records.Add(Squad());
        mod.Records.Add(Start());
        mod.Records.Add(StartStats(DeadhiveStartQueenStats, "Deadhive Queen start stats", DeadhiveQueenStartStatLevel));
        mod.Records.Add(StartStats(DeadhiveStartSoldierStats, "Deadhive Soldier start stats", DeadhiveSoldierStartStatLevel));
        mod.Records.Add(DeadhiveQueenStartCharacter());
        mod.Records.Add(DeadhiveSoldierStartCharacter());
        mod.Records.Add(FogPrinceSquad());
        mod.Records.Add(FogPrinceStart());
        mod.Records.Add(DeadhiveQueenSquad());
        mod.Records.Add(DeadhiveQueenStart());
        mod.Records.Add(HiveExileStartUnlock());
        mod.Records.Add(HiveBuildingsResearch());
        mod.Records.Add(BuildingCost(HiveCommuneHut, "Hive Commune Hut", StormHouseBuildMaterials));
        mod.Records.Add(BuildingCost(HiveQueenThrone, "Hive Queen Throne", StormHouseBuildMaterials));
        // Rare weights: common building BPs sit at 25; adventure tents at 6–8; rare BPs at 100.
        mod.Records.Add(VendorListAddBlueprint(VendorConstructionGoods, "construction goods", Id(HiveBuildings), 5));
        mod.Records.Add(VendorListAddBlueprint(VendorAdventureShop, "adventure shop", Id(HiveBuildings), 4));
        mod.Records.Add(VendorListAddBlueprint(VendorAdventureShopLowFood, "adventure shop (low food)", Id(HiveBuildings), 4));
        mod.Records.Add(VendorListAddBlueprint(VendorRareBlueprints, "rare blueprints", Id(HiveBuildings), 20));
        mod.Records.Add(VendorListAddBlueprint(VendorHive, "hive", Id(HiveBuildings), 5));
        mod.Records.Add(VendorListAddBlueprint(VendorCaravanSurvival, "caravan (survival items)", Id(HiveBuildings), 3));
        mod.Records.Add(VendorListAddBlueprint(VendorCaravanMats, "caravan (mats)", Id(HiveBuildings), 3));
        // Hive = western base forms + organic Queen. Southern and Deadhive keep their own groups.
        // Original NPC race memberships stay intact for DC_IS_SAME_RACE_AS_ME; PlayableRaces.Of hides duplicates.
        mod.Records.Add(HiveRaceGroup());
        mod.Records.Add(SouthernHiveRaceGroup());
        mod.Records.Add(DeadhiveRaceGroup());
        // Word-swap racial recognition: include Southern Hive and Deadhive in /RACENAME/ ("Hive") and
        // /RACENAMEHIVE/ ("Hiveless" / "no-hive") so NPCs never fall through to the "Human" default.
        mod.Records.Add(WordSwapAddOtherHives(RaceNameHiveLine, "DIALOGUE_LINE"));
        mod.Records.Add(WordSwapAddOtherHives(RaceNameHiveHivelessLine, "DIALOGUE_LINE"));
        // Western Hive shopkeeper rejection lines for Southern Hive and Deadhive, gated on the live
        // Mods-page setting via custom DialogueCondition 400000 (default: reject trade like Western Hivers).
        mod.Records.Add(RejectOtherHivesConditionRecord());
        mod.Records.Add(HiveShopSeeRejectLine(HiveShopSeeRejectOtherHives, ["....Hive!", "Gaah!"], HiveShopkeepSeesFollowUp));
        mod.Records.Add(HiveShopTalkRejectLine(HiveShopTalkRejectOtherHives));
        mod.Records.Add(HiveShopSeeRejectLine(HiveRoboShopSeeRejectOtherHives, ["....You are Hive...?"], HiveRoboShopkeepSeesFollowUp));
        mod.Records.Add(HiveShopTalkRejectLine(HiveRoboShopTalkRejectOtherHives));
        mod.Records.Add(DialogueAddLine(HiveShopkeepSees, "hive shopkeep sees", Id(HiveShopSeeRejectOtherHives)));
        mod.Records.Add(DialogueAddLine(HiveShopTalk, "hive shop talk", Id(HiveShopTalkRejectOtherHives)));
        mod.Records.Add(DialogueAddLine(HiveRoboShopkeepSees, "Robotics hive i see neutral", Id(HiveRoboShopSeeRejectOtherHives)));
        mod.Records.Add(DialogueAddLine(HiveRoboShopTalk, "Hive robo shopkeep talk to", Id(HiveRoboShopTalkRejectOtherHives)));
        // Optional Deadhive-speaker-only recruitment dialogue on vanilla fogman package (42043-rebirth.mod).
        // Uses vanilla /WREE/! word swap (42048-rebirth.mod) verbatim with zero invented prose; FogmenTalkPatch
        // mirrors the exact rolled NPC scream onto line 58 as "<scream> (recruit)".
        mod.Records.Add(DeadhiveRecruitConditionRecord());
        mod.Records.Add(DeadhiveRecruitJoinEffectRecord());
        mod.Records.Add(DeadhiveRecruitAcceptLineRecord());
        mod.Records.Add(DeadhiveRecruitReplyLineRecord());
        mod.Records.Add(DeadhiveRecruitLeaveLineRecord());
        mod.Records.Add(DeadhiveRecruitRootLineRecord());
        mod.Records.Add(DeadhiveRecruitDialogueRecord());
        mod.Records.Add(DialoguePackageAddTalk(FogmanDialoguePackage, "fogman", Id(DeadhiveRecruitDialogue)));
        mod.Records.Add(GenericHiveRecruitConditionRecord());
        mod.Records.Add(GenericHiveRecruitAcceptLineRecord());
        mod.Records.Add(GenericHiveRecruitReplyLineRecord());
        mod.Records.Add(GenericHiveRecruitLeaveLineRecord());
        mod.Records.Add(GenericHiveRecruitRootLineRecord());
        mod.Records.Add(GenericHiveRecruitDialogueRecord());
        return mod;
    }

    static FcsRecord CompleteQueenRace(int id, string name, int bloodColour = DefaultQueenBloodColour)
    {
        var record = Record(FcsRecordType.Race, id, name);
        record.Bools.Add("barefoot", false);
        record.Bools.Add("cant enter buildings", false);
        record.Bools.Add("carriable", true);
        record.Bools.Add("gigantic", false);
        record.Bools.Add("is robot", false);
        record.Bools.Add("no hats", false);
        record.Bools.Add("no shirts", true);
        record.Bools.Add("no shoes", true);
        record.Bools.Add("playable", true);
        record.Bools.Add("self healing", false);
        record.Bools.Add("single gender", true);
        record.Bools.Add("swims", true);
        record.Bools.Add("vampiric", false);

        record.Floats.Add("bleed rate", 0.2f);
        record.Floats.Add("blood vertical", 0.15f);
        record.Floats.Add("combat move speed mult", 1.2f);
        record.Floats.Add("dexterity", 0.8f);
        record.Floats.Add("heal rate", 1f);
        record.Floats.Add("hull size X", 5f);
        record.Floats.Add("hull size Y", 17f);
        record.Floats.Add("hull size Z", 5f);
        record.Floats.Add("hunger rate", 3f);
        record.Floats.Add("max blood", 50f);
        record.Floats.Add("min blood", 50f);
        record.Floats.Add("pathfind acceleration", 20f);
        record.Floats.Add("pathfind footprint radius", 4f);
        record.Floats.Add("portrait distance", 10f);
        record.Floats.Add("portrait offset x", 0f);
        record.Floats.Add("portrait offset y", 0.5f);
        record.Floats.Add("portrait offset z", 0f);
        record.Floats.Add("strength", 0.8f);
        record.Floats.Add("swim offset", 1f);
        record.Floats.Add("swim speed mult", 1f);
        record.Floats.Add("vision range mult", 1f);
        record.Floats.Add("walk speed", 15f);
        record.Floats.Add("water avoidance", 8f);

        record.Ints.Add("blood colour", bloodColour);
        record.Ints.Add("blood horizontal", 1);
        record.Ints.Add("buy value", 100);
        record.Ints.Add("extra attack slots", 0);
        record.Ints.Add("heal stat", 14);
        record.Ints.Add("morph num", 5);
        record.Ints.Add("sounds", 2);
        record.Ints.Add("speed max skill", 90);
        record.Ints.Add("speed min skill", 60);
        record.Ints.Add("stats bad0", 3);
        record.Ints.Add("stats good0", 16);
        record.Ints.Add("stats good1", 4);
        record.Ints.Add("stats good2", 0);
        record.Ints.Add("stats good3", 0);
        record.Ints.Add("stats good4", 0);
        record.Ints.Add("stats good5", 9);
        record.Ints.Add("stats good6", 0);
        record.Ints.Add("swim speed", 10);
        record.Ints.Add("weather immunity0", 2);

        record.Strings.Add("carry bone", "");
        record.Strings.Add("description", "");
        record.Strings.Add("filenames prefix", "stick");

        record.Filenames.Add("attachment points", @".\data\ragdoll\attachments-weapons.phs");
        record.Filenames.Add("body mask female", "");
        record.Filenames.Add("body mask male", "");
        record.Filenames.Add("body texture female", @".\data\character\skins\stick_person\Hive_Queen_body_diffuse.dds");
        record.Filenames.Add("body texture male", @".\data\character\skins\stick_person\Hive_Queen_body_diffuse.dds");
        record.Filenames.Add("editor limits", @".\data\editor\editor_data_stick_queen.xml");
        record.Filenames.Add("female carry ragdoll", @".\data\ragdoll\hu_m_ragdoll_2.phs");
        record.Filenames.Add("female mesh", @".\data\character\meshes\stick_person\Hive_Queen.mesh");
        record.Filenames.Add("female ragdoll", @".\data\ragdoll\hu_m_ragdoll_5.phs");
        record.Filenames.Add("flayed normal female", "");
        record.Filenames.Add("flayed normal male", "");
        record.Filenames.Add("flayed texture female", "");
        record.Filenames.Add("flayed texture male", "");
        record.Filenames.Add("male carry ragdoll", @".\data\ragdoll\hu_m_ragdoll_2.phs");
        record.Filenames.Add("male mesh", @".\data\character\meshes\stick_person\Hive_Queen.mesh");
        record.Filenames.Add("male ragdoll", @".\data\ragdoll\hu_m_ragdoll_5.phs");
        record.Filenames.Add("nm female", @".\data\character\skins\stick_person\Hive_Queen_body_NML.dds");
        record.Filenames.Add("nm female skinny", @".\data\character\skins\stick_person\Hive_Queen_body_NML.dds");
        record.Filenames.Add("nm female strong", @".\data\character\skins\stick_person\Hive_Queen_body_NML.dds");
        record.Filenames.Add("nm male", @".\data\character\skins\stick_person\Hive_Queen_body_NML.dds");
        record.Filenames.Add("nm male skinny", @".\data\character\skins\stick_person\Hive_Queen_body_NML.dds");
        record.Filenames.Add("nm male strong", @".\data\character\skins\stick_person\Hive_Queen_body_NML.dds");
        record.Filenames.Add("part map female", @".\data\character\skins\masks\FemaleMask_Default.png");
        record.Filenames.Add("part map male", @".\data\character\skins\masks\MaleMask_Default.png");

        record.References.Add("AI Goals", [new FcsReference("958-gamedata.base", 0, 100, 0)]);
        record.References.Add("combat anatomy",
        [
            new FcsReference("31-gamedata.quack", 80, 75, 0),
            new FcsReference("28-gamedata.quack", 80, 75, 0),
            new FcsReference("30-gamedata.quack", 80, 75, 0),
            new FcsReference("32-gamedata.quack", 80, 75, 0),
            new FcsReference("100-gamedata.quack", 60, 75, 0),
            new FcsReference("29-gamedata.quack", 40, 75, 0),
            new FcsReference("101-gamedata.quack", 140, 75, 0),
        ]);
        record.References.Add("heads female", [new FcsReference("57336-Newwworld.mod", 100, 0, 0)]);
        record.References.Add("heads male", [new FcsReference("57336-Newwworld.mod", 100, 0, 0)]);
        record.References.Add("limb replacement",
        [
            new FcsReference("96796-Newwworld.mod", 0, 0, 0),
            new FcsReference("96797-Newwworld.mod", 0, 0, 0),
            new FcsReference("96798-Newwworld.mod", 0, 0, 0),
            new FcsReference("96799-Newwworld.mod", 0, 0, 0),
        ]);
        record.References.Add("severed limbs",
        [
            new FcsReference("96901-limbs.mod", 0, 0, 0),
            new FcsReference("96902-limbs.mod", 2, 0, 0),
            new FcsReference("96903-limbs.mod", 1, 0, 0),
            new FcsReference("96904-limbs.mod", 3, 0, 0),
        ]);
        record.References.Add("special food", [new FcsReference(RawMeatItem, 0, 0, 0)]);
        return record;
    }

    static FcsRecord UnlockBaseRace(string stringId, string name, params string[] specialFoods)
    {
        var record = new FcsRecord
        {
            RecordType = FcsRecordType.Race,
            StringId = stringId,
            Name = name,
            Flags = 1,
        };
        record.Bools.Add("playable", true);
        if (specialFoods.Length > 0)
        {
            record.References.Add("special food", [.. specialFoods.Select(static foodId => new FcsReference(foodId, 0, 0, 0))]);
        }
        return record;
    }

    static FcsRecord Character(int id, string name, string race, bool isPrince = false, bool isDeadhive = false)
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
        References(record, "dialogue package", isDeadhive ? "42043-rebirth.mod" : "18104-Dialogue.mod");
        References(record, "personality", isPrince ? "17196-Dialogue.mod" : "48770-Dialogue.mod");
        References(record, "race", race, 100);
        return record;
    }

    static FcsRecord StartQueen() => QueenCharacter(13, "Hive Queen", Id(WesternQueen));

    static FcsRecord QueenCharacter(int id, string name, string race)
    {
        var record = Record(FcsRecordType.Character, id, name);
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
        References(record, "race", race, 100);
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
        // Leave Ref[research] empty (inline with vanilla Wanderer / The Hive Exile) so the engine applies
        // _Default Start and HiverCompatNormalizationSystem grants Hive Buildings when a Hiver starts in party.
        References(record, "squad", Id(14));
        References(record, "town", "40631-Newwworld.mod");
        return record;
    }

    /// <summary>
    /// Mixed western Hive starter squad: Worker leader with Soldier Drone and Prince attendants.
    /// Character creation may use any adult Hive / Southern Hive / Deadhive form; the Kenshi Kids bridge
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
            "Three Hive castaways — Worker, Soldier Drone and Prince — left to scrap together a new brood in the wastes.");
        record.Strings.Add("difficulty", "Default");
        record.Strings.Add("style", "RPG");
        record.References.Add("force race", AdultHiveForceRaces());
        References(record, "squad", Id(ExiledTroupeSquad));
        References(record, "town", "40631-Newwworld.mod");
        return record;
    }

    static FcsRecord StartStats(int id, string name, float level)
    {
        var record = Record(FcsRecordType.Stats, id, name);
        foreach (var stat in StatsInfo.RecordStats)
        {
            if (StatsInfo.FieldName(stat) is { } field)
                record.Floats.Add(field, level);
        }

        return record;
    }

    static FcsRecord DeadhiveQueenStartCharacter()
    {
        var record = Record(FcsRecordType.Character, DeadhiveStartQueen, "Deadhive Queen");
        record.Bools.Add("assigns bounties", false);
        record.Bools.Add("dumb", false);
        record.Bools.Add("is trader", false);
        record.Bools.Add("named", false);
        record.Bools.Add("shaved", false);
        record.Bools.Add("unique", false);
        record.Bools.Add("wears uniform", false);
        record.Floats.Add("faction importance", 1);
        record.Ints.Add("armour grade", 1);
        record.Ints.Add("female chance", 100);
        record.Ints.Add("NPC class", 9);
        record.Ints.Add("stats randomise", 1);
        record.Ints.Add("wages", 2500);
        References(record, "dialogue package", "96109-Dialogue.mod");
        References(record, "dialogue package player", "96109-Dialogue.mod");
        References(record, "personality", "17196-Dialogue.mod");
        References(record, "race", Id(DeadhiveQueen), 100);
        record.References.Add("stats", [new FcsReference(Id(DeadhiveStartQueenStats), 0, 100, 0)]);
        return record;
    }

    static FcsRecord DeadhiveSoldierStartCharacter()
    {
        var record = Character(DeadhiveStartSoldier, "Deadhive Soldier", BaseDeadhiveSoldier, isDeadhive: true);
        record.Ints.Add("stats randomise", 1);
        record.References.Add("stats", [new FcsReference(Id(DeadhiveStartSoldierStats), 0, 100, 0)]);
        return record;
    }

    static FcsRecord DeadhiveQueenSquad()
    {
        var record = Record(FcsRecordType.SquadTemplate, DeadhiveQueenSquadId, "startoff- Deadhive Queen squad");
        record.Bools.Add("dont multiply", true);
        record.Bools.Add("regenerates", false);
        record.Ints.Add("num random chars", 0);
        record.Ints.Add("num random chars max", 0);
        References(record, "leader", Id(DeadhiveStartQueen), 1);
        record.References.Add("squad",
        [
            new FcsReference(Id(DeadhiveStartSoldier), 1, 0, 0),
            new FcsReference(Id(22), 3, 0, 0),
        ]);
        return record;
    }

    static FcsRecord DeadhiveQueenStart()
    {
        var record = Record(FcsRecordType.NewGameStartoff, DeadhiveQueenStartId, "Deadhive Queen");
        record.Bools.Add("force start pos", true);
        record.Ints.Add("money", 0);
        record.Ints.Add("start pos X", FogIslandsStartX);
        record.Ints.Add("start pos Z", FogIslandsStartZ);
        record.Strings.Add("description",
            "Deadhive Queen, Deadhive Soldier, and three Deadhive Workers starting in the Fog Islands.");
        record.Strings.Add("difficulty", "Default");
        record.Strings.Add("style", "RPG");
        record.References.Add("force race", DeadhiveForceRaces());
        References(record, "squad", Id(DeadhiveQueenSquadId));
        return record;
    }

    static FcsRecord FogPrinceSquad()
    {
        var record = Record(FcsRecordType.SquadTemplate, FogPrinceSquadId, "startoff- Fog Prince squad");
        record.Bools.Add("dont multiply", true);
        record.Bools.Add("regenerates", false);
        record.Ints.Add("num random chars", 0);
        record.Ints.Add("num random chars max", 0);
        References(record, "leader", Id(24), 1);
        record.References.Add("squad",
        [
            new FcsReference(Id(22), 3, 0, 0),
        ]);
        return record;
    }

    static FcsRecord FogPrinceStart()
    {
        var record = Record(FcsRecordType.NewGameStartoff, FogPrinceStartId, "Fog Prince");
        record.Bools.Add("force start pos", true);
        record.Ints.Add("money", 0);
        record.Ints.Add("start pos X", FogIslandsStartX);
        record.Ints.Add("start pos Z", FogIslandsStartZ);
        record.Strings.Add("description",
            "A Deadhive Prince and three Deadhive Workers starting in the Fog Islands.");
        record.Strings.Add("difficulty", "Default");
        record.Strings.Add("style", "RPG");
        record.References.Add("force race", DeadhiveForceRaces());
        References(record, "squad", Id(FogPrinceSquadId));
        return record;
    }

    /// <summary>Playable Deadhive forms offered on the Deadhive Queen start.</summary>
    static List<FcsReference> DeadhiveForceRaces() =>
    [
        new FcsReference(BaseDeadhiveWorker, 0, 0, 0),
        new FcsReference(BaseDeadhiveSoldier, 0, 0, 0),
        new FcsReference(BaseDeadhivePrince, 0, 0, 0),
        new FcsReference(Id(DeadhiveQueen), 0, 0, 0),
    ];

    /// <summary>Adult western / Southern / Deadhive forms offered on Exiled Queen and Exiled Troupe.</summary>
    static List<FcsReference> AdultHiveForceRaces() =>
    [
        new FcsReference(BaseHiveWorker, 0, 0, 0),
        new FcsReference(BaseHiveSoldier, 0, 0, 0),
        new FcsReference(BaseHivePrince, 0, 0, 0),
        new FcsReference(Id(WesternQueen), 0, 0, 0),
        new FcsReference(BaseSouthernWorker, 0, 0, 0),
        new FcsReference(BaseSouthernSoldier, 0, 0, 0),
        new FcsReference(BaseSouthernPrince, 0, 0, 0),
        new FcsReference(Id(SouthernQueen), 0, 0, 0),
        new FcsReference(BaseDeadhiveWorker, 0, 0, 0),
        new FcsReference(BaseDeadhiveSoldier, 0, 0, 0),
        new FcsReference(BaseDeadhivePrince, 0, 0, 0),
        new FcsReference(Id(DeadhiveQueen), 0, 0, 0),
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
        // Vanilla lists western Worker/Soldier/Prince only. Append Queen + Southern/Deadhive adults so all
        // exile starts share the same adult Hive / Southern Hive / Deadhive palette (kids come from KK/bridge).
        record.References.Add("force race",
        [
            new FcsReference(Id(WesternQueen), 0, 0, 0),
            new FcsReference(BaseSouthernWorker, 0, 0, 0),
            new FcsReference(BaseSouthernSoldier, 0, 0, 0),
            new FcsReference(BaseSouthernPrince, 0, 0, 0),
            new FcsReference(Id(SouthernQueen), 0, 0, 0),
            new FcsReference(BaseDeadhiveWorker, 0, 0, 0),
            new FcsReference(BaseDeadhiveSoldier, 0, 0, 0),
            new FcsReference(BaseDeadhivePrince, 0, 0, 0),
            new FcsReference(Id(DeadhiveQueen), 0, 0, 0),
        ]);
        return record;
    }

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
            "Organic hive dwellings and fittings: commune hut and queen throne.");
        References(record, "cost", Book, 2);
        References(record, "blueprint item", BlueprintItem);
        record.References.Add("enable buildings",
        [
            new FcsReference(HiveCommuneHut, 0, 0, 0),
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
    /// Pure Flags=1 merge that appends Hive Buildings onto an existing VENDOR_LIST's <c>blueprints</c> list
    /// without clobbering existing entries or needing vanilla base data at package time.
    /// The Mods-page option strips this entry from live rolls when Off.
    /// </summary>
    static FcsRecord VendorListAddBlueprint(string vendorListId, string name, string researchId, int weight)
    {
        var record = new FcsRecord
        {
            RecordType = FcsRecordType.VendorList,
            StringId = vendorListId,
            Name = name,
            Flags = 1,
        };
        record.References.Add("blueprints", [new FcsReference(researchId, weight, 0, 0)]);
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
        // Faces+ (and similar) shove Southern / Deadhive NPC races into western Hive. Strip those cross-group
        // leaks while preserving native Western Hive NPCs (including Hives Expanded's 1535109) for dialogue.
        record.References.Add("races",
        [
            FcsReference.Removed("57770-Newwworld.mod"),
            FcsReference.Removed("57771-Newwworld.mod"),
            FcsReference.Removed("57772-Newwworld.mod"),
            FcsReference.Removed("18915-small_changes_otto.mod"),
            FcsReference.Removed("42031-rebirth.mod"),
            FcsReference.Removed("42027-rebirth.mod"),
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
        // Vanilla Southern Hive already contains 57770-57772; append our explicit Southern Hive Queen (37).
        record.References.Add("races",
        [
            new FcsReference(Id(SouthernQueen), 0, 0, 0),
        ]);
        return record;
    }

    static FcsRecord DeadhiveRaceGroup()
    {
        var record = Record(FcsRecordType.RaceGroup, 44, "Deadhive");
        record.References.Add("races",
        [
            new FcsReference(BaseDeadhiveWorker, 0, 0, 0),
            new FcsReference(BaseDeadhiveSoldier, 0, 0, 0),
            new FcsReference(BaseDeadhivePrince, 0, 0, 0),
            new FcsReference(Id(DeadhiveQueen), 0, 0, 0),
        ]);
        return record;
    }

    static FcsRecord WordSwapAddOtherHives(string lineId, string name)
    {
        var record = new FcsRecord
        {
            RecordType = FcsRecordType.DialogueLine,
            StringId = lineId,
            Name = name,
            Flags = 1,
        };
        record.References.Add("target race",
        [
            new FcsReference(BaseSouthernWorker, 0, 0, 0),
            new FcsReference(BaseDeadhiveWorker, 0, 0, 0),
        ]);
        return record;
    }

    static FcsRecord RejectOtherHivesConditionRecord()
    {
        var record = Record(FcsRecordType.DialogAction, RejectOtherHivesCondition, "Western Hive rejects other Hives");
        record.Ints.Add("condition name", RejectOtherHivesConditionCode);
        record.Ints.Add("compare by", 0);
        record.Ints.Add("who", 1);
        return record;
    }

    static FcsRecord HiveShopSeeRejectLine(int id, string[] texts, string followUpLineId)
    {
        var record = HiveShopRejectLineBase(id, texts);
        References(record, "lines", followUpLineId);
        return record;
    }

    static FcsRecord HiveShopTalkRejectLine(int id) => HiveShopRejectLineBase(id,
    [
        "You are lost! No trade for lost ones!!",
        "Go away, Hiveless!",
        "Get out!",
        "Lost ones breed madness!",
        "Madness!",
    ]);

    static FcsRecord HiveShopRejectLineBase(int id, string[] texts)
    {
        var record = Record(FcsRecordType.DialogueLine, id, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 0);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        for (int i = 0; i < texts.Length; i++)
            record.Strings.Add(FormattableString.Invariant($"text{i}"), texts[i]);
        References(record, "conditions", Id(RejectOtherHivesCondition), 1);
        References(record, "target faction", PlayerFaction);
        record.References.Add("target race",
        [
            new FcsReference(BaseSouthernWorker, 0, 0, 0),
            new FcsReference(BaseDeadhiveWorker, 0, 0, 0),
        ]);
        return record;
    }

    static FcsRecord DialogueAddLine(string dialogueId, string name, string lineId)
    {
        var record = new FcsRecord
        {
            RecordType = FcsRecordType.Dialogue,
            StringId = dialogueId,
            Name = name,
            Flags = 1,
        };
        References(record, "lines", lineId);
        return record;
    }

    static FcsRecord DeadhiveRecruitConditionRecord()
    {
        var record = Record(FcsRecordType.DialogAction, DeadhiveRecruitCondition, "Deadhive speaker can recruit");
        record.Ints.Add("condition name", FogmanSpeakerRecruitmentConditionCode);
        record.Ints.Add("compare by", 0);
        record.Ints.Add("who", 1);
        return record;
    }

    static FcsRecord DeadhiveRecruitJoinEffectRecord()
    {
        var record = Record(FcsRecordType.DialogAction, DeadhiveRecruitJoinEffect, "Join squad with edit");
        record.Ints.Add("action name", DialogueActionJoinSquadWithEdit);
        return record;
    }

    static FcsRecord DeadhiveRecruitAcceptLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, DeadhiveRecruitAcceptLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 0);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "/WREE/!");
        References(record, "effects", Id(DeadhiveRecruitJoinEffect));
        return record;
    }

    static FcsRecord DeadhiveRecruitReplyLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, DeadhiveRecruitReplyLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 1);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "/WREE/! (recruit)");
        References(record, "lines", Id(DeadhiveRecruitAcceptLine));
        return record;
    }

    static FcsRecord DeadhiveRecruitLeaveLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, DeadhiveRecruitLeaveLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 1);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "...");
        return record;
    }

    static FcsRecord DeadhiveRecruitRootLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, DeadhiveRecruitRootLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 0);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "/WREE/!");
        References(record, "conditions", Id(DeadhiveRecruitCondition), 1);
        record.References.Add("lines",
        [
            new FcsReference(Id(DeadhiveRecruitReplyLine), 0, 0, 0),
            new FcsReference(Id(DeadhiveRecruitLeaveLine), 0, 0, 0),
        ]);
        return record;
    }

    static FcsRecord DeadhiveRecruitDialogueRecord()
    {
        var record = Record(FcsRecordType.Dialogue, DeadhiveRecruitDialogue, "Deadhive recruit talk");
        record.Bools.Add("for enemies", true);
        record.Bools.Add("locked", false);
        record.Bools.Add("monologue", false);
        record.Bools.Add("one at a time", false);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("target is type", 0);
        References(record, "lines", Id(DeadhiveRecruitRootLine));
        return record;
    }

    static FcsRecord GenericHiveRecruitConditionRecord()
    {
        var record = Record(FcsRecordType.DialogAction, GenericHiveRecruitCondition, "Hive speaker can recruit same Hive");
        record.Ints.Add("condition name", FogmanSpeakerRecruitmentConditionCode);
        record.Ints.Add("compare by", 0);
        record.Ints.Add("who", 1);
        return record;
    }

    static FcsRecord GenericHiveRecruitAcceptLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, GenericHiveRecruitAcceptLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 0);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "...");
        References(record, "effects", Id(DeadhiveRecruitJoinEffect));
        return record;
    }

    static FcsRecord GenericHiveRecruitReplyLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, GenericHiveRecruitReplyLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 1);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "Join the Hive (recruit)");
        References(record, "lines", Id(GenericHiveRecruitAcceptLine));
        return record;
    }

    static FcsRecord GenericHiveRecruitLeaveLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, GenericHiveRecruitLeaveLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 1);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "...");
        return record;
    }

    static FcsRecord GenericHiveRecruitRootLineRecord()
    {
        var record = Record(FcsRecordType.DialogueLine, GenericHiveRecruitRootLine, "DIALOGUE_LINE");
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("speaker", 0);
        record.Ints.Add("target is type", 0);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Strings.Add("text0", "...");
        References(record, "conditions", Id(GenericHiveRecruitCondition), 1);
        record.References.Add("lines",
        [
            new FcsReference(Id(GenericHiveRecruitReplyLine), 0, 0, 0),
            new FcsReference(Id(GenericHiveRecruitLeaveLine), 0, 0, 0),
        ]);
        return record;
    }

    static FcsRecord GenericHiveRecruitDialogueRecord()
    {
        var record = Record(FcsRecordType.Dialogue, GenericHiveRecruitDialogue, "Hive recruit talk");
        record.Bools.Add("for enemies", true);
        record.Bools.Add("locked", false);
        record.Bools.Add("monologue", false);
        record.Bools.Add("one at a time", false);
        record.Floats.Add("chance permanent", 100);
        record.Floats.Add("chance temporary", 100);
        record.Ints.Add("repetition limit", 0);
        record.Ints.Add("score bonus", 0);
        record.Ints.Add("target is type", 0);
        References(record, "lines", Id(GenericHiveRecruitRootLine));
        return record;
    }

    static FcsRecord DialoguePackageAddTalk(string packageId, string name, string dialogueId)
    {
        var record = new FcsRecord
        {
            RecordType = FcsRecordType.DialoguePackage,
            StringId = packageId,
            Name = name,
            Flags = 1,
        };
        References(record, "dialogs", dialogueId, DialogueEventPlayerTalkToMe);
        return record;
    }

    static FcsRecord Record(FcsRecordType type, int id, string name) => new()
    {
        RecordType = type,
        Id = id,
        Name = name,
        StringId = Id(id),
    };

    static string Id(int id) => FormattableString.Invariant($"{id}-PlayableHivers.mod");

    static void References(FcsRecord record, string category, string target, int value0 = 0)
    {
        record.References.Add(category, [new FcsReference(target, value0, 0, 0)]);
    }
}
