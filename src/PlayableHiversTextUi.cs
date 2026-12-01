using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Game.Ui;
using Meitou.Localisation;

namespace PlayableHivers;

/// <summary>
/// Display-only <see cref="ShownText"/> provider translating Playable Hivers' mod-owned FCS records
/// (race group, races, character templates, New Game starts, Hive Buildings research) and reusing Kenshi's
/// active core/community translations for vanilla Western Hive shopkeeper rejection lines, cloned race
/// descriptions, <c>Wanderer</c> start metadata, and the <c>Core</c> research category.
/// Never mutates <see cref="GameDatabase"/>, save files, or simulation state hashes.
/// </summary>
public sealed class PlayableHiversTextUi : IUiExtension
{
    readonly PlayableHiversTranslator _translator;
    readonly Dictionary<string, string> _coreRaceDescriptions;
    readonly Dictionary<(string LineId, string EnglishText), string> _vanillaShopkeeperLines;
    readonly string? _coreResearchCategory;
    readonly string? _coreStartDifficulty;
    readonly string? _coreStartStyle;
    readonly bool _hasAnyOverrides;

    /// <summary>Builds the display-only shown-text provider from the loaded merged <paramref name="database"/> and <paramref name="translator"/>.</summary>
    public PlayableHiversTextUi(GameDatabase? database, PlayableHiversTranslator translator)
    {
        ArgumentNullException.ThrowIfNull(translator);
        _translator = translator;
        _coreRaceDescriptions = BuildCoreRaceDescriptions(database);
        _vanillaShopkeeperLines = BuildVanillaShopkeeperLines(database);
        _coreResearchCategory = ResolveCoreResearchCategory(database);
        (_coreStartDifficulty, _coreStartStyle) = ResolveCoreStartMetadata(database);

        _hasAnyOverrides = translator.HasOwnCatalog
            || _coreRaceDescriptions.Count > 0
            || _vanillaShopkeeperLines.Count > 0
            || _coreResearchCategory is not null
            || _coreStartDifficulty is not null
            || _coreStartStyle is not null;
    }

    /// <summary>Implements <see cref="IUiExtension.Id"/>.</summary>
    public string Id => "playable-hivers-text";

    /// <summary>Implements <see cref="IUiExtension.Register"/>.</summary>
    public void Register(UiRegistration registration)
    {
        if (_hasAnyOverrides)
            registration.AddText(ResolveShownText);
    }

    internal string? ResolveShownText(ShownTextContext context) => context.Kind switch
    {
        ShownTextKind.Record => ResolveRecord(context),
        ShownTextKind.DialogueLine => ResolveDialogueLine(context),
        _ => null,
    };

    string? ResolveRecord(ShownTextContext context)
    {
        if (string.IsNullOrEmpty(context.Key) || string.IsNullOrEmpty(context.Text))
            return null;

        if (string.Equals(context.Field, ShownText.RecordName, StringComparison.Ordinal))
        {
            return PlayableHiversLocalisation.TranslatableNameRecordIds.Contains(context.Key)
                ? _translator.FindOwn(context.Text)
                : null;
        }

        if (string.Equals(context.Field, "description", StringComparison.Ordinal))
        {
            if (PlayableHiversLocalisation.CustomStartIds.Contains(context.Key)
                || string.Equals(context.Key, PlayableHiversLocalisation.HiveBuildingsResearchId, StringComparison.Ordinal))
            {
                return _translator.FindOwn(context.Text);
            }

            return _coreRaceDescriptions.TryGetValue(context.Key, out string? coreDescription)
                ? coreDescription
                : null;
        }

        if (PlayableHiversLocalisation.CustomStartIds.Contains(context.Key))
        {
            if (string.Equals(context.Field, "difficulty", StringComparison.Ordinal))
            {
                return _coreStartDifficulty
                    ?? _translator.FindOwn(context.Text, PlayableHiversLocalisation.StartDifficultyContext);
            }

            if (string.Equals(context.Field, "style", StringComparison.Ordinal))
            {
                return _coreStartStyle
                    ?? _translator.FindOwn(context.Text, PlayableHiversLocalisation.StartStyleContext);
            }

            return null;
        }

        if (string.Equals(context.Key, PlayableHiversLocalisation.HiveBuildingsResearchId, StringComparison.Ordinal)
            && string.Equals(context.Field, "category", StringComparison.Ordinal))
        {
            return _coreResearchCategory;
        }

        return null;
    }

    string? ResolveDialogueLine(ShownTextContext context)
    {
        if (string.IsNullOrEmpty(context.Key) || string.IsNullOrEmpty(context.Text))
            return null;

        if (_vanillaShopkeeperLines.TryGetValue((context.Key, context.Text), out string? vanillaTranslated))
            return vanillaTranslated;

        if (string.Equals(context.Key, PlayableHiversLocalisation.DeadhiveRecruitReplyLineId, StringComparison.Ordinal)
            || string.Equals(context.Key, PlayableHiversLocalisation.GenericHiveRecruitReplyLineId, StringComparison.Ordinal))
        {
            return _translator.FindOwn(context.Text);
        }

        return null;
    }

    static Dictionary<string, string> BuildCoreRaceDescriptions(GameDatabase? database)
    {
        var descriptions = new Dictionary<string, string>(StringComparer.Ordinal);
        if (database is null)
            return descriptions;

        foreach (var (playableRaceId, vanillaSourceRaceId) in PlayableHiversLocalisation.ClonedRaceSources)
        {
            if (database.Find(vanillaSourceRaceId) is not { Type: FcsRecordType.Race } sourceRace)
                continue;

            string sourceDescription = sourceRace.GetString("description");
            if (string.IsNullOrWhiteSpace(sourceDescription))
                continue;

            string currentDescription = database.Find(playableRaceId)?.GetString("description") ?? "";
            if (!string.Equals(sourceDescription, currentDescription, StringComparison.Ordinal))
                descriptions[playableRaceId] = sourceDescription;
        }

        return descriptions;
    }

    static string? ResolveCoreResearchCategory(GameDatabase? database)
    {
        if (database is null)
            return null;

        if (database.Find(PlayableHiversLocalisation.VanillaCoreResearchId) is { Type: FcsRecordType.Research } smallHouse)
        {
            string category = smallHouse.GetString("category");
            if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "Core", StringComparison.Ordinal))
                return category;
        }

        return null;
    }

    static (string? Difficulty, string? Style) ResolveCoreStartMetadata(GameDatabase? database)
    {
        if (database is null)
            return (null, null);

        foreach (var record in database.Records.Values)
        {
            if (record.Type != FcsRecordType.NewGameStartoff)
                continue;

            if (!string.Equals(record.BaseName, NewGameStart.DefaultName, StringComparison.Ordinal))
                continue;

            string difficulty = record.GetString("difficulty");
            string style = record.GetString("style");
            string? translatedDifficulty = !string.IsNullOrWhiteSpace(difficulty)
                && !string.Equals(difficulty, "Default", StringComparison.Ordinal)
                ? difficulty
                : null;
            string? translatedStyle = !string.IsNullOrWhiteSpace(style)
                && !string.Equals(style, "RPG", StringComparison.Ordinal)
                ? style
                : null;
            return (translatedDifficulty, translatedStyle);
        }

        return (null, null);
    }

    static Dictionary<(string LineId, string EnglishText), string> BuildVanillaShopkeeperLines(GameDatabase? database)
    {
        var map = new Dictionary<(string LineId, string EnglishText), string>();
        if (database is null)
            return map;

        foreach (var (modLineId, parentDialogueId, followUpLineId, knownVanillaLineId) in
                 PlayableHiversLocalisation.VanillaShopkeeperRejectionLines)
        {
            if (database.Find(modLineId) is not { Type: FcsRecordType.DialogueLine } modLine)
                continue;

            var siblingLine = FindVanillaSiblingLine(database, modLineId, parentDialogueId, followUpLineId, knownVanillaLineId);
            if (siblingLine is null)
                continue;

            for (int textIndex = 0; ; textIndex++)
            {
                string key = FormattableString.Invariant($"text{textIndex}");
                string englishText = modLine.GetString(key);
                if (englishText.Length == 0)
                    break;

                string vanillaText = siblingLine.GetString(key);
                if (vanillaText.Length > 0 && !string.Equals(vanillaText, englishText, StringComparison.Ordinal))
                    map[(modLineId, englishText)] = vanillaText;
            }
        }

        return map;
    }

    static GameRecord? FindVanillaSiblingLine(
        GameDatabase database,
        string modLineId,
        string parentDialogueId,
        string? followUpLineId,
        string? knownVanillaLineId)
    {
        if (knownVanillaLineId is not null
            && database.Find(knownVanillaLineId) is { Type: FcsRecordType.DialogueLine } knownLine)
        {
            return knownLine;
        }

        if (database.Find(parentDialogueId) is not { Type: FcsRecordType.Dialogue } parentDialogue)
            return null;

        foreach (var reference in parentDialogue.GetReferences("lines"))
        {
            string candidateId = reference.TargetStringId;
            if (string.Equals(candidateId, modLineId, StringComparison.Ordinal)
                || candidateId.EndsWith("-PlayableHivers.mod", StringComparison.Ordinal))
            {
                continue;
            }

            if (database.Find(candidateId) is not { Type: FcsRecordType.DialogueLine } candidate)
                continue;

            if (followUpLineId is not null)
            {
                bool linksFollowUp = candidate.GetReferences("lines")
                    .Any(child => string.Equals(child.TargetStringId, followUpLineId, StringComparison.Ordinal));
                if (linksFollowUp)
                    return candidate;
            }
            else
            {
                bool targetsPlayerFaction = candidate.GetReferences("target faction")
                    .Any(faction => string.Equals(faction.TargetStringId, PlayableHiversLocalisation.PlayerFactionId, StringComparison.Ordinal));
                if (targetsPlayerFaction)
                    return candidate;
            }
        }

        return null;
    }
}
