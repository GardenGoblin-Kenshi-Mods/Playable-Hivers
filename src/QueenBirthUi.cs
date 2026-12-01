using Meitou.Game.Ui;
using Meitou.Simulation;

namespace PlayableHivers;

public sealed class QueenBirthUi : IUiExtension
{
    readonly SettingsBridge _settings;
    readonly PlayableHiversTranslator _translator;

    public QueenBirthUi(Action<string> _)
        : this(new SettingsBridge(new HiveSettings()), PlayableHiversTranslator.English)
    {
    }

    public QueenBirthUi(SettingsBridge settings)
        : this(settings, PlayableHiversTranslator.English)
    {
    }

    public QueenBirthUi(SettingsBridge settings, PlayableHiversTranslator translator)
    {
        _settings = settings;
        _translator = translator ?? PlayableHiversTranslator.English;
    }

    public string Id => "playable-hivers";

    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Verbs);

    public static void OpenCharacterEditor(CharacterId character, float knockOutSeconds) =>
        BirthEditorGate.Queue(character, knockOutSeconds);

    internal IEnumerable<UiMenuVerb> Verbs(UiMenuContext context)
    {
        if (!_settings.LiveAllowQueenBirths()
            || !context.Target.IsPlayer
            || !context.Selected.Contains(context.Target.Id)
            || QueenProfile.Of(context.Target.Appearance?.Race?.StringId ?? "") is not { } queen)
        {
            return [];
        }

        List<UiMenuVerb> verbs =
        [
            Verb(queen.MenuCaption(BirthKind.Worker, _settings, _translator), BirthKind.Worker, context),
            Verb(queen.MenuCaption(BirthKind.Soldier, _settings, _translator), BirthKind.Soldier, context),
            Verb(queen.MenuCaption(BirthKind.Prince, _settings, _translator), BirthKind.Prince, context),
        ];

        // Only expose Give birth: Praetorian when this specific Queen's Hive lineage actually has a loaded Praetorian!
        if (_settings.LiveAllowHivesExpandedPraetorianBirths() && queen.GiantPraetorian is not null)
            verbs.Add(Verb(queen.MenuCaption(BirthKind.GiantPraetorian, _settings, _translator), BirthKind.GiantPraetorian, context));

        if (_settings.LiveAllowQueenOffspring())
            verbs.Add(Verb(queen.MenuCaption(BirthKind.Queen, _settings, _translator), BirthKind.Queen, context));

        return verbs;
    }

    static UiMenuVerb Verb(string caption, BirthKind kind, UiMenuContext context) => new(caption, () =>
        context.Enqueue(new QueenBirthCommand(context.Target.Id, kind) { Tick = context.Tick }));
}
