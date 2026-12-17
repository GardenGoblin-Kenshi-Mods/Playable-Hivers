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
/// First-class Meitou API v9 recruit-editor handoff driven from <see cref="ModContext.AddFrame"/> using
/// <see cref="ModInterface.OpenScreen"/> and <see cref="ModInterface.IsOpen"/>, paired with a render-side
/// <c>GameHost.Drawn</c> guard that strips world ragdoll bones while a knocked-out newborn is displayed
/// in <see cref="ModScreen.CharacterEditor"/> so it stands cleanly on the editor platform.
/// </summary>
static class BirthEditorGate
{
    sealed class PendingEditorRequest(CharacterId character, float knockOutSeconds)
    {
        public CharacterId Character { get; } = character;
        public float KnockOutSeconds { get; } = knockOutSeconds;
        public double WaitSeconds { get; set; }
    }

    const double MaxPendingSeconds = 10.0;

    static readonly ConcurrentQueue<PendingEditorRequest> s_pending = [];
    static readonly List<PendingEditorRequest> s_activePending = [];
    static readonly HashSet<long> s_seenRequestIds = [];
    static Action<SimCommand>? s_enqueue;
    static Action<string>? s_log;

    // Host-thread-only tracking state (accessed solely from ModContext.AddFrame, GameHost.Drawn, and Reset).
    static volatile bool s_resetRequested;
    static bool s_trackingOpenEditor;
    static CharacterId s_openedCharacter;
    static float s_openedKnockOutSeconds;
    static int s_lastWorldNumber = -1;
    static int s_lastSeatId = -1;
    static long s_lastSnapshotTick = -1;

    internal static void Bind(Action<SimCommand> enqueue, Action<string> log)
    {
        s_enqueue = enqueue;
        s_log = log;
    }

    internal static void Queue(CharacterId character, float knockOutSeconds)
    {
        s_pending.Enqueue(new PendingEditorRequest(character, knockOutSeconds));
        s_log?.Invoke(FormattableString.Invariant($"editor queued: newborn {character}, KO {knockOutSeconds:0} s"));
    }

    /// <summary>
    /// Requests a deferred reset from <see cref="IWorldReady.Ready"/> (simulation thread) so host-thread
    /// editor state is cleared safely on the next <see cref="ModContext.AddFrame"/> tick without racing
    /// with <see cref="TryClearEditedCharacterRagdoll"/> or <c>StepFrame</c>.
    /// </summary>
    internal static void RequestResetFromWorldReady()
    {
        while (s_pending.TryDequeue(out _)) { }
        s_resetRequested = true;
    }

    /// <summary>Clears all queued and tracked editor state (host thread and tests).</summary>
    internal static void Reset()
    {
        while (s_pending.TryDequeue(out _)) { }
        s_activePending.Clear();
        s_seenRequestIds.Clear();
        s_resetRequested = false;
        s_trackingOpenEditor = false;
        s_openedCharacter = CharacterId.None;
        s_openedKnockOutSeconds = 0f;
        s_lastWorldNumber = -1;
        s_lastSeatId = -1;
        s_lastSnapshotTick = -1;
    }

    /// <summary>
    /// Clears world ragdoll bone overrides and leaning/carry rotation on a <see cref="CharacterInstance"/> while
    /// that character is being shown in the Character Editor. Meitou's <c>GameHost.AddCharacter</c> applies
    /// <c>EditorStances</c> but still passes <c>c.Ragdoll</c> into <c>GameHost.Drawn</c>, whose pelvis-rooted
    /// model space sinks knocked-out newborns waist-deep through the editor platform.
    /// </summary>
    internal static bool TryClearEditedCharacterRagdoll(
        CharacterSnapshot snapshot,
        ref CharacterInstance instance)
    {
        if (instance.Bones is null && instance.Rotation is null)
            return false;

        bool isBeingEdited = s_trackingOpenEditor && s_openedCharacter == snapshot.Id;
        if (!isBeingEdited)
            return false;

        instance = instance with
        {
            Bones = null,
            Rotation = null,
        };
        return true;
    }

    /// <summary>Production host-thread callback invoked from <see cref="ModContext.AddFrame"/>.</summary>
    internal static void OnFrame(ModFrame frame, ModInterface ui) =>
        StepFrame(
            frame.WorldNumber,
            frame.Tick,
            frame.Snapshot,
            () => ui.IsOpen(ModScreen.CharacterEditor),
            character => ui.OpenScreen(ModScreen.CharacterEditor, ScreenTarget.Of(character)),
            Math.Clamp(frame.Seconds, 0.0, 0.25));

    /// <summary>Unit-test overload delegating with <c>snapshot?.Tick ?? 0</c>.</summary>
    internal static void StepFrame(
        int worldNumber,
        WorldSnapshot? snapshot,
        Func<bool> isEditorOpen,
        Func<CharacterId, bool> openEditor,
        double deltaSeconds = 1.0 / 60.0) =>
        StepFrame(worldNumber, snapshot?.Tick ?? 0, snapshot, isEditorOpen, openEditor, deltaSeconds);

    /// <summary>Testable core state machine for opening the recruit editor and handling editor close.</summary>
    internal static void StepFrame(
        int worldNumber,
        long commandTick,
        WorldSnapshot? snapshot,
        Func<bool> isEditorOpen,
        Func<CharacterId, bool> openEditor,
        double deltaSeconds = 1.0 / 60.0)
    {
        if (s_resetRequested
            || snapshot is null
            || (s_lastWorldNumber != -1 && worldNumber != s_lastWorldNumber)
            || (s_lastSeatId != -1 && snapshot.Viewer.SeatId != s_lastSeatId)
            || (s_lastSnapshotTick != -1 && snapshot.Tick < s_lastSnapshotTick))
        {
            Reset();
        }

        s_lastWorldNumber = worldNumber;
        if (snapshot is not null)
        {
            s_lastSeatId = snapshot.Viewer.SeatId;
            s_lastSnapshotTick = snapshot.Tick;
        }

        if (snapshot?.Extra<BirthCooldownSnapshot>() is { EditorHandoffs.Count: > 0 } birthSnapshot)
        {
            int viewerSeatId = snapshot.Viewer.SeatId;
            foreach (var handoff in birthSnapshot.EditorHandoffs)
            {
                if (handoff.TargetSeatId == viewerSeatId && s_seenRequestIds.Add(handoff.RequestId))
                    Queue(handoff.Newborn, handoff.KnockOutSeconds);
            }
        }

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
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor closed: newborn {character}, queuing KO {seconds:0} s at tick {commandTick}"));
                s_enqueue(new NewbornKnockOutCommand(character, seconds) { Tick = commandTick });
            }
            else
            {
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor closed: newborn {character}, timed KO suppressed (no post-editor KO)"));
            }
        }

        // 2. Drain newly queued requests and open the first ready newborn without head-of-line starvation.
        while (s_pending.TryDequeue(out var nextQueued))
            s_activePending.Add(nextQueued);

        if (editorOpen || s_enqueue is null || snapshot is null || s_activePending.Count == 0)
            return;

        double stepSeconds = Math.Max(0.0, deltaSeconds);
        for (int i = 0; i < s_activePending.Count; i++)
        {
            var request = s_activePending[i];
            bool isPresentWithAppearance = false;
            foreach (var character in snapshot.Characters)
            {
                if (character.Id == request.Character)
                {
                    isPresentWithAppearance = character.Appearance is not null;
                    break;
                }
            }

            if (isPresentWithAppearance && openEditor(request.Character))
            {
                s_activePending.RemoveAt(i);
                s_trackingOpenEditor = true;
                s_openedCharacter = request.Character;
                s_openedKnockOutSeconds = request.KnockOutSeconds;
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor opened: newborn {request.Character}, KO {request.KnockOutSeconds:0} s"));
                return;
            }

            request.WaitSeconds += stepSeconds;
            if (request.WaitSeconds >= MaxPendingSeconds)
            {
                s_activePending.RemoveAt(i);
                i--;
                s_log?.Invoke(FormattableString.Invariant(
                    $"editor dropped: newborn {request.Character} could not open after {MaxPendingSeconds:0.#} s"));
            }
        }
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
        Type[] parameterTypes =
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
        if (feedType is not null && AccessTools.DeclaredMethod(feedType, "Drawn", parameterTypes) is { } feedMethod)
            return feedMethod;

        var hostType = gameAssembly.GetType("Meitou.Game.GameHost");
        return hostType is null ? null : AccessTools.DeclaredMethod(hostType, "Drawn", parameterTypes);
    }

    internal static bool Prepare() => TargetMethod() is not null;

    internal static void Postfix(CharacterSnapshot c, ref CharacterInstance __result) =>
        BirthEditorGate.TryClearEditedCharacterRagdoll(c, ref __result);
}
