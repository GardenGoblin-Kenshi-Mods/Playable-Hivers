using Meitou.Game.Ui;
using Meitou.Simulation;

namespace PlayableHivers;

public sealed class QueenBirthUi : IUiExtension
{
    readonly SettingsBridge _settings;

    public QueenBirthUi(Action<string> _)
        : this(new SettingsBridge(new HiveSettings()))
    {
    }

    public QueenBirthUi(SettingsBridge settings) => _settings = settings;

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
            Verb(queen.MenuCaption(BirthKind.Worker, _settings), BirthKind.Worker, context),
            Verb(queen.MenuCaption(BirthKind.Soldier, _settings), BirthKind.Soldier, context),
            Verb(queen.MenuCaption(BirthKind.Prince, _settings), BirthKind.Prince, context),
        ];

        if (_settings.LiveAllowHivesExpandedPraetorianBirths())
            verbs.Add(Verb(queen.MenuCaption(BirthKind.GiantPraetorian, _settings), BirthKind.GiantPraetorian, context));

        if (_settings.LiveAllowQueenOffspring())
            verbs.Add(Verb(queen.MenuCaption(BirthKind.Queen, _settings), BirthKind.Queen, context));

        return verbs;
    }

    static UiMenuVerb Verb(string caption, BirthKind kind, UiMenuContext context) => new(caption, () =>
        context.Enqueue(new QueenBirthCommand(context.Target.Id, kind) { Tick = context.Tick }));
}
