using System.Collections.Concurrent;
using System.Reflection;
using HarmonyLib;
using Meitou.Simulation;
using Meitou.Simulation.Editing;

namespace PlayableHivers;

/// <summary>
/// Opens the in-play recruit editor for a newborn once it is in the published snapshot, and queues the
/// post-editor knockout when that session closes. Replaces the removed <c>IUiCharacterEditorRequests</c> API.
/// </summary>
static class BirthEditorGate
{
    static readonly ConcurrentQueue<(CharacterId Character, float KnockOutSeconds)> Pending = [];
    static float? _openedKnockOutSeconds;
    static CharacterId _openedCharacter;
    static Action<SimCommand>? _enqueue;
    static Action<string>? _log;

    internal static void Bind(Action<SimCommand> enqueue, Action<string> log)
    {
        _enqueue = enqueue;
        _log = log;
    }

    internal static void Queue(CharacterId character, float knockOutSeconds)
    {
        Pending.Enqueue((character, knockOutSeconds));
        _log?.Invoke($"editor queued: newborn {character}, KO {knockOutSeconds:0} s");
    }

    internal static void TryOpenFromPlayer(object player)
    {
        if (_enqueue is null || !Pending.TryPeek(out var request)) return;

        var editor = Member(player, "CharacterEditor");
        if (editor is null) return;

        bool open = AccessTools.PropertyGetter(editor.GetType(), "EditorOpen")?.Invoke(editor, null) is true;
        if (open) return;

        // Session is a field on PlayerInterface (not a property).
        var session = Member(player, "Session");
        var snapshot = Member(session, "CurrentSnapshot");
        if (Member(snapshot, "Characters") is not System.Collections.IEnumerable characters) return;

        bool present = false;
        foreach (var c in characters)
        {
            var id = Member(c, "Id");
            if (id is CharacterId cid && cid == request.Character) { present = true; break; }
        }
        if (!present) return;

        var openEditor = AccessTools.DeclaredMethod(editor.GetType(), "OpenEditor",
            [typeof(EditKind), typeof(IReadOnlyList<CharacterId>), typeof(CharacterId), typeof(bool)]);
        if (openEditor is null) return;

        bool opened = openEditor.Invoke(editor, [EditKind.Recruit, (IReadOnlyList<CharacterId>)[request.Character],
            CharacterId.None, false]) is true;
        if (!opened) return;

        Pending.TryDequeue(out _);
        _openedCharacter = request.Character;
        _openedKnockOutSeconds = request.KnockOutSeconds;
        _log?.Invoke($"editor opened: newborn {request.Character}, KO {request.KnockOutSeconds:0} s");
    }

    /// <summary>Property or field (Meitou's PlayerInterface.Session is a field).</summary>
    static object? Member(object? target, string name)
    {
        if (target is null) return null;
        var type = target.GetType();
        return AccessTools.PropertyGetter(type, name)?.Invoke(target, null)
            ?? AccessTools.Field(type, name)?.GetValue(target);
    }

    internal static void OnEditorClosing(object panel)
    {
        if (_openedKnockOutSeconds is not { } seconds || _enqueue is null) return;

        var editor = AccessTools.PropertyGetter(panel.GetType(), "Editor")?.Invoke(panel, null);
        var current = editor is null
            ? null
            : AccessTools.PropertyGetter(editor.GetType(), "Current")?.Invoke(editor, null);
        var character = current is CharacterId id ? id : _openedCharacter;
        long tick = 0;
        var player = PlayerOf(panel);
        var session = Member(player, "Session");
        var world = Member(session, "World");
        if (world is not null && Member(world, "Tick") is long t)
            tick = t;

        _openedKnockOutSeconds = null;
        if (seconds <= 0)
        {
            _log?.Invoke($"editor closed: newborn {character}, timed KO suppressed (no post-editor KO)");
            return;
        }

        _log?.Invoke($"editor closed: newborn {character}, queuing KO {seconds:0} s at tick {tick}");
        _enqueue(new NewbornKnockOutCommand(character, seconds) { Tick = tick });
    }

    static object? PlayerOf(object panel)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = panel.GetType();
        if (AccessTools.Field(type, "player")?.GetValue(panel) is { } named) return named;
        foreach (var field in type.GetFields(flags))
        {
            if (field.FieldType.Name == "PlayerInterface" && field.GetValue(panel) is { } value)
                return value;
        }
        return null;
    }
}

[HarmonyPatch]
static class BirthEditorOpenPatch
{
    static bool Prepare() => TargetMethod() is not null;

    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Game.PlayerInterface");
        return type is null ? null : AccessTools.DeclaredMethod(type, "DrawGameUi");
    }

    static void Postfix(object __instance) => BirthEditorGate.TryOpenFromPlayer(__instance);
}

[HarmonyPatch]
static class BirthEditorClosePatch
{
    static bool Prepare() => TargetMethod() is not null;

    internal static MethodInfo? TargetMethod()
    {
        var type = AccessTools.TypeByName("Meitou.Game.Editor.CharacterEditorPanel");
        return type is null ? null : AccessTools.DeclaredMethod(type, "CloseEditor");
    }

    static void Prefix(object __instance) => BirthEditorGate.OnEditorClosing(__instance);
}
