using Meitou.Game.Ui;
using Meitou.Simulation;

namespace PlayableHivers;

public sealed class QueenBirthUi : IUiExtension
{
    public QueenBirthUi(Action<string> _) { }

    public string Id => "playable-hivers";

    public void Register(UiRegistration registration) => registration.AddCharacterMenuVerbs(Verbs);

    public static void OpenCharacterEditor(CharacterId character, float knockOutSeconds) =>
        BirthEditorGate.Queue(character, knockOutSeconds);

    static IEnumerable<UiMenuVerb> Verbs(UiMenuContext context)
    {
        if (!context.Target.IsPlayer
            || !context.Selected.Contains(context.Target.Id)
            || QueenProfile.Of(context.Target.Appearance?.Race?.StringId ?? "") is not { } queen)
        {
            return [];
        }

        return
        [
            Verb(queen.MenuCaption(BirthKind.Worker), BirthKind.Worker, context),
            Verb(queen.MenuCaption(BirthKind.Praetorian), BirthKind.Praetorian, context),
            Verb(queen.MenuCaption(BirthKind.Prince), BirthKind.Prince, context),
            Verb(queen.MenuCaption(BirthKind.Queen), BirthKind.Queen, context),
        ];
    }

    static UiMenuVerb Verb(string caption, BirthKind kind, UiMenuContext context) => new(caption, () =>
        context.Enqueue(new QueenBirthCommand(context.Target.Id, kind) { Tick = context.Tick }));
}
