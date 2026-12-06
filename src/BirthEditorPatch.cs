using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Data.Characters;
using Meitou.Game.Rendering.Frame;
using Meitou.Modding;
using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// First-class Meitou API v4 recruit-editor handoff driven from <see cref="ModContext.AddFrame"/> using
/// <see cref="ModInterface.OpenScreen"/> and <see cref="ModInterface.IsOpen"/>, paired with a render-side
/// <c>GameHost.Drawn</c> guard that strips world ragdoll bones while a knocked-out newborn is displayed
/// in <see cref="ModScreen.CharacterEditor"/> so it stands cleanly on the editor platform.
/// </summary>
static class BirthEditorGate
{
    const int MaxPendingFrames = 300;

    sealed class EditorHostAccessor
    {
        public FieldInfo? FeedHostField { get; }
        public FieldInfo? PlayerField { get; }
        public PropertyInfo? CharacterEditorProperty { get; }
        public PropertyInfo? EditorOpenProperty { get; }
        public PropertyInfo? EditorCharactersProperty { get; }

        public bool IsReady =>
            PlayerField is not null
            && CharacterEditorProperty is not null
            && EditorOpenProperty is not null
            && EditorCharactersProperty is not null;

        public EditorHostAccessor()
        {
            var gameAssembly = typeof(CharacterDrawList).Assembly;
            var hostType = gameAssembly.GetType("Meitou.Game.GameHost");
            var feedType = gameAssembly.GetType("Meitou.Game.Host.WorldSync.CharacterFeed");
            var playerType = gameAssembly.GetType("Meitou.Game.PlayerInterface");
            var editorPanelType = gameAssembly.GetType("Meitou.Game.Editor.CharacterEditorPanel");

            FeedHostField = feedType is null || hostType is null
                ? null
                : feedType.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .FirstOrDefault(field => field.FieldType == hostType);
            PlayerField = hostType?.GetField("Player", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            CharacterEditorProperty = playerType?.GetProperty("CharacterEditor", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            EditorOpenProperty = editorPanelType?.GetProperty("EditorOpen", BindingFlags.Instance | BindingFlags.Public);
            EditorCharactersProperty = editorPanelType?.GetProperty("EditorCharacters", BindingFlags.Instance | BindingFlags.Public);
        }

        public bool TryCheckCharacterInEditor(object? hostOrFeed, CharacterId characterId, out bool isInEditor)
        {
            isInEditor = false;
            if (hostOrFeed is null || !IsReady)
                return false;

            object? gameHost = FeedHostField is not null && FeedHostField.DeclaringType?.IsInstanceOfType(hostOrFeed) == true
                ? FeedHostField.GetValue(hostOrFeed)
                : hostOrFeed;
            if (gameHost is null)
                return false;

            object? player = PlayerField?.GetValue(gameHost);
            object? editor = player is null ? null : CharacterEditorProperty?.GetValue(player);
            if (editor is null || EditorOpenProperty?.GetValue(editor) is not bool isOpen)
                return false;

            if (!isOpen)
                return true;

            if (EditorCharactersProperty?.GetValue(editor) is not IReadOnlyList<CharacterId> editedCharacters)
                return false;

            for (int index = 0; index < editedCharacters.Count; index++)
            {
                if (editedCharacters[index] == characterId)
                {
                    isInEditor = true;
                    break;
                }
            }

            return true;
        }
    }

    static readonly EditorHostAccessor s_editorAccessor = new();
    static readonly ConcurrentQueue<(CharacterId Character, float KnockOutSeconds)> s_pending = [];
    static Action<SimCommand>? s_enqueue;
    static Action<string>? s_log;

    // Host-thread-only tracking state (accessed solely from ModContext.AddFrame, GameHost.Drawn, and Reset).
    static bool s_trackingOpenEditor;
    static CharacterId s_openedCharacter;
    static float s_openedKnockOutSeconds;
    static int s_lastWorldNumber = -1;
    static int s_pendingWaitFrames;

    /// <summary>Whether the reflection accessor for <c>GameHost.Player.CharacterEditor</c> resolved cleanly.</summary>
    internal static bool IsEditorAccessorReady => s_editorAccessor.IsReady;

    internal static void Bind(Action<SimCommand> enqueue, Action<string> log)
    {
        s_enqueue = enqueue;
        s_log = log;
    }

    internal static void Queue(CharacterId character, float knockOutSeconds)
    {
        s_pending.Enqueue((character, knockOutSeconds));
        s_log?.Invoke(FormattableString.Invariant($"editor queued: newborn {character}, KO {knockOutSeconds:0} s"));
    }

    /// <summary>Clears all queued and tracked editor state (called on <see cref="IWorldReady.Ready"/> and tests).</summary>
    internal static void Reset()
    {
        while (s_pending.TryDequeue(out _)) { }
        s_trackingOpenEditor = false;
        s_openedCharacter = CharacterId.None;
        s_openedKnockOutSeconds = 0f;
        s_pendingWaitFrames = 0;
        s_lastWorldNumber = -1;
    }

    /// <summary>
    /// Clears world ragdoll bone overrides and leaning/carry rotation on a <see cref="CharacterInstance"/> while
    /// that character is being shown in the Character Editor. Meitou's <c>GameHost.AddCharacter</c> applies
    /// <c>EditorStances</c> but still passes <c>c.Ragdoll</c> into <c>GameHost.Drawn</c>, whose pelvis-rooted
    /// model space sinks knocked-out newborns waist-deep through the editor platform.
    /// </summary>
    internal static bool TryClearEditedCharacterRagdoll(
        object? gameHost,
        CharacterSnapshot snapshot,
        ref CharacterInstance instance)
    {
        if (instance.Bones is null && instance.Rotation is null)
            return false;

        bool isBeingEdited = IsCharacterInEditor(gameHost, snapshot.Id);
        if (!isBeingEdited)
            return false;

        instance = instance with
        {
            Bones = null,
            Rotation = null,
        };
        return true;
    }

    static bool IsCharacterInEditor(object? gameHost, CharacterId characterId)
    {
        if (s_editorAccessor.TryCheckCharacterInEditor(gameHost, characterId, out bool isInHostEditor))
            return isInHostEditor;

        return s_trackingOpenEditor && s_openedCharacter == characterId;
    }

    /// <summary>Production host-thread callback invoked from <see cref="ModContext.AddFrame"/>.</summary>
    internal static void OnFrame(ModFrame frame, ModInterface ui) =>
        StepFrame(
            frame.WorldNumber,
            frame.Snapshot,
            () => ui.IsOpen(ModScreen.CharacterEditor),
            character => ui.OpenScreen(ModScreen.CharacterEditor, ScreenTarget.Of(character)));

    /// <summary>Testable core state machine for opening the recruit editor and handling editor close.</summary>
    internal static void StepFrame(
        int worldNumber,
        WorldSnapshot? snapshot,
        Func<bool> isEditorOpen,
        Func<CharacterId, bool> openEditor)
    {
        if (s_lastWorldNumber != -1 && worldNumber != s_lastWorldNumber)
            Reset();
        s_lastWorldNumber = worldNumber;

        bool editorOpen = isEditorOpen();

        // 1. Detect close transition for a recruit editor we opened.
        if (s_trackingOpenEditor && !editorOpen)
        {
            s_trackingOpenEditor = false;
            var character = s_openedCharacter;
            float seconds = s_openedKnockOutSeconds;
            s_openedCharacter = CharacterId.None;
            s_openedKnockOutSeconds = 0f;

            if (seconds > 0f && s_enqueue is not null && !character.IsNone)
            {
                long tick = snapshot?.Tick ?? 0;
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor closed: newborn {character}, queuing KO {seconds:0} s at tick {tick}"));
                s_enqueue(new NewbornKnockOutCommand(character, seconds) { Tick = tick });
            }
            else
            {
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor closed: newborn {character}, timed KO suppressed (no post-editor KO)"));
            }
        }

        // 2. Open the next queued newborn recruit editor once it appears in the snapshot with an appearance.
        if (editorOpen || s_enqueue is null || snapshot is null || !s_pending.TryPeek(out var request))
            return;

        bool isPresentWithAppearance = false;
        foreach (var character in snapshot.Characters)
        {
            if (character.Id == request.Character)
            {
                isPresentWithAppearance = character.Appearance is not null;
                break;
            }
        }

        if (!isPresentWithAppearance)
        {
            s_pendingWaitFrames++;
            if (s_pendingWaitFrames >= MaxPendingFrames)
            {
                s_pending.TryDequeue(out _);
                s_pendingWaitFrames = 0;
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor dropped: newborn {request.Character} not present in snapshot after {MaxPendingFrames} frames"));
            }

            return;
        }

        if (!openEditor(request.Character))
            return;

        s_pending.TryDequeue(out _);
        s_pendingWaitFrames = 0;
        s_trackingOpenEditor = true;
        s_openedCharacter = request.Character;
        s_openedKnockOutSeconds = request.KnockOutSeconds;
        s_log?.Invoke(FormattableString.Invariant(
            $"editor opened: newborn {request.Character}, KO {request.KnockOutSeconds:0} s"));
    }
}

/// <summary>
/// Postfix on <c>GameHost.Drawn</c> stripping ragdoll bone overrides and rotation for characters currently
/// displayed in the Character Editor so knocked-out birthed newborns stand upright on the editor platform.
/// </summary>
[HarmonyPatch]
static class BirthEditorDrawnPatch
{
    internal static MethodInfo? TargetMethod()
    {
        var gameAssembly = typeof(CharacterDrawList).Assembly;
        Type[] paramTypes =
        [
            typeof(CharacterSnapshot),
            typeof(CharacterAppearance),
            typeof(Vector3),
            typeof(float),
            typeof(IReadOnlyList<CharacterPose>),
            typeof(Quaternion?),
            typeof(BonePose),
            typeof(bool),
            typeof(bool),
        ];

        var feedType = gameAssembly.GetType("Meitou.Game.Host.WorldSync.CharacterFeed");
        if (feedType is not null && AccessTools.DeclaredMethod(feedType, "Drawn", paramTypes) is { } feedMethod)
            return feedMethod;

        var hostType = gameAssembly.GetType("Meitou.Game.GameHost");
        return hostType is null ? null : AccessTools.DeclaredMethod(hostType, "Drawn", paramTypes);
    }

    static bool Prepare() => TargetMethod() is not null;

    static void Postfix(object __instance, CharacterSnapshot c, ref CharacterInstance __result) =>
        BirthEditorGate.TryClearEditedCharacterRagdoll(__instance, c, ref __result);
}
