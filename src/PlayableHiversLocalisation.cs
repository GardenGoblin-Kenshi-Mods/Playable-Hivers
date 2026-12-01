using Meitou.Localisation;
using Meitou.Modding;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Thread-safe translation facade for Playable Hivers UI captions, simulation notices, and
/// <see cref="ShownText"/> display overrides. Defaults to English pass-through when constructed
/// without an active <see cref="ModContext"/> catalog (for example in headless unit tests).
/// </summary>
public sealed class PlayableHiversTranslator
{
    readonly Func<string, string>? _translate;
    readonly Func<string, object?[], string>? _translateFormat;
    readonly Func<string, string, string>? _translateIn;
    readonly ModTranslations? _ownCatalog;

    /// <summary>English pass-through translator used when no mod translation catalog is bound.</summary>
    public static PlayableHiversTranslator English { get; } = new(null, null, null, null);

    PlayableHiversTranslator(
        Func<string, string>? translate,
        Func<string, object?[], string>? translateFormat,
        Func<string, string, string>? translateIn,
        ModTranslations? ownCatalog)
    {
        _translate = translate;
        _translateFormat = translateFormat;
        _translateIn = translateIn;
        _ownCatalog = ownCatalog;
    }

    /// <summary>True when a Playable Hivers gettext catalog was loaded for the active language.</summary>
    public bool HasOwnCatalog => _ownCatalog is { Any: true };

    /// <summary>Creates a translator bound to <paramref name="context"/> and its mod-scoped gettext catalog.</summary>
    public static PlayableHiversTranslator FromContext(ModContext context, ModTranslations? ownCatalog)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new PlayableHiversTranslator(context.Tr, context.Tr, context.TrIn, ownCatalog);
    }

    /// <summary>Creates a translator backed directly by <paramref name="catalog"/> (useful in tests).</summary>
    internal static PlayableHiversTranslator FromCatalog(ModTranslations catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return new PlayableHiversTranslator(
            catalog.Tr,
            (english, args) => Loc.Format(catalog.Tr(english), args),
            catalog.TrIn,
            catalog);
    }

    /// <summary>Translates <paramref name="english"/> through the mod catalog, then game/Meitou catalogs, else unchanged.</summary>
    public string Tr(string english) => _translate is not null ? _translate(english) : english;

    /// <summary>Translates <paramref name="english"/> and formats 1-based placeholders (<c>{1}</c>, <c>{1,num=fix,p=1}</c>) with <paramref name="args"/>.</summary>
    public string TrFormat(string english, params object?[] args) =>
        _translateFormat is not null ? _translateFormat(english, args) : Loc.Format(english, args);

    /// <summary>Translates <paramref name="english"/> under gettext message context <paramref name="msgContext"/>.</summary>
    public string TrIn(string msgContext, string english) =>
        _translateIn is not null ? _translateIn(msgContext, english) : english;

    /// <summary>
    /// Looks up <paramref name="english"/> strictly in Playable Hivers' own gettext catalog without calling
    /// <see cref="Loc.Tr(string)"/>, safe for lock-free <see cref="ShownText"/> callbacks.
    /// </summary>
    internal string? FindOwn(string english, string? msgContext = null) =>
        _ownCatalog is { Any: true } ? _ownCatalog.Find(english, msgContext) : null;
}

/// <summary>
/// Shared gettext domain constant and canonical mod-owned FCS record / dialogue registries for Playable Hivers localization.
/// </summary>
public static class PlayableHiversLocalisation
{
    /// <summary>Gettext catalog domain (<c>locale/&lt;lang&gt;/LC_MESSAGES/playable-hivers.po</c>).</summary>
    public const string TranslationDomain = "playable-hivers";

    /// <summary>Gettext <c>msgctxt</c> for New Game start difficulty fallback (<c>Default</c>).</summary>
    public const string StartDifficultyContext = "start difficulty";

    /// <summary>Gettext <c>msgctxt</c> for New Game start play-style fallback (<c>RPG</c>).</summary>
    public const string StartStyleContext = "start style";

    /// <summary>Vanilla <c>Small House</c> research record used to mirror Kenshi's active translated <c>Core</c> research category.</summary>
    internal const string VanillaCoreResearchId = "1892-gamedata.base";

    /// <summary>Vanilla player faction ID used to identify sibling Western Hive shopkeeper rejection lines.</summary>
    internal const string PlayerFactionId = "204-gamedata.base";

    /// <summary>Playable Hivers <c>Hive Buildings</c> research record ID.</summary>
    internal const string HiveBuildingsResearchId = "47-PlayableHivers.mod";

    /// <summary>Playable Hivers Deadhive recruitment reply line ID (<c>/WREE/! (recruit)</c>).</summary>
    internal const string DeadhiveRecruitReplyLineId = "58-PlayableHivers.mod";

    /// <summary>Playable Hivers generic non-Deadhive Hive recruitment reply line ID (<c>Join the Hive (recruit)</c>).</summary>
    internal const string GenericHiveRecruitReplyLineId = "76-PlayableHivers.mod";

    /// <summary>Mod-owned FCS record IDs whose displayed <c>name</c> translates through Playable Hivers' gettext catalog.</summary>
    internal static readonly HashSet<string> TranslatableNameRecordIds = new(StringComparer.Ordinal)
    {
        // Race group
        "44-PlayableHivers.mod",
        // Core playable races (Western Queen, Southern Hive, Deadhive)
        "33-PlayableHivers.mod",
        "34-PlayableHivers.mod",
        "35-PlayableHivers.mod",
        "36-PlayableHivers.mod",
        "37-PlayableHivers.mod",
        "38-PlayableHivers.mod",
        "39-PlayableHivers.mod",
        "40-PlayableHivers.mod",
        "41-PlayableHivers.mod",
        // Optional runtime-cloned Hives Expanded Praetorian races
        HiverRaceRegistry.WesternPraetorianId,
        HiverRaceRegistry.SouthernPraetorianId,
        HiverRaceRegistry.DeadhivePraetorianId,
        // Character templates
        "10-PlayableHivers.mod",
        "11-PlayableHivers.mod",
        "12-PlayableHivers.mod",
        "13-PlayableHivers.mod",
        "16-PlayableHivers.mod",
        "17-PlayableHivers.mod",
        "18-PlayableHivers.mod",
        "19-PlayableHivers.mod",
        "20-PlayableHivers.mod",
        "22-PlayableHivers.mod",
        "23-PlayableHivers.mod",
        "24-PlayableHivers.mod",
        "64-PlayableHivers.mod",
        "65-PlayableHivers.mod",
        HivesExpanded.WesternPraetorianSpawnCharId,
        HivesExpanded.SouthernPraetorianSpawnCharId,
        HivesExpanded.DeadhivePraetorianSpawnCharId,
        // New Game starts
        "15-PlayableHivers.mod",
        "49-PlayableHivers.mod",
        "67-PlayableHivers.mod",
        // Research / blueprint
        HiveBuildingsResearchId,
    };

    /// <summary>Mod-owned <c>NEW_GAME_STARTOFF</c> record IDs whose <c>description</c>, <c>difficulty</c>, and <c>style</c> are localized.</summary>
    internal static readonly HashSet<string> CustomStartIds = new(StringComparer.Ordinal)
    {
        "15-PlayableHivers.mod",
        "49-PlayableHivers.mod",
        "67-PlayableHivers.mod",
    };

    /// <summary>Maps each cloned Playable Hivers race ID to its vanilla base source race ID for core-translated description passthrough.</summary>
    internal static readonly (string PlayableRaceId, string VanillaSourceRaceId)[] ClonedRaceSources =
    [
        ("33-PlayableHivers.mod", "57335-Newwworld.mod"),
        ("34-PlayableHivers.mod", "57772-Newwworld.mod"),
        ("35-PlayableHivers.mod", "57771-Newwworld.mod"),
        ("36-PlayableHivers.mod", "57770-Newwworld.mod"),
        ("37-PlayableHivers.mod", "57335-Newwworld.mod"),
        ("38-PlayableHivers.mod", "42027-rebirth.mod"),
        ("39-PlayableHivers.mod", "42031-rebirth.mod"),
        ("40-PlayableHivers.mod", "18915-small_changes_otto.mod"),
        ("41-PlayableHivers.mod", "57335-Newwworld.mod"),
    ];

    /// <summary>
    /// Maps each Playable Hivers Western Hive shopkeeper rejection line (<c>51</c>–<c>54</c>) to its parent vanilla
    /// <c>DIALOGUE</c> record and identifying sibling criteria so official vanilla translations from <c>context.Data</c>
    /// can be reused directly without duplicating or AI-translating vanilla dialogue prose.
    /// </summary>
    internal static readonly (string ModLineId, string ParentDialogueId, string? FollowUpLineId, string? KnownVanillaLineId)[]
        VanillaShopkeeperRejectionLines =
        [
            ("51-PlayableHivers.mod", "43329-rebirth.mod", "43347-rebirth.mod", null),
            ("52-PlayableHivers.mod", "43349-rebirth.mod", null, "43366-rebirth.mod"),
            ("53-PlayableHivers.mod", "96223-__Southern hive.mod", "96258-__Southern hive.mod", null),
            ("54-PlayableHivers.mod", "96266-__Southern hive.mod", null, "96271-__Southern hive.mod"),
        ];
}
