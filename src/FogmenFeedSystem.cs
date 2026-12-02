using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Text;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Perception;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Simulation system owning per-Hive predatory feeding on corpses, incapacitated victims,
/// and restrained captives. Reuses <see cref="MedicalState.BeingEaten"/>, API v4
/// <see cref="CharacterCold.ModClip"/>, and <see cref="CharacterCold.ModTaskBar"/> with proportional
/// hunger restoration and save-safe depletion limits.
/// </summary>
public sealed class FogmenFeedSystem : ITickSystem, IWorldReady, IStateHashed, IModSaveData
{
    const uint SaveMagic = 0x50484631; // "PHF1"
    const int SaveFormatVersion = 3;
    const int MaxSavedAssignments = 512;
    const long RecentExposureWindowTicks = 30;

    delegate float SightRaySeesDelegate(World world, int looker, int target, Vector3 eye, Vector3 at, float outdoor, float stealth);

    static readonly SightRaySeesDelegate? s_sightRaySees = BuildSightRaySees();

    internal static bool IsSightRayResolved => s_sightRaySees is not null;

    static SightRaySeesDelegate? BuildSightRaySees()
    {
        var type = typeof(World).Assembly.GetType("Meitou.Simulation.Perception.SightRay");
        var method = type?.GetMethod(
            "Sees",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            [typeof(World), typeof(int), typeof(int), typeof(Vector3), typeof(Vector3), typeof(float), typeof(float)]);
        return method is null ? null : (SightRaySeesDelegate)Delegate.CreateDelegate(typeof(SightRaySeesDelegate), method);
    }

    static float CanObserverSee(World world, int observerSlot, int targetSlot, Vector3 eye, Vector3 at, float range) =>
        s_sightRaySees is not null
            ? s_sightRaySees(world, observerSlot, targetSlot, eye, at, range, -1f)
            : world.Sight.Sees(observerSlot, targetSlot, eye, at, range);

    sealed class FeedAssignment
    {
        public LastingId TargetLastingId { get; set; }
        public float InitialConsumableHp { get; set; }
        public float InitialHunger { get; set; }
        public float ConsumedHp { get; set; }
        public bool IsWorking { get; set; }
        public bool HasWalkedToTarget { get; set; }
        public float ElapsedSeconds { get; set; }
        public float NextBarkSeconds { get; set; }
        public bool HasReportedCrime { get; set; }
        public bool ResumeSneakAfterFeed { get; set; }
        public TaskBar? ActiveBar { get; set; }
    }

    readonly PopulationData? _data;
    readonly SettingsBridge _settings;
    readonly Action<string> _log;
    readonly PlayableHiversTranslator _translator;
    readonly Dictionary<LastingId, FeedAssignment> _assignments = [];
    readonly List<LastingId> _tickKeys = [];
    readonly HashSet<LastingId> _activelyFeeding = [];
    readonly List<MedicalEvent> _medicalEvents = [];
    readonly FogmenFeedBloodTracker _bloodTracker = new();

    readonly bool _bindBloodRuntime;

    /// <summary>Initializes the predatory feeding system.</summary>
    public FogmenFeedSystem(
        PopulationData? data,
        SettingsBridge settings,
        Action<string> log,
        bool bindBloodRuntime = true,
        PlayableHiversTranslator? translator = null)
    {
        _data = data;
        _settings = settings;
        _log = log;
        _bindBloodRuntime = bindBloodRuntime;
        _translator = translator ?? PlayableHiversTranslator.English;
        if (bindBloodRuntime)
            FogmenFeedBloodRuntime.AttachTracker(_bloodTracker);
    }

    /// <summary>Implements <see cref="IWorldReady.Ready"/> — attaches this world's blood tracker cleanly when a world loads or starts.</summary>
    public void Ready(World world, bool fromSave)
    {
        if (!fromSave)
        {
            _assignments.Clear();
            _bloodTracker.Clear();
        }

        if (_bindBloodRuntime)
            FogmenFeedBloodRuntime.AttachTracker(_bloodTracker);
    }

    /// <summary>Number of active feeding assignments (for diagnostics and tests).</summary>
    internal int ActiveCount => _assignments.Count;

    /// <summary>Display-only feeding bloodspatter tracker (for diagnostics and tests).</summary>
    internal FogmenFeedBloodTracker BloodTracker => _bloodTracker;

    /// <summary>Implements <see cref="ITickSystem.Inputs"/>.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<FogmenFeedCommand>())
            StartFeed(world, command);
    }

    /// <summary>Implements <see cref="ITickSystem.SlowWorld"/>.</summary>
    public void SlowWorld(World world)
    {
        _activelyFeeding.Clear();
        if (_assignments.Count > 0)
        {
            _tickKeys.Clear();
            foreach (var feederLastingId in _assignments.Keys)
                _tickKeys.Add(feederLastingId);
            _tickKeys.Sort(static (left, right) => left.Value.CompareTo(right.Value));

            foreach (var feederLastingId in _tickKeys)
            {
                if (!_assignments.TryGetValue(feederLastingId, out var assignment))
                    continue;

                TickFeed(world, feederLastingId, assignment);
                if (assignment.IsWorking && _assignments.ContainsKey(feederLastingId))
                    _activelyFeeding.Add(feederLastingId);
            }
        }

        _bloodTracker.Tick(world, _activelyFeeding, _settings.LiveDeadhiveFeedingBloodspatterDecayRate());
    }

    /// <summary>Implements <see cref="IStateHashed.Hash"/>.</summary>
    public void Hash(ref StateHasher hasher)
    {
        if (_assignments.Count == 0)
            return;

        hasher.Add(SaveMagic);
        hasher.Add(_assignments.Count);
        foreach (var feederLastingId in _assignments.Keys.OrderBy(id => id.Value))
        {
            var assignment = _assignments[feederLastingId];
            hasher.Add(feederLastingId.Value);
            hasher.Add(assignment.TargetLastingId.Value);
            hasher.Add(assignment.InitialConsumableHp);
            hasher.Add(assignment.InitialHunger);
            hasher.Add(assignment.ConsumedHp);
            hasher.Add(assignment.IsWorking ? 1 : 0);
            hasher.Add(assignment.ElapsedSeconds);
            hasher.Add(assignment.NextBarkSeconds);
            hasher.Add(assignment.HasReportedCrime ? 1 : 0);
            hasher.Add(assignment.ResumeSneakAfterFeed ? 1 : 0);
        }
    }

    /// <summary>Implements <see cref="IModSaveData.Write"/>.</summary>
    public void Write(Stream stream)
    {
        // Cap serialized entries at MaxSavedAssignments so Read never rejects the whole payload.
        var keys = _assignments.Keys
            .OrderBy(id => id.Value)
            .Take(MaxSavedAssignments)
            .ToList();

        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(SaveMagic);
        writer.Write(SaveFormatVersion);
        writer.Write(keys.Count);
        foreach (var feederLastingId in keys)
        {
            var assignment = _assignments[feederLastingId];
            writer.Write(feederLastingId.Value);
            writer.Write(assignment.TargetLastingId.Value);
            writer.Write(assignment.InitialConsumableHp);
            writer.Write(assignment.InitialHunger);
            writer.Write(assignment.ConsumedHp);
            writer.Write(assignment.IsWorking);
            writer.Write(assignment.ElapsedSeconds);
            writer.Write(assignment.NextBarkSeconds);
            writer.Write(assignment.HasReportedCrime);
            writer.Write(assignment.ResumeSneakAfterFeed);
        }

        _bloodTracker.Write(writer);
    }

    /// <summary>Implements <see cref="IModSaveData.Read"/>.</summary>
    public void Read(Stream stream)
    {
        _assignments.Clear();
        _bloodTracker.Clear();
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (stream.Length - stream.Position < sizeof(uint) + sizeof(int) * 2)
            return;

        uint magic = reader.ReadUInt32();
        if (magic != SaveMagic)
            return;

        int version = reader.ReadInt32();
        if (version is < 1 or > SaveFormatVersion)
            return;

        int count = reader.ReadInt32();
        if (count < 0 || count > MaxSavedAssignments)
            return;

        int entryBytes = sizeof(ulong) * 2 + sizeof(float) * 5 + sizeof(bool) * (version >= 2 ? 3 : 2);
        bool isTruncated = false;
        for (int i = 0; i < count; i++)
        {
            if (stream.Length - stream.Position < entryBytes)
            {
                isTruncated = true;
                break;
            }

            ulong feederIdValue = reader.ReadUInt64();
            ulong targetIdValue = reader.ReadUInt64();
            float initialConsumableHp = SanitizeNonNegative(reader.ReadSingle());
            float initialHunger = Math.Clamp(SanitizeNonNegative(reader.ReadSingle()), 0f, MedicalState.MaxHunger);
            float consumedHp = SanitizeNonNegative(reader.ReadSingle());
            bool isWorking = reader.ReadBoolean();
            float elapsedSeconds = SanitizeNonNegative(reader.ReadSingle());
            float nextBarkSeconds = SanitizeNonNegative(reader.ReadSingle());
            bool hasReportedCrime = reader.ReadBoolean();
            bool resumeSneakAfterFeed = version >= 2 && reader.ReadBoolean();

            if (feederIdValue == 0 || targetIdValue == 0)
                continue;

            _assignments[new LastingId(feederIdValue)] = new FeedAssignment
            {
                TargetLastingId = new LastingId(targetIdValue),
                InitialConsumableHp = initialConsumableHp,
                InitialHunger = initialHunger,
                ConsumedHp = consumedHp,
                IsWorking = isWorking,
                ElapsedSeconds = elapsedSeconds,
                NextBarkSeconds = nextBarkSeconds,
                HasReportedCrime = hasReportedCrime,
                ResumeSneakAfterFeed = resumeSneakAfterFeed,
            };
        }

        if (!isTruncated && version >= 3)
            _bloodTracker.Read(reader);
    }

    void StartFeed(World world, FogmenFeedCommand command)
    {
        var characters = world.Characters;
        bool hasFeederSlot = characters.TryResolveNext(command.Feeder, out int feederSlot);
        CharacterCold? feederCold = hasFeederSlot ? characters.Cold(feederSlot) : null;
        if (!hasFeederSlot || feederCold is null || !TryGetEligibleFeeder(feederCold, out var feederHive, out var feederMedical))
            return;

        if (command.Feeder == command.Target)
            return;

        if (FogmenFeedTypes.IsAlreadyFullToStart(feederMedical.Hunger, feederMedical.Fed))
        {
            world.Post(_translator.Tr("Already full."));
            return;
        }

        bool hasTargetSlot = characters.TryResolveNext(command.Target, out int targetSlot);
        CharacterCold? targetCold = hasTargetSlot ? characters.Cold(targetSlot) : null;
        if (!hasTargetSlot || targetCold is null || !TryGetEligibleTarget(world, feederHive, targetCold, out var targetMedical, out _))
            return;

        float consumableHp = FogmenFeedTypes.ComputeConsumableHp(targetMedical);
        if (consumableHp <= FogmenFeedTypes.ExhaustedEpsilon)
        {
            world.Post(_translator.Tr("Nothing edible remains on this body."));
            return;
        }

        var feederLastingId = world.LastingIds.GetOrGive(command.Feeder);
        var targetLastingId = world.LastingIds.GetOrGive(command.Target);

        // Clear any prior task bar/clip from an earlier feeding session on this feeder,
        // preserving any deferred sneak-resume flag when chaining targets.
        bool resumeSneakAfterFeed = false;
        if (_assignments.TryGetValue(feederLastingId, out var existing))
        {
            resumeSneakAfterFeed = existing.ResumeSneakAfterFeed;
            ClearPresentation(feederCold, existing);
        }

        feederCold.OrderQueue.Clear();
        feederCold.Running = null;
        TaskStart.Stand(characters, feederSlot);

        float initialBarkDelay = FogmenFeedTypes.ComputeInitialBarkDelaySeconds(
            world.Seed,
            feederLastingId,
            targetLastingId,
            world.Tick);

        _assignments[feederLastingId] = new FeedAssignment
        {
            TargetLastingId = targetLastingId,
            InitialConsumableHp = consumableHp,
            InitialHunger = feederMedical.Hunger,
            ConsumedHp = 0f,
            IsWorking = false,
            ElapsedSeconds = 0f,
            NextBarkSeconds = initialBarkDelay,
            HasReportedCrime = false,
            ResumeSneakAfterFeed = resumeSneakAfterFeed,
        };

        _log(FormattableString.Invariant(
            $"feed started: feeder={feederLastingId.Value} target={targetLastingId.Value} consumableHp={consumableHp:0.0} hunger={feederMedical.Hunger:0.00}"));
    }

    void TickFeed(World world, LastingId feederLastingId, FeedAssignment assignment)
    {
        var characters = world.Characters;
        var feederId = world.LastingIds.Find(feederLastingId);
        if (feederId.IsNone)
        {
            _assignments.Remove(feederLastingId);
            return;
        }

        bool hasFeederSlot = characters.TryResolveNext(feederId, out int feederSlot);
        CharacterCold? feederCold = hasFeederSlot ? characters.Cold(feederSlot) : null;
        if (!hasFeederSlot || feederCold is null)
        {
            _assignments.Remove(feederLastingId);
            return;
        }

        if (!TryGetEligibleFeeder(feederCold, out var feederHive, out var feederMedical))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "feeder invalid");
            return;
        }

        if (FogmenFeedTypes.IsFullWhileFeeding(feederMedical.Hunger, feederMedical.Fed))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "feeder full");
            return;
        }

        // Player manual orders or combat always preempt feeding cleanly.
        bool isHoldingPlayerOrder = PlayerOrders.Holds(world, feederSlot);
        bool hasConflictingTask = feederCold.Running is { } runningTask
            && runningTask.Row != FogmenFeedTypes.FeedTaskType;
        if (isHoldingPlayerOrder || hasConflictingTask)
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "player interrupt");
            return;
        }

        var targetId = world.LastingIds.Find(assignment.TargetLastingId);
        if (targetId.IsNone)
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target gone");
            return;
        }

        bool hasTargetSlot = characters.TryResolveNext(targetId, out int targetSlot);
        CharacterCold? targetCold = hasTargetSlot ? characters.Cold(targetSlot) : null;
        if (!hasTargetSlot || targetCold is null || !TryGetEligibleTarget(world, feederHive, targetCold, out var targetMedical, out var targetRace))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target no longer eligible");
            return;
        }

        if (!FogmenFeedTypes.HasConsumableTissue(targetMedical))
        {
            if (targetMedical.Dead)
                RemoveExhaustedCorpse(world, targetId);

            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target exhausted");
            return;
        }

        ref readonly var feederHot = ref characters.Next[feederSlot];
        var feederPosition = feederHot.Position;
        bool hasSettledWalk = assignment.HasWalkedToTarget
            && (CharacterTask)feederHot.Task != CharacterTask.GoTo;
        if (!IsInReach(world, feederPosition, targetSlot, targetCold, hasSettledWalk, out var approachPoint))
        {
            if (assignment.IsWorking)
            {
                ClearPresentation(feederCold, assignment);
                assignment.IsWorking = false;
            }

            if (!WalkToTarget(world, feederSlot, feederCold, assignment, approachPoint))
                StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target inaccessible");
            return;
        }

        if (!assignment.IsWorking)
        {
            BreakSneakForFeed(feederCold, assignment);
            TaskStart.Stand(characters, feederSlot);
            feederCold.Running = new RunningTask(CharacterTask.Idle, FogmenFeedTypes.FeedTaskType, TaskSource.Order, -1, targetId, null, world.Tick);
            feederCold.DrawnWeapon = WeaponKinds.None;
            feederCold.ModClip = new ModClip(FogmenFeedTypes.FeedClip, world.Tick);
            assignment.IsWorking = true;
            _log(FormattableString.Invariant(
                $"feed work start: feeder={feederLastingId.Value} target={assignment.TargetLastingId.Value} resumeSneak={assignment.ResumeSneakAfterFeed}"));
        }
        else
        {
            BreakSneakForFeed(feederCold, assignment);
            feederCold.ModClip = new ModClip(FogmenFeedTypes.FeedClip, world.Tick);
        }

        FaceTarget(characters, feederSlot, targetSlot);

        // Feeding on any non-criminal / non-bandit body (corpse or living victim) keeps a pending Assault
        // active while feeding so any witness with line of sight catches the Fogman red-handed.
        if (ReportFeedingCrimeIfLawfulTarget(world, feederSlot, targetId, targetCold))
            assignment.HasReportedCrime = true;

        float dt = world.TickSeconds;
        assignment.ElapsedSeconds += dt;
        bool isBarkDue = assignment.ElapsedSeconds >= assignment.NextBarkSeconds;
        if (isBarkDue)
        {
            float nextBarkInterval = FogmenFeedTypes.ComputeNextBarkIntervalSeconds(
                world.Seed,
                feederLastingId,
                assignment.TargetLastingId,
                world.Tick);
            assignment.NextBarkSeconds = assignment.ElapsedSeconds + nextBarkInterval;
            if (!IsUnseenIndoors(world, feederSlot))
            {
                string? eatingDialogueId = _data?.Db.Find(FogmenFeedTypes.EatingSoundsDialogueId) is { Type: FcsRecordType.Dialogue }
                    ? FogmenFeedTypes.EatingSoundsDialogueId
                    : null;
                world.Defer(new DialogueEvent(feederId, targetId, CaptiveSystem.EatingSounds, eatingDialogueId) { Tick = world.Tick + 1 });
            }
        }

        bool wasDead = targetMedical.Dead;
        bool wasUnconscious = !wasDead && targetMedical.Unconscious;
        bool wasConsciousBeforeBite = CanVictimVocalize(targetMedical);
        float previousKoTimer = targetMedical.KoTimer;
        float beforeHp = FogmenFeedTypes.ComputeConsumableHp(targetMedical);
        float rate = FogmenFeedTypes.EatRateForToughness(
            targetCold.Stats?.Toughness ?? 0f,
            targetCold.Stats?.Scale ?? 1f,
            _settings.LiveDeadhiveFeedingSpeed());
        var context = BuildMedicalContext(world, targetId, targetCold, targetRace);

        _medicalEvents.Clear();
        bool dismemberment = _data?.BodyOptions.Dismemberment != Dismemberment.Never;
        bool isMealOver = targetMedical.BeingEaten(rate, dt, context, dismemberment, _medicalEvents, vampiric: false);
        // Native BeingEaten resets KoTimer to -1 to wake bound pole captives; preserve the existing KO timer
        // so feeding on an unconscious NPC never wakes them up.
        if (wasUnconscious && !targetMedical.Dead)
            targetMedical.KoTimer = MathF.Max(targetMedical.KoTimer, previousKoTimer);

        if (isBarkDue && wasConsciousBeforeBite && CanVictimVocalize(targetMedical))
            world.Defer(new DialogueEvent(targetId, feederId, CaptiveSystem.ScreamingTorture) { Tick = world.Tick + 1 });

        ApplyBodyEvents(world, targetId, targetSlot, targetMedical, wasConsciousBeforeBite);

        float afterHp = FogmenFeedTypes.ComputeConsumableHp(targetMedical);
        float fleshRemoved = MathF.Max(0f, beforeHp - afterHp);
        assignment.ConsumedHp += fleshRemoved;

        if (fleshRemoved > 0f)
        {
            float hungerGain = FogmenFeedTypes.HungerGainForFlesh(fleshRemoved, _settings.LiveDeadhiveFeedingEfficiency());
            feederMedical.Hunger = MathF.Min(MedicalState.MaxHunger, feederMedical.Hunger + hungerGain);
            if (targetRace.BleedRate > 0f)
            {
                _bloodTracker.RecordBite(
                    feederLastingId,
                    fleshRemoved,
                    targetRace.BloodColour,
                    _settings.LiveDeadhiveFeedingBloodspatterBuildupRate());
            }
        }

        float progress = ComputeProgress(assignment, feederMedical, afterHp);
        var taskBar = new TaskBar(_translator.Tr(FogmenFeedTypes.TaskBarCaption), progress);
        feederCold.ModTaskBar = taskBar;
        assignment.ActiveBar = taskBar;

        bool isFeederFull = FogmenFeedTypes.IsFullWhileFeeding(feederMedical.Hunger, feederMedical.Fed);
        if (isFeederFull)
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "feeder full");
            return;
        }

        bool justDied = !wasDead && targetMedical.Dead;
        if (justDied && !_settings.LiveConsumeCorpses(feederHive))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target died and corpse consumption is Off");
            return;
        }

        bool isExhausted = afterHp <= FogmenFeedTypes.ExhaustedEpsilon || (wasDead && isMealOver);
        if (isExhausted)
        {
            if (targetMedical.Dead)
                RemoveExhaustedCorpse(world, targetId);

            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "body depleted");
        }
    }

    static bool TryGetEligibleFeeder(
        CharacterCold feederCold,
        out HiveId feederHive,
        [NotNullWhen(true)] out MedicalState? medical)
    {
        feederHive = default;
        medical = null;
        if (feederCold.Medical is not { Dead: false, Incapacitated: false } foundMedical)
            return false;

        if (!feederCold.IsPlayer || !HiveLineageRegistry.TryGetPlayableHive(feederCold.Race?.StringId, out feederHive))
            return false;

        bool isFreeToAct = !feederCold.InCombat
            && !feederCold.IsImprisoned
            && feederCold.CarriedBy.IsNone
            && feederCold.Carrying.IsNone;
        if (!isFreeToAct)
            return false;

        medical = foundMedical;
        return true;
    }

    bool TryGetEligibleTarget(
        World world,
        HiveId feederHive,
        CharacterCold targetCold,
        [NotNullWhen(true)] out MedicalState? medical,
        [NotNullWhen(true)] out RaceData? race)
    {
        medical = null;
        race = null;
        if (targetCold.Medical is not { } foundMedical)
            return false;

        if (!targetCold.CarriedBy.IsNone)
            return false;

        if (targetCold.Race is not { IsRobot: false } foundRace)
            return false;

        if (foundMedical.Dead)
        {
            if (!_settings.LiveConsumeCorpses(feederHive))
                return false;

            medical = foundMedical;
            race = foundRace;
            return true;
        }

        if (!_settings.LiveFeedOnIncapacitated(feederHive))
            return false;

        bool isPlayerMember = targetCold.IsPlayer || (world.Player.Faction >= 0 && targetCold.Faction == world.Player.Faction);
        if (isPlayerMember)
            return false;

        bool isRestrained = targetCold.IsImprisoned && targetCold.InWhat is not null;
        bool isDownOnGround = targetCold.InSomething == HeldState.None && foundMedical.Incapacitated;
        if (!isRestrained && !isDownOnGround)
            return false;

        medical = foundMedical;
        race = foundRace;
        return true;
    }

    static bool IsInReach(
        World world,
        Vector3 feederPosition,
        int targetSlot,
        CharacterCold targetCold,
        bool allowSettledSlack,
        out Vector3 approachPoint)
    {
        if (targetCold is { IsImprisoned: true, InWhat: { } cageId }
            && world.Fixtures.Find(cageId) is { } cage)
        {
            approachPoint = world.Fixtures.FloorMarker(cage.Id, feederPosition, world.Walkability) ?? cage.Position;
            return world.Fixtures.AtCage(cage, feederPosition, moving: false, world.Walkability);
        }

        var targetPosition = world.Characters.Next[targetSlot].Position;
        approachPoint = targetPosition;
        float distance = Vector2.Distance(
            new Vector2(feederPosition.X, feederPosition.Z),
            new Vector2(targetPosition.X, targetPosition.Z));
        float reach = allowSettledSlack ? FogmenFeedTypes.GroundSlack : FogmenFeedTypes.GroundReach;
        return distance <= reach;
    }

    static bool WalkToTarget(World world, int feederSlot, CharacterCold feederCold, FeedAssignment assignment, Vector3 approachPoint)
    {
        var characters = world.Characters;
        var currentTask = (CharacterTask)characters.Next[feederSlot].Task;
        bool isAlreadyWalking = currentTask == CharacterTask.GoTo
            && feederCold.Running is { Row: FogmenFeedTypes.FeedTaskType };
        if (isAlreadyWalking)
            return true;

        if (DestinationAccess.WalkRefused(world, feederSlot, FogmenFeedTypes.FeedTaskType, approachPoint))
            return false;

        var goal = new Vector2(approachPoint.X, approachPoint.Z);
        var result = TaskStart.Walk(world, feederSlot, goal, SpeedMode.Run, FogmenFeedTypes.FeedTaskType, TaskSource.Order);
        if (result == StartResult.Inaccessible)
            return false;

        assignment.HasWalkedToTarget = true;
        return true;
    }

    static void FaceTarget(CharacterTable characters, int feederSlot, int targetSlot)
    {
        ref var feederHot = ref characters.Next[feederSlot];
        var delta = characters.Next[targetSlot].Position - feederHot.Position;
        if (delta.X * delta.X + delta.Z * delta.Z > 1e-4f)
            feederHot.Yaw = MathF.Atan2(delta.X, delta.Z);
    }

    MedicalContext BuildMedicalContext(World world, CharacterId targetId, CharacterCold targetCold, RaceData targetRace)
    {
        var constants = _data?.Bodies.Constants ?? new GameConstants();
        var options = _data?.BodyOptions ?? new BodyOptions();
        return new MedicalContext(constants, options, targetRace)
        {
            Toughness = targetCold.Stats?.ScaledToughness ?? 0f,
            Strength = targetCold.Stats?.Strength ?? 50f,
            HasStats = targetCold.Stats is not null,
            Seed = world.Seed,
            CharacterKey = Rng.Key(targetId),
        };
    }

    static bool CanVictimVocalize(MedicalState medical) =>
        !medical.Dead && !medical.Unconscious && !medical.Coma && !medical.Incapacitated;

    void ApplyBodyEvents(
        World world,
        CharacterId targetId,
        int targetSlot,
        MedicalState targetMedical,
        bool wasConsciousBeforeBite)
    {
        foreach (var medicalEvent in _medicalEvents)
        {
            if (medicalEvent.Kind is MedicalEventKind.Died or MedicalEventKind.KnockedOut)
            {
                TaskStart.Stand(world.Characters, targetSlot);
            }
            else if (medicalEvent.Kind == MedicalEventKind.PartSevered
                && medicalEvent.Part >= 0
                && medicalEvent.Part < targetMedical.Parts.Count)
            {
                var part = targetMedical.Parts[medicalEvent.Part].Template;
                world.Characters.LimbsChanged.Enqueue((targetSlot, part.LimbSlot, false));
                bool canCry = wasConsciousBeforeBite && medicalEvent.Conscious && CanVictimVocalize(targetMedical);
                if (canCry && DialogueEvents.LostLimb(part) is { } cryEvent)
                    world.Defer(new DialogueEvent(targetId, CharacterId.None, cryEvent) { Tick = world.Tick + 1, AwakeAtSource = true });
            }
        }
    }

    static bool ReportFeedingCrimeIfLawfulTarget(
        World world,
        int feederSlot,
        CharacterId targetId,
        CharacterCold targetCold)
    {
        var crimeSystem = world.SystemOf<CrimeSystem>();
        if (crimeSystem is null)
            return false;

        if (IsCriminalOrBanditTarget(crimeSystem, targetCold))
            return false;

        return crimeSystem.SetPending(world, feederSlot, CrimeCode.Assault, targetCold.Faction, targetId, CrimeSystem.MinTimer);
    }

    static bool IsCriminalOrBanditTarget(CrimeSystem crimeSystem, CharacterCold targetCold)
    {
        if (crimeSystem.Factions.Lawless(targetCold.Faction))
            return true;

        if (targetCold.NpcClass == FundamentalType.Bandit)
            return true;

        if (targetCold.Bounties is { Any: true })
            return true;

        if (targetCold.Pending is not null || targetCold.RecentlyWanted > 0f)
            return true;

        return false;
    }

    static void BreakSneakForFeed(CharacterCold feederCold, FeedAssignment assignment)
    {
        if ((feederCold.Orders & CharacterOrders.Sneak) == 0)
            return;

        assignment.ResumeSneakAfterFeed = true;
        feederCold.Orders &= ~CharacterOrders.Sneak;
        if (feederCold.Medical is { } medical)
            medical.StayingLow = false;
    }

    bool IsExposedOrInCombat(World world, int feederSlot, CharacterCold feederCold)
    {
        if (feederCold.InCombat || feederCold.Fleeing)
            return true;

        if (feederCold.Medical is not { Dead: false, Incapacitated: false }
            || feederCold.IsImprisoned
            || !feederCold.CarriedBy.IsNone)
        {
            return true;
        }

        if (feederCold.Pending is { Witnessed: true })
            return true;

        if (feederCold.StealthExposure == StealthExposure.Detected
            && world.Tick - feederCold.StealthExposureTick <= RecentExposureWindowTicks)
        {
            return true;
        }

        var characters = world.Characters;
        var next = characters.Next;
        var feederPosition = next[feederSlot].Position;
        var relations = _data?.Relations;
        float baseSight = world.SystemOf<AggroSystem>()?.Settings.SightRange ?? AggroSystem.OutdoorSight;

        int highWater = Math.Min(characters.HighWater, next.Length);
        for (int observerSlot = 0; observerSlot < highWater; observerSlot++)
        {
            if (observerSlot == feederSlot || !next[observerSlot].Alive)
                continue;

            var observerCold = characters.Cold(observerSlot);
            if (observerCold is not { IsPlayer: false, IsImprisoned: false, Medical.Incapacitated: false })
                continue;

            if (!observerCold.CarriedBy.IsNone)
                continue;

            if (observerCold.Faction == feederCold.Faction)
                continue;

            if (relations is not null && relations.IsAlly(observerCold.Faction, feederCold.Faction))
                continue;

            if (Orders.Alertness(observerCold) <= 0f)
                continue;

            float range = MathF.Max(0f, AggroSystem.RangeOf(observerCold, baseSight));
            if (range > 0f
                && CanObserverSee(world, observerSlot, feederSlot, next[observerSlot].Position, feederPosition, range) > 0f)
            {
                return true;
            }
        }

        return false;
    }

    float ComputeProgress(FeedAssignment assignment, MedicalState feederMedical, float remainingConsumableHp)
    {
        float hungerNeeded = MathF.Max(0f, MedicalState.MaxHunger - assignment.InitialHunger);
        float efficiency = _settings.LiveDeadhiveFeedingEfficiency();
        float hpForFullHunger = efficiency > 0f
            ? hungerNeeded / (FogmenFeedTypes.BaseHungerPerHp * efficiency)
            : float.PositiveInfinity;
        float totalSessionHp = MathF.Min(assignment.InitialConsumableHp, hpForFullHunger);
        if (totalSessionHp <= FogmenFeedTypes.ExhaustedEpsilon)
            return 1f;

        float bodyProgress = Math.Clamp(assignment.ConsumedHp / totalSessionHp, 0f, 1f);
        float hungerProgress = hungerNeeded > FogmenFeedTypes.FullStopEpsilon
            ? Math.Clamp((feederMedical.Hunger - assignment.InitialHunger) / hungerNeeded, 0f, 1f)
            : 1f;
        float depletionProgress = remainingConsumableHp <= FogmenFeedTypes.ExhaustedEpsilon ? 1f : bodyProgress;
        return Math.Clamp(MathF.Max(depletionProgress, hungerProgress), 0f, 1f);
    }

    void StopFeed(
        World world,
        LastingId feederLastingId,
        int feederSlot,
        CharacterCold feederCold,
        FeedAssignment assignment,
        string reason)
    {
        ClearPresentation(feederCold, assignment);
        if (feederCold.Running is { Row: FogmenFeedTypes.FeedTaskType })
        {
            feederCold.Running = null;
            TaskStart.Stand(world.Characters, feederSlot);
        }

        if (assignment.ResumeSneakAfterFeed && !IsExposedOrInCombat(world, feederSlot, feederCold))
            feederCold.Orders |= CharacterOrders.Sneak;

        _assignments.Remove(feederLastingId);
        _log(FormattableString.Invariant(
            $"feed ended: feeder={feederLastingId.Value} target={assignment.TargetLastingId.Value} consumedHp={assignment.ConsumedHp:0.0} reason={reason}"));
    }

    static void ClearPresentation(CharacterCold feederCold, FeedAssignment assignment)
    {
        if (feederCold.ModClip is { Name: var clipName } && string.Equals(clipName, FogmenFeedTypes.FeedClip, StringComparison.Ordinal))
            feederCold.ModClip = null;

        if (feederCold.ActionClip == FogmenFeedTypes.FeedClip)
            feederCold.ActionClip = null;

        if (assignment.ActiveBar is { } ownedBar && feederCold.ModTaskBar == ownedBar)
            feederCold.ModTaskBar = null;

        assignment.ActiveBar = null;
    }

    static void RemoveExhaustedCorpse(World world, CharacterId targetId)
    {
        world.Uniques.Left(targetId);
        world.Characters.Remove(targetId);
    }

    static bool IsUnseenIndoors(World world, int slot) =>
        world.ShownInteriors is { } shownInteriors
        && world.Sight.BuildingOf(slot) is { } buildingKey
        && !shownInteriors.Contains(buildingKey);

    static float SanitizeNonNegative(float value) => float.IsFinite(value) && value >= 0f ? value : 0f;
}
