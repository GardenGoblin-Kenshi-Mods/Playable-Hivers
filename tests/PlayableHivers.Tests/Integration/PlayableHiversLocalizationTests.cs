using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Ui;
using Meitou.Game.Ui;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Population;
using PlayableHivers.Tests.Harness;
using Xunit;

namespace PlayableHivers.Tests.Integration;

/// <summary>Layer 2 integration tests verifying gettext catalog completeness, Mods-page settings translation, dynamic menu verbs, simulation notices, and ShownText record/dialogue localization across all supported Kenshi languages.</summary>
[Collection("HarmonyTests")]
public sealed class PlayableHiversLocalizationTests
{
    const string TranslationDomain = "playable-hivers";
    const string StartDifficultyContext = "start difficulty";
    const string StartStyleContext = "start style";

    static readonly string[] s_expectedRuntimeMsgIds =
    [
        FogmenFeedTypes.FeedVerbCaption,
        FogmenFeedTypes.TaskBarCaption,
        "Give birth",
        "Give birth — {1}",
        "Drone",
        "Soldier Drone",
        "Prince",
        "Queen",
        "Praetorian",
        "Queen hunger: {1} / {2}",
        "Cooldown: {1,num=fix,p=1} h remaining",
        "Select one caste to give birth.",
        "Hunger cost: {1}",
        "After birth: {1}",
        "Need {1} more hunger",
        "[X] Selected",
        "Selected: {1} — Cost: {2} (Queen: {3})",
        "Cancel",
        "Queen births are disabled in Playable Hivers settings.",
        "Queen offspring births are disabled in Playable Hivers settings.",
        "Praetorian births are disabled in Playable Hivers settings.",
        "Give birth requires a Playable Hivers player Queen.",
        "The Queen cannot give birth while unconscious.",
        "The Queen must belong to a player squad.",
        "Unknown Queen birth type.",
        "The Queen must wait {1,num=fix,p=1} more hour(s) before giving birth again.",
        "The Queen needs {1} hunger to give birth.",
        "Birth failed: the squad, faction, terrain or character record cannot accept the newborn.",
        "Already full.",
        "Nothing edible remains on this body.",
        "{1} (recruit)",
        "/WREE/! (recruit)",
        "Join the Hive (recruit)",
        "Incompatible mod detected: QueenBirth.mod (RE_Kenshi). Disable it — Playable Hivers replaces it natively.",
        "Incompatible mod detected: QueenBirthing.mod ([Meitou Client] Queen Birthing Port). Disable it — Playable Hivers replaces it natively.",
        "Incompatible mod detected: DarkHiveBirthing.mod (RE_Kenshi). Disable it — Playable Hivers handles Dark Hive Queen birthing natively.",
        "Load order warning: Animation - Collection Pack.mod is loaded after Hiver race/equipment mods. Move it above race and armor mods.",
        "Playable Hivers recovered {1} character(s) from a removed or disabled Hiver mod with stats, limbs, and gear intact.",
        "Playable Hivers migrated {1} character(s) from legacy cloned Hiver races onto base-game races.",
    ];

    static readonly string[] s_expectedRecordMsgIds =
    [
        "Deadhive",
        "Hive Queen",
        "Southern Hive Worker Drone",
        "Southern Hive Soldier Drone",
        "Southern Hive Prince",
        "Southern Hive Queen",
        "Deadhive Worker",
        "Deadhive Soldier",
        "Deadhive Prince",
        "Deadhive Queen",
        "Hive Praetorian",
        "Southern Hive Praetorian",
        "Deadhive Praetorian",
        "Worker Drone",
        "Hive Soldier Drone",
        "Hive Prince",
        "Exiled Queen",
        "Cast out from your brood with a single attendant drone and abandoned to the wastes. Build a new hive or perish.",
        "Exiled Troupe",
        "Three Hive castaways — Worker, Soldier Drone and Prince — left to scrap together a new brood in the wastes.",
        "Deadhive Queen, Deadhive Soldier, and three Deadhive Workers starting in the Fog Islands. Is it lore-friendly? Not at all, but it's fun. With default mod settings, you start hostile to civilized Kenshi yet friendly with, and capable of recruiting, fellow Fogmen. Likewise you can feed your Queen the residents of Kenshi as she births a new hive to cover the continent.",
        "Fog Prince",
        "A Deadhive Prince and three Deadhive Workers starting in the Fog Islands.",
        "Hive Buildings",
        "Organic hive dwellings and fittings: commune hut and queen throne.",
    ];

    static readonly HashSet<(string LangPrefix, string MsgId)> s_allowedCognates =
    [
        ("fr", "Races"),
        ("fr", "Prince"),
        ("it", "Drone"),
    ];

    [Fact]
    public void EveryNonEnglishKenshiSteamLanguageHasCompleteCatalog()
    {
        string modRoot = LocateModRoot();
        string[] nonEnglishCodes =
        [
            .. GameLanguage.SteamLanguages
                .Select(entry => entry.Code)
                .Where(code => !string.Equals(code, GameLanguage.DefaultCode, StringComparison.OrdinalIgnoreCase)),
        ];

        Assert.NotEmpty(nonEnglishCodes);

        (string? Context, string MsgId)[] expectedEntries = BuildExpectedCatalogEntries();

        foreach (string localeCode in nonEnglishCodes)
        {
            string shortCode = localeCode.Split('_')[0];
            foreach (string probeCode in new[] { localeCode, shortCode })
            {
                var translations = new ModTranslations();
                bool isLoaded = translations.Add(modRoot, TranslationDomain, probeCode);

                Assert.True(isLoaded, $"Expected gettext catalog for Kenshi language '{probeCode}' (from '{localeCode}').");
                Assert.True(translations.Any);

                foreach (var (context, msgId) in expectedEntries)
                {
                    string? translated = translations.Find(msgId, context);
                    Assert.False(
                        string.IsNullOrWhiteSpace(translated),
                        $"Missing translation in '{probeCode}' for context='{context ?? ""}' msgid='{msgId}'.");

                    if (!s_allowedCognates.Contains((shortCode, msgId)))
                        Assert.NotEqual(msgId, translated);

                    if (msgId.Contains("{1}", StringComparison.Ordinal))
                        Assert.Contains("{1}", translated, StringComparison.Ordinal);

                    if (msgId.Contains("{2}", StringComparison.Ordinal))
                        Assert.Contains("{2}", translated, StringComparison.Ordinal);

                    if (msgId.Contains("{3}", StringComparison.Ordinal))
                        Assert.Contains("{3}", translated, StringComparison.Ordinal);

                    if (msgId.Contains("{1,num=fix,p=1}", StringComparison.Ordinal))
                        Assert.Contains("{1,num=fix,p=1}", translated, StringComparison.Ordinal);

                    if (msgId.Contains("/WREE/", StringComparison.Ordinal))
                        Assert.Contains("/WREE/", translated, StringComparison.Ordinal);
                }

                // Guard against orphaned / stale msgid entries left behind in .po catalogs.
                string poPath = Path.Combine(modRoot, "locale", shortCode == "pt" ? "pt_BR" : (shortCode == "zh" ? "zh_CN" : shortCode), "LC_MESSAGES", $"{TranslationDomain}.po");
                if (File.Exists(poPath))
                {
                    var expectedKeys = expectedEntries
                        .Select(e => (Context: e.Context ?? "", e.MsgId))
                        .ToHashSet();
                    var actualKeys = ReadPoCatalogKeys(poPath);
                    var orphans = actualKeys.Except(expectedKeys).ToList();
                    Assert.True(
                        orphans.Count == 0,
                        $"Orphaned msgid entries in '{poPath}': {string.Join(", ", orphans.Select(o => $"({o.Context}, {o.MsgId})"))}");
                }
            }
        }
    }

    [Theory]
    [InlineData("en_GB")]
    [InlineData("pl_PL")]
    public void ModTranslationsFallsBackToEnglishWhenLocaleHasNoCatalog(string localeCode)
    {
        string modRoot = LocateModRoot();
        var translations = new ModTranslations();

        bool isLoaded = translations.Add(modRoot, TranslationDomain, localeCode);

        Assert.False(isLoaded);
        Assert.False(translations.Any);
        Assert.Equal(FogmenFeedTypes.FeedVerbCaption, translations.Text(FogmenFeedTypes.FeedVerbCaption));
        Assert.Equal("Playable Queens", translations.Text("Playable Queens"));
    }

    [Theory]
    [InlineData("fr_FR", false)]
    [InlineData("de_DE", false)]
    [InlineData("ja_JP", false)]
    [InlineData("zh_CN", false)]
    [InlineData("en_GB", true)]
    [InlineData("pl_PL", false)]
    public void ModInitializationTranslatesSettingsVerbsAndShownTextEndToEnd(string localeCode, bool isDefaultLanguage)
    {
        bool expectModTranslations = localeCode is "fr_FR" or "de_DE" or "ja_JP" or "zh_CN";
        var previousLanguage = Loc.Language;
        using var stagedFolder = StagedModFolder.Create(LocateModRoot());

        try
        {
            Loc.Use(new GameLanguage(
                Code: localeCode,
                IsDefault: isDefaultLanguage,
                OverlayFolder: null,
                MessagesDirectory: null,
                CoreTranslationFile: null,
                ModTranslationFile: null));

            var database = BuildSyntheticTranslatedDatabase();
            var population = new PopulationData { Db = database, Sites = [], Factions = [] };
            var registrations = new List<IDisposable>();
            try
            {
                var host = ModHost.Load(new ModHostOptions([stagedFolder.ModInfo], database, population, () => null));

                Assert.Empty(host.Refused);
                Assert.Single(host.Mods);
                var settingsGroup = Assert.Single(host.Settings);
                Assert.NotEmpty(settingsGroup.Settings);

                ModTranslations? registeredTranslations = null;
                var uiHost = new UiHost();
                uiHost.Diagnostic += diagnostic => throw new InvalidOperationException(
                    $"UI diagnostic in {diagnostic.Extension} ({diagnostic.Operation}): {diagnostic.Error}",
                    diagnostic.Error);
                registrations.AddRange(host.RegisterUi((extension, folder, texts) =>
                {
                    registeredTranslations ??= texts;
                    return uiHost.Register(extension, folder, texts);
                }));

                Assert.NotNull(registeredTranslations);
                Assert.Equal(expectModTranslations, registeredTranslations.Any);

                // Verify every Mods-page setting SubGroup, Label, and Hint translates (or stays English on fallback).
                string shortLocale = localeCode.Split('_')[0];
                foreach (var setting in settingsGroup.Settings)
                {
                    string shownSubGroup = registeredTranslations.Text(setting.SubGroup);
                    string shownLabel = registeredTranslations.Text(setting.Label);
                    string shownHint = registeredTranslations.Text(setting.Hint);

                    if (expectModTranslations)
                    {
                        if (!s_allowedCognates.Contains((shortLocale, setting.SubGroup)))
                            Assert.NotEqual(setting.SubGroup, shownSubGroup);
                        Assert.NotEqual(setting.Label, shownLabel);
                        Assert.NotEqual(setting.Hint, shownHint);
                    }
                    else
                    {
                        Assert.Equal(setting.SubGroup, shownSubGroup);
                        Assert.Equal(setting.Label, shownLabel);
                        Assert.Equal(setting.Hint, shownHint);
                    }
                }

                // Verify dynamic Queen birth verbs and static Feed verb through UiHost.CharacterMenuVerbs.
                using var testWorld = new MeitouTestWorld(publishSnapshots: true);
                var queenRaceRecord = database.Find("33-PlayableHivers.mod");
                var fogmanRaceRecord = database.Find("42027-rebirth.mod");
                Assert.NotNull(queenRaceRecord);
                Assert.NotNull(fogmanRaceRecord);

                var queen = testWorld.SpawnPlayer(
                    "Queen",
                    new Vector3(10f, 0f, 10f),
                    race: new RaceData { StringId = "33-PlayableHivers.mod", Name = "Hive Queen" },
                    appearance: new CharacterAppearance { Race = queenRaceRecord });
                var feeder = testWorld.SpawnPlayer(
                    "Fogman",
                    new Vector3(12f, 0f, 10f),
                    appearance: new CharacterAppearance { Race = fogmanRaceRecord });
                feeder.Cold.Medical!.Hunger = 1.5f;
                var corpse = testWorld.SpawnNpc("Bandit", new Vector3(14f, 0f, 10f), isDead: true);
                corpse.Cold.Race = new RaceData { StringId = "human-test", Name = "Human" };

                testWorld.RunTicks(1);

                var queenSnapshot = testWorld.World.Snapshot.Characters.Single(character => character.Id == queen.Id);
                var birthCommands = new List<SimCommand>();
                var queenMenu = new UiMenuContext(
                    queenSnapshot,
                    selected: [queen.Id],
                    cursor: Vector2.Zero,
                    shift: () => false,
                    tick: () => testWorld.World.Tick,
                    enqueue: birthCommands.Add);

                var queenVerbs = uiHost.CharacterMenuVerbs(queenMenu);
                var giveBirthVerb = Assert.Single(queenVerbs);
                if (expectModTranslations)
                    Assert.NotEqual("Give birth", giveBirthVerb.Caption);
                else
                    Assert.Equal("Give birth", giveBirthVerb.Caption);

                giveBirthVerb.Choose();
                var overlaySlots = new Dictionary<string, Meitou.Data.Ui.UiRect>(StringComparer.Ordinal)
                {
                    [UiSlots.Overlay] = new Meitou.Data.Ui.UiRect(0f, 0f, 1280f, 720f),
                };
                var modalControls = uiHost.Arrange(UiMode.Meitou, 1280, 720, new Meitou.Data.Ui.UiBindings(), overlaySlots);
                var droneCostControl = Assert.Single(modalControls, c => c.Name == "birth-card-cost-Worker");
                Assert.Contains("100", droneCostControl.Caption, StringComparison.Ordinal);
                if (expectModTranslations)
                    Assert.NotEqual("Hunger cost: 100", droneCostControl.Caption);
                else
                    Assert.Equal("Hunger cost: 100", droneCostControl.Caption);

                Assert.True(uiHost.Dispatch(Assert.Single(modalControls, c => c.Name == "birth-card-Worker")));
                var afterSelectControls = uiHost.Arrange(UiMode.Meitou, 1280, 720, new Meitou.Data.Ui.UiBindings(), overlaySlots);
                Assert.True(uiHost.Dispatch(Assert.Single(afterSelectControls, c => c.Name == "birth-confirm")));

                var birthCommand = Assert.IsType<QueenBirthCommand>(Assert.Single(birthCommands));
                Assert.Equal(queen.Id, birthCommand.Queen);
                Assert.Equal(BirthKind.Worker, birthCommand.Kind);

                // Register a FogmenFeedUi backed by the same ModTranslations instance to test Feed verb translation end-to-end.
                var feedUiHost = new UiHost();
                using var feedRegistration = feedUiHost.Register(
                    new FogmenFeedUi(new SettingsBridge(new HiveSettings()), (_, _) => [feeder.Id], _ => { }),
                    stagedFolder.ModInfo.Folder,
                    registeredTranslations);

                var corpseSnapshot = testWorld.World.Snapshot.Characters.Single(character => character.Id == corpse.Id);
                var feedCommands = new List<SimCommand>();
                var corpseMenu = new UiMenuContext(
                    corpseSnapshot,
                    selected: [feeder.Id],
                    cursor: Vector2.Zero,
                    shift: () => false,
                    tick: () => testWorld.World.Tick,
                    enqueue: feedCommands.Add);

                var feedVerbs = feedUiHost.CharacterMenuVerbs(corpseMenu);
                var feedVerb = Assert.Single(feedVerbs);
                if (expectModTranslations)
                    Assert.NotEqual(FogmenFeedTypes.FeedVerbCaption, feedVerb.Caption);
                else
                    Assert.Equal(FogmenFeedTypes.FeedVerbCaption, feedVerb.Caption);

                feedVerb.Choose();
                var feedCommand = Assert.IsType<FogmenFeedCommand>(Assert.Single(feedCommands));
                Assert.Equal(feeder.Id, feedCommand.Feeder);
                Assert.Equal(corpse.Id, feedCommand.Target);

                // Verify ShownText.Record localization for races, race groups, starts, research, and passthroughs.
                string shownDeadhiveGroup = ShownText.Record("44-PlayableHivers.mod", "Deadhive");
                string shownQueenRace = ShownText.Record("33-PlayableHivers.mod", "Hive Queen");
                string shownStartName = ShownText.Record("15-PlayableHivers.mod", "Exiled Queen");
                string shownStartDesc = ShownText.Record(
                    "15-PlayableHivers.mod",
                    "Cast out from your brood with a single attendant drone and abandoned to the wastes. Build a new hive or perish.",
                    "description");
                string shownResearchName = ShownText.Record("47-PlayableHivers.mod", "Hive Buildings");

                if (expectModTranslations)
                {
                    Assert.NotEqual("Deadhive", shownDeadhiveGroup);
                    Assert.NotEqual("Hive Queen", shownQueenRace);
                    Assert.NotEqual("Exiled Queen", shownStartName);
                    Assert.NotEqual(
                        "Cast out from your brood with a single attendant drone and abandoned to the wastes. Build a new hive or perish.",
                        shownStartDesc);
                    Assert.NotEqual("Hive Buildings", shownResearchName);
                }
                else
                {
                    Assert.Equal("Deadhive", shownDeadhiveGroup);
                    Assert.Equal("Hive Queen", shownQueenRace);
                    Assert.Equal("Exiled Queen", shownStartName);
                    Assert.Equal("Hive Buildings", shownResearchName);
                }

                // Core-translated passthroughs from context.Data (active even for community translations without a .po catalog).
                Assert.Equal("CORE_TRANSLATED_CATEGORY", ShownText.Record("47-PlayableHivers.mod", "Core", "category"));
                Assert.Equal("CORE_TRANSLATED_DIFFICULTY", ShownText.Record("15-PlayableHivers.mod", "Default", "difficulty"));
                Assert.Equal("CORE_TRANSLATED_STYLE", ShownText.Record("15-PlayableHivers.mod", "RPG", "style"));
                Assert.Equal("CORE_TRANSLATED_QUEEN_DESC", ShownText.Record("33-PlayableHivers.mod", "English queen desc", "description"));

                // Vanilla Western Hive shopkeeper rejection lines reuse official core translations directly from context.Data.
                Assert.Equal(
                    "CORE_SHOP_SEE_0",
                    ShownText.Of(ShownTextKind.DialogueLine, "51-PlayableHivers.mod", "....Hive!"));
                Assert.Equal(
                    "CORE_SHOP_SEE_1",
                    ShownText.Of(ShownTextKind.DialogueLine, "51-PlayableHivers.mod", "Gaah!"));
                Assert.Equal(
                    "CORE_SHOP_TALK_0",
                    ShownText.Of(ShownTextKind.DialogueLine, "52-PlayableHivers.mod", "You are lost! No trade for lost ones!!"));
                Assert.Equal(
                    "CORE_ROBO_SEE_0",
                    ShownText.Of(ShownTextKind.DialogueLine, "53-PlayableHivers.mod", "....You are Hive...?"));
                Assert.Equal(
                    "CORE_ROBO_TALK_1",
                    ShownText.Of(ShownTextKind.DialogueLine, "54-PlayableHivers.mod", "Go away, Hiveless!"));

                // Unrelated vanilla records remain untouched.
                Assert.Equal("Greenlander", ShownText.Record("15-gamedata.base", "Greenlander"));
            }
            finally
            {
                foreach (var registration in registrations)
                    registration.Dispose();
                new Harmony(stagedFolder.ModId).UnpatchAll(stagedFolder.ModId);
                HarmonyTestScope.ResetSharedRuntimeState();
            }
        }
        finally
        {
            Loc.Use(previousLanguage);
        }
    }

    [Fact]
    public void BirthSystemPostsUpdatedQueenNoticeInEnglish()
    {
        var bridge = new SettingsBridge(new HiveSettings());
        var birthSystem = new BirthSystem(
            spawnIntoPlayerSquad: (_, _, _, _) => CharacterId.None,
            openCharacterEditor: (_, _) => { },
            log: _ => { },
            offspring: new OffspringHub(),
            settings: bridge);

        using var testWorld = new MeitouTestWorld(modSystems: [birthSystem]);
        var nonQueen = testWorld.SpawnPlayer("Worker", new Vector3(10f, 0f, 10f));

        testWorld.World.Commands.Enqueue(new QueenBirthCommand(nonQueen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);

        var messages = testWorld.World.TakeMessages();
        Assert.Contains("Give birth requires a Playable Hivers player Queen.", messages);
    }

    [Fact]
    public void SimulationNoticesTaskBarAndRecruitMirrorTranslateWithoutChangingStateHash()
    {
        var frenchCatalog = new ModTranslations();
        Assert.True(frenchCatalog.Add(LocateModRoot(), TranslationDomain, "fr_FR"));
        var frenchTranslator = PlayableHiversTranslator.FromCatalog(frenchCatalog);

        // 1. BirthSystem notices + deterministic StateHash invariance across English vs French.
        ulong englishBirthHash = RunBirthNoticeAndCooldownScenario(PlayableHiversTranslator.English, out var englishBirthNotices);
        ulong frenchBirthHash = RunBirthNoticeAndCooldownScenario(frenchTranslator, out var frenchBirthNotices);

        Assert.Equal(englishBirthHash, frenchBirthHash);
        Assert.Equal(englishBirthNotices.Count, frenchBirthNotices.Count);
        Assert.Contains("The Queen needs 100 hunger to give birth.", englishBirthNotices);
        Assert.Contains("La Reine a besoin de 100 de faim pour donner naissance.", frenchBirthNotices);
        Assert.Contains("The Queen cannot give birth while unconscious.", englishBirthNotices);
        Assert.Contains("La Reine ne peut pas donner naissance tant qu'elle est inconsciente.", frenchBirthNotices);
        Assert.Contains(englishBirthNotices, msg => msg.Contains("more hour(s) before giving birth again.", StringComparison.Ordinal));
        Assert.Contains(frenchBirthNotices, msg => msg.Contains("heure(s) avant de pouvoir donner naissance à nouveau.", StringComparison.Ordinal));

        // 2. FogmenFeedSystem notices + overhead ModTaskBar caption + StateHash invariance.
        ulong englishFeedHash = RunFeedNoticeAndBarScenario(PlayableHiversTranslator.English, out var englishFeedNotices, out string? englishBar);
        ulong frenchFeedHash = RunFeedNoticeAndBarScenario(frenchTranslator, out var frenchFeedNotices, out string? frenchBar);

        Assert.Equal(englishFeedHash, frenchFeedHash);
        Assert.Contains("Already full.", englishFeedNotices);
        Assert.Contains("Déjà rassasié.", frenchFeedNotices);
        Assert.Equal("Feeding", englishBar);
        Assert.Equal("Se nourrit", frenchBar);

        // 3. Recruitment choice mirror formatting.
        FogmenTalkRuntime.Bind(new SettingsBridge(new HiveSettings()), translator: frenchTranslator);
        try
        {
            Assert.Equal("WWRRREEEEEEE! (recruter)", FogmenTalkRuntime.TranslateRecruitChoice("WWRRREEEEEEE!"));
        }
        finally
        {
            FogmenTalkRuntime.Bind(new SettingsBridge(new HiveSettings()), translator: PlayableHiversTranslator.English);
        }

        // 4. PlayableHiversTextUi falls back to .po for start difficulty/style when core DB has no translated Wanderer.
        var fallbackTextUi = new PlayableHiversTextUi(database: null, frenchTranslator);
        Assert.Equal(
            "Par défaut",
            fallbackTextUi.ResolveShownText(new ShownTextContext(ShownTextKind.Record, "15-PlayableHivers.mod", "Default", "", "difficulty")));
        Assert.Equal(
            "Jeu de rôle",
            fallbackTextUi.ResolveShownText(new ShownTextContext(ShownTextKind.Record, "15-PlayableHivers.mod", "RPG", "", "style")));
    }

    [Fact]
    public void InterClanFeedingDiplomacyAndEatenAliveNoticesTranslateThroughMeitouAndCoreCatalogs()
    {
        var previousLanguage = Loc.Language;
        string tempMessagesDir = Path.Combine(Path.GetTempPath(), $"ph-eaten-loc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempMessagesDir);
        try
        {
            File.WriteAllText(
                Path.Combine(tempMessagesDir, "main.po"),
                "msgid \"\"\nmsgstr \"\"\n\"Content-Type: text/plain; charset=UTF-8\\n\"\n\n" +
                "msgid \"{1} has been eaten alive.\"\nmsgstr \"{1} a été dévoré vivant.\"\n");

            foreach (var entry in GameLanguage.SteamLanguages)
            {
                if (string.Equals(entry.Code, GameLanguage.DefaultCode, StringComparison.OrdinalIgnoreCase))
                    continue;

                Loc.Use(new GameLanguage(
                    Code: entry.Code,
                    IsDefault: false,
                    OverlayFolder: null,
                    MessagesDirectory: tempMessagesDir,
                    CoreTranslationFile: null,
                    ModTranslationFile: null));

                var catalog = new ModTranslations();
                var translator = PlayableHiversTranslator.FromCatalog(catalog);

                string notAtWar = translator.TrFormat("You are not at war with {1}.", "Southern Clan");
                string leadersOnly = translator.Tr("Only your faction's leaders can declare war.");
                string declaredWar = translator.TrFormat("{1} declared war on {2}.", "Deadhive", "Southern Clan");
                string eatenAlive = translator.TrFormat("{1} has been eaten alive.", "Beeps");

                Assert.NotEqual("You are not at war with Southern Clan.", notAtWar);
                Assert.NotEqual("Only your faction's leaders can declare war.", leadersOnly);
                Assert.NotEqual("Deadhive declared war on Southern Clan.", declaredWar);
                Assert.Equal("Beeps a été dévoré vivant.", eatenAlive);
            }
        }
        finally
        {
            Loc.Use(previousLanguage);
            if (Directory.Exists(tempMessagesDir))
                Directory.Delete(tempMessagesDir, recursive: true);
        }
    }

    static ulong RunBirthNoticeAndCooldownScenario(PlayableHiversTranslator translator, out List<string> notices)
    {
        notices = [];
        var settings = new HiveSettings { BirthCooldownHours = 4, QueenUnconsciousAfterBirth = true };
        var bridge = new SettingsBridge(settings);
        var queenRace = new RaceData { StringId = "33-PlayableHivers.mod", Name = "Hive Queen" };

        CharacterId SpawnStub(World world, int squadId, string recordId, Vector2 pos)
        {
            var spawned = world.Characters.Spawn(
                new CharacterHot { Alive = true, Position = new Vector3(pos.X, 0f, pos.Y), MaxSpeed = 50f, WalkSpeed = 20f },
                new CharacterCold
                {
                    Name = recordId,
                    IsPlayer = true,
                    Faction = 0,
                    SquadId = squadId,
                    Medical = new MedicalState([new HealthPart(new BodyPartTemplate { StringId = "chest", Name = "Chest" }, 100, 100f)]),
                },
                world.Tick);
            return spawned;
        }

        var birthSystem = new BirthSystem(SpawnStub, (_, _) => { }, _ => { }, new OffspringHub(), bridge, translator);
        using var testWorld = new MeitouTestWorld(modSystems: [birthSystem]);
        var queen = testWorld.SpawnPlayer("Queen", new Vector3(10f, 0f, 10f), race: queenRace);

        // Insufficient hunger notice
        queen.Cold.Medical!.Hunger = 0.2f;
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        notices.AddRange(testWorld.World.TakeMessages());

        // Successful birth records cooldown
        queen.Cold.Medical.Hunger = 2.5f;
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        notices.AddRange(testWorld.World.TakeMessages());

        // Immediate second birth while still knocked out triggers unconscious notice
        queen.Cold.Medical.Hunger = 2.5f;
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        notices.AddRange(testWorld.World.TakeMessages());

        // Waking up and immediately retrying triggers cooldown notice
        queen.Cold.Medical.WakeUp();
        testWorld.World.Commands.Enqueue(new QueenBirthCommand(queen.Id, BirthKind.Worker) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        notices.AddRange(testWorld.World.TakeMessages());

        var hasher = new StateHasher();
        birthSystem.Hash(ref hasher);
        return hasher.Value;
    }

    static ulong RunFeedNoticeAndBarScenario(
        PlayableHiversTranslator translator,
        out List<string> notices,
        out string? activeTaskBarCaption)
    {
        notices = [];
        var settings = new HiveSettings { DeadhiveConsumeCorpses = true };
        var bridge = new SettingsBridge(settings);
        var feedSystem = new FogmenFeedSystem(data: null, bridge, _ => { }, translator: translator);
        using var testWorld = new MeitouTestWorld(modSystems: [feedSystem]);

        var fogRace = new RaceData { StringId = PlayableHivers.Compatibility.HiverRaceRegistry.DeadhiveWorkerId, Name = "Deadhive Worker" };
        var humanRace = new RaceData { StringId = "human-test", Name = "Human" };

        var feeder = testWorld.SpawnPlayer("Fog", new Vector3(0f, 0f, 0f), race: fogRace);
        var corpse = testWorld.SpawnNpc("Bandit", new Vector3(2f, 0f, 0f), isDead: true);
        corpse.Cold.Race = humanRace;

        // Already full notice
        feeder.Cold.Medical!.Hunger = 3.0f;
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(1);
        notices.AddRange(testWorld.World.TakeMessages());

        // Hungry feed starts and sets localized ModTaskBar caption
        feeder.Cold.Medical.Hunger = 1.0f;
        testWorld.World.Commands.Enqueue(new FogmenFeedCommand(feeder.Id, corpse.Id) { Tick = testWorld.World.Tick });
        testWorld.RunTicks(2);
        activeTaskBarCaption = feeder.Cold.ModTaskBar?.Text;

        var hasher = new StateHasher();
        feedSystem.Hash(ref hasher);
        return hasher.Value;
    }

    static (string? Context, string MsgId)[] BuildExpectedCatalogEntries()
    {
        var entries = new List<(string? Context, string MsgId)>();
        var seen = new HashSet<(string? Context, string MsgId)>();

        void Add(string? context, string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            if (seen.Add((context, text)))
                entries.Add((context, text));
        }

        foreach (var property in typeof(HiveSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<SettingAttribute>() is not { } attribute)
                continue;

            Add(null, attribute.SubGroup);
            Add(null, attribute.Label);
            Add(null, attribute.Hint);
        }

        foreach (string msgId in s_expectedRuntimeMsgIds)
            Add(null, msgId);

        foreach (string msgId in s_expectedRecordMsgIds)
            Add(null, msgId);

        Add(StartDifficultyContext, "Default");
        Add(StartStyleContext, "RPG");

        return [.. entries];
    }

    static GameDatabase BuildSyntheticTranslatedDatabase()
    {
        var baseFile = new FcsFile { Author = "Test", Description = "Synthetic core", NextId = 1 };

        // Vanilla source race with translated description
        var sourceQueen = new FcsRecord { RecordType = FcsRecordType.Race, StringId = "57335-Newwworld.mod", Name = "Hive Queen" };
        sourceQueen.Strings["description"] = "CORE_TRANSLATED_QUEEN_DESC";
        baseFile.Records.Add(sourceQueen);

        // Vanilla Wanderer start with translated difficulty and style
        var wanderer = new FcsRecord { RecordType = FcsRecordType.NewGameStartoff, StringId = "100-gamedata.base", Name = NewGameStart.DefaultName };
        wanderer.Strings["difficulty"] = "CORE_TRANSLATED_DIFFICULTY";
        wanderer.Strings["style"] = "CORE_TRANSLATED_STYLE";
        baseFile.Records.Add(wanderer);

        // Vanilla Core research record with translated category
        var smallHouse = new FcsRecord { RecordType = FcsRecordType.Research, StringId = "1892-gamedata.base", Name = "Small House" };
        smallHouse.Strings["category"] = "CORE_TRANSLATED_CATEGORY";
        baseFile.Records.Add(smallHouse);

        // Vanilla Western Hive shopkeeper rejection dialogues + translated sibling lines
        var vanillaShopSee = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "43346-rebirth.mod", Name = "DIALOGUE_LINE" };
        vanillaShopSee.Strings["text0"] = "CORE_SHOP_SEE_0";
        vanillaShopSee.Strings["text1"] = "CORE_SHOP_SEE_1";
        vanillaShopSee.References["lines"] = [new FcsReference("43347-rebirth.mod", 0, 0, 0)];
        baseFile.Records.Add(vanillaShopSee);

        var vanillaShopTalk = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "43366-rebirth.mod", Name = "DIALOGUE_LINE" };
        vanillaShopTalk.Strings["text0"] = "CORE_SHOP_TALK_0";
        vanillaShopTalk.Strings["text1"] = "CORE_SHOP_TALK_1";
        vanillaShopTalk.Strings["text2"] = "CORE_SHOP_TALK_2";
        vanillaShopTalk.Strings["text3"] = "CORE_SHOP_TALK_3";
        vanillaShopTalk.Strings["text4"] = "CORE_SHOP_TALK_4";
        vanillaShopTalk.References["target faction"] = [new FcsReference("204-gamedata.base", 0, 0, 0)];
        baseFile.Records.Add(vanillaShopTalk);

        var vanillaRoboSee = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "96257-__Southern hive.mod", Name = "DIALOGUE_LINE" };
        vanillaRoboSee.Strings["text0"] = "CORE_ROBO_SEE_0";
        vanillaRoboSee.References["lines"] = [new FcsReference("96258-__Southern hive.mod", 0, 0, 0)];
        baseFile.Records.Add(vanillaRoboSee);

        var vanillaRoboTalk = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "96271-__Southern hive.mod", Name = "DIALOGUE_LINE" };
        vanillaRoboTalk.Strings["text0"] = "CORE_ROBO_TALK_0";
        vanillaRoboTalk.Strings["text1"] = "CORE_ROBO_TALK_1";
        vanillaRoboTalk.Strings["text2"] = "CORE_ROBO_TALK_2";
        vanillaRoboTalk.Strings["text3"] = "CORE_ROBO_TALK_3";
        vanillaRoboTalk.Strings["text4"] = "CORE_ROBO_TALK_4";
        vanillaRoboTalk.References["target faction"] = [new FcsReference("204-gamedata.base", 0, 0, 0)];
        baseFile.Records.Add(vanillaRoboTalk);

        // Playable Hivers mod records
        var queenRace = new FcsRecord { RecordType = FcsRecordType.Race, StringId = "33-PlayableHivers.mod", Name = "Hive Queen" };
        queenRace.Strings["description"] = "English queen desc";
        baseFile.Records.Add(queenRace);

        baseFile.Records.Add(new FcsRecord { RecordType = FcsRecordType.Race, StringId = "42027-rebirth.mod", Name = "Deadhive Worker" });
        baseFile.Records.Add(new FcsRecord { RecordType = FcsRecordType.RaceGroup, StringId = "44-PlayableHivers.mod", Name = "Deadhive" });

        var phShopSee = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "51-PlayableHivers.mod", Name = "DIALOGUE_LINE" };
        phShopSee.Strings["text0"] = "....Hive!";
        phShopSee.Strings["text1"] = "Gaah!";
        baseFile.Records.Add(phShopSee);

        var phShopTalk = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "52-PlayableHivers.mod", Name = "DIALOGUE_LINE" };
        phShopTalk.Strings["text0"] = "You are lost! No trade for lost ones!!";
        phShopTalk.Strings["text1"] = "Go away, Hiveless!";
        phShopTalk.Strings["text2"] = "Get out!";
        phShopTalk.Strings["text3"] = "Lost ones breed madness!";
        phShopTalk.Strings["text4"] = "Madness!";
        baseFile.Records.Add(phShopTalk);

        var phRoboSee = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "53-PlayableHivers.mod", Name = "DIALOGUE_LINE" };
        phRoboSee.Strings["text0"] = "....You are Hive...?";
        baseFile.Records.Add(phRoboSee);

        var phRoboTalk = new FcsRecord { RecordType = FcsRecordType.DialogueLine, StringId = "54-PlayableHivers.mod", Name = "DIALOGUE_LINE" };
        phRoboTalk.Strings["text0"] = "You are lost! No trade for lost ones!!";
        phRoboTalk.Strings["text1"] = "Go away, Hiveless!";
        phRoboTalk.Strings["text2"] = "Get out!";
        phRoboTalk.Strings["text3"] = "Lost ones breed madness!";
        phRoboTalk.Strings["text4"] = "Madness!";
        baseFile.Records.Add(phRoboTalk);

        var dShopSee = new FcsRecord { RecordType = FcsRecordType.Dialogue, StringId = "43329-rebirth.mod", Name = "hive shopkeep sees" };
        dShopSee.References["lines"] = [new FcsReference("43346-rebirth.mod", 0, 0, 0), new FcsReference("51-PlayableHivers.mod", 0, 0, 0)];
        baseFile.Records.Add(dShopSee);

        var dShopTalk = new FcsRecord { RecordType = FcsRecordType.Dialogue, StringId = "43349-rebirth.mod", Name = "hive shop talk" };
        dShopTalk.References["lines"] = [new FcsReference("43366-rebirth.mod", 0, 0, 0), new FcsReference("52-PlayableHivers.mod", 0, 0, 0)];
        baseFile.Records.Add(dShopTalk);

        var dRoboSee = new FcsRecord { RecordType = FcsRecordType.Dialogue, StringId = "96223-__Southern hive.mod", Name = "Robotics hive i see neutral" };
        dRoboSee.References["lines"] = [new FcsReference("96257-__Southern hive.mod", 0, 0, 0), new FcsReference("53-PlayableHivers.mod", 0, 0, 0)];
        baseFile.Records.Add(dRoboSee);

        var dRoboTalk = new FcsRecord { RecordType = FcsRecordType.Dialogue, StringId = "96266-__Southern hive.mod", Name = "Hive robo shopkeep talk to" };
        dRoboTalk.References["lines"] = [new FcsReference("96271-__Southern hive.mod", 0, 0, 0), new FcsReference("54-PlayableHivers.mod", 0, 0, 0)];
        baseFile.Records.Add(dRoboTalk);

        string tempDir = Directory.CreateTempSubdirectory("ph-loc-db-").FullName;
        try
        {
            string modPath = Path.Combine(tempDir, "synthetic.mod");
            FcsWriter.WriteFile(baseFile, modPath);
            var order = new LoadOrder();
            order.Entries.Add(new LoadOrderEntry("synthetic.mod", modPath));
            return GameDatabase.Load(order);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    static string LocateModRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            string manifestPath = Path.Combine(current.FullName, ModList.CodeManifestFile);
            if (File.Exists(manifestPath))
                return current.FullName;

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Playable Hivers root containing meitou.json.");
    }

    sealed class StagedModFolder : IDisposable
    {
        readonly string _root;

        StagedModFolder(string root, string modId, ModInfo modInfo)
        {
            _root = root;
            ModId = modId;
            ModInfo = modInfo;
        }

        public string ModId { get; }

        public ModInfo ModInfo { get; }

        public static StagedModFolder Create(string modRoot)
        {
            string root = Directory.CreateTempSubdirectory("playable-hivers-loc-").FullName;
            string modFolder = Directory.CreateDirectory(Path.Combine(root, "PlayableHivers")).FullName;

            string localeSource = Path.Combine(modRoot, "locale");
            if (Directory.Exists(localeSource))
                CopyDirectory(localeSource, Path.Combine(modFolder, "locale"));

            string suffix = Guid.NewGuid().ToString("N");
            string modId = $"playable-hivers-loc-probe-{suffix}";
            string probeAssemblyName = $"PlayableHiversLocalizationProbe_{suffix}";
            string probeAssemblyFile = probeAssemblyName + ".dll";
            string probeTypeName = "PlayableHiversLocalizationProbe";
            EmitDelegatingEntryAssembly(Path.Combine(modFolder, probeAssemblyFile), probeAssemblyName, probeTypeName);

            string manifestJson = $$"""
                {
                  "id": "{{modId}}",
                  "apiVersion": {{ModApi.Version}},
                  "version": "0.0.1",
                  "assemblies": ["{{probeAssemblyFile}}"],
                  "entry": "{{probeTypeName}}"
                }
                """;
            File.WriteAllText(Path.Combine(modFolder, ModList.CodeManifestFile), manifestJson);

            string modFilePath = Path.Combine(modFolder, "PlayableHivers.mod");
            File.WriteAllBytes(modFilePath, []);

            var modInfo = new ModInfo("PlayableHivers", modFilePath, ModSource.Local);
            return new StagedModFolder(root, modId, modInfo);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_root))
                    Directory.Delete(_root, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        static void EmitDelegatingEntryAssembly(string destinationPath, string assemblyName, string typeName)
        {
            var assemblyBuilder = new PersistedAssemblyBuilder(new AssemblyName(assemblyName), typeof(object).Assembly);
            var moduleBuilder = assemblyBuilder.DefineDynamicModule(assemblyName);
            var typeBuilder = moduleBuilder.DefineType(
                typeName,
                TypeAttributes.Public | TypeAttributes.Sealed | TypeAttributes.Class,
                typeof(object),
                [typeof(IMod)]);

            typeBuilder.DefineDefaultConstructor(MethodAttributes.Public);

            var initializeMethod = typeBuilder.DefineMethod(
                nameof(IMod.Initialize),
                MethodAttributes.Public | MethodAttributes.Virtual | MethodAttributes.Final | MethodAttributes.HideBySig | MethodAttributes.NewSlot,
                typeof(void),
                [typeof(ModContext)]);

            var modCtor = typeof(PlayableHiversMod).GetConstructor(Type.EmptyTypes)
                ?? throw new InvalidOperationException("PlayableHiversMod requires a public parameterless constructor.");
            var modInitialize = typeof(PlayableHiversMod).GetMethod(nameof(IMod.Initialize), [typeof(ModContext)])
                ?? throw new InvalidOperationException("PlayableHiversMod.Initialize(ModContext) was not found.");

            var il = initializeMethod.GetILGenerator();
            il.Emit(OpCodes.Newobj, modCtor);
            il.Emit(OpCodes.Ldarg_1);
            il.Emit(OpCodes.Callvirt, modInitialize);
            il.Emit(OpCodes.Ret);

            typeBuilder.CreateType();
            assemblyBuilder.Save(destinationPath);
        }

        static void CopyDirectory(string sourceDirectory, string destinationDirectory)
        {
            Directory.CreateDirectory(destinationDirectory);
            foreach (string file in Directory.EnumerateFiles(sourceDirectory))
                File.Copy(file, Path.Combine(destinationDirectory, Path.GetFileName(file)), overwrite: true);

            foreach (string subDirectory in Directory.EnumerateDirectories(sourceDirectory))
                CopyDirectory(subDirectory, Path.Combine(destinationDirectory, Path.GetFileName(subDirectory)));
        }
    }

    static HashSet<(string Context, string MsgId)> ReadPoCatalogKeys(string poPath)
    {
        var result = new HashSet<(string Context, string MsgId)>();
        string? currentContext = null;
        string? currentMsgId = null;
        string? activeField = null;

        void Flush()
        {
            if (currentMsgId is not null && currentMsgId.Length > 0)
                result.Add((currentContext ?? "", currentMsgId));

            currentContext = null;
            currentMsgId = null;
            activeField = null;
        }

        static string UnquotePo(string text)
        {
            int first = text.IndexOf('"');
            int last = text.LastIndexOf('"');
            if (first < 0 || last <= first)
                return "";

            var sb = new System.Text.StringBuilder(last - first);
            for (int i = first + 1; i < last; i++)
            {
                if (text[i] == '\\' && i + 1 < last)
                {
                    i++;
                    sb.Append(text[i] switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '"' => '"',
                        '\\' => '\\',
                        var other => other,
                    });
                }
                else
                {
                    sb.Append(text[i]);
                }
            }

            return sb.ToString();
        }

        foreach (string rawLine in File.ReadLines(poPath))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                Flush();
                continue;
            }

            if (line.StartsWith('#'))
                continue;

            if (line.StartsWith("msgctxt ", StringComparison.Ordinal))
            {
                if (currentMsgId is not null)
                    Flush();
                currentContext = UnquotePo(line["msgctxt ".Length..]);
                activeField = "msgctxt";
            }
            else if (line.StartsWith("msgid ", StringComparison.Ordinal))
            {
                currentMsgId = UnquotePo(line["msgid ".Length..]);
                activeField = "msgid";
            }
            else if (line.StartsWith("msgstr", StringComparison.Ordinal))
            {
                activeField = "msgstr";
            }
            else if (line.StartsWith('"'))
            {
                string part = UnquotePo(line);
                if (activeField == "msgctxt")
                    currentContext = (currentContext ?? "") + part;
                else if (activeField == "msgid")
                    currentMsgId = (currentMsgId ?? "") + part;
            }
        }

        Flush();
        return result;
    }
}
