using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Text;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Ai;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Dialogue;
using Meitou.Localisation;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Aggro;
using Meitou.Simulation.Ai;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Carriers;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Kidnap;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Movement;
using Meitou.Simulation.Player;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Simulation system owning per-Hive predatory feeding on corpses, incapacitated victims,
/// and restrained captives. Reuses <see cref="MedicalState.BeingEaten"/>, API v9
/// <see cref="CharacterCold.ModClip"/>, and <see cref="CharacterCold.ModTaskBar"/> with proportional
/// hunger restoration and save-safe depletion limits.
/// </summary>
public sealed class FogmenFeedSystem : ITickSystem, IWorldReady, IStateHashed, IModSaveData, IPausedCommandHandler, ISnapshotSource, ICharacterRemovedObserver
{
    const uint SaveMagic = 0x50484631; // "PHF1"
    const int SaveFormatVersion = 4;
    const int MaxDeclarantKeyBytes = 256;
    internal const int MaxSavedAssignments = 512;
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
        public bool PendingWarProvocation { get; set; }
        public string? WarDeclarantKey { get; set; }
        public TaskBar? ActiveBar { get; set; }
    }

    readonly PopulationData? _data;
    readonly SettingsBridge _settings;
    readonly Action<string> _log;
    readonly PlayableHiversTranslator _translator;
    readonly RngPurpose _rngPurpose;
    readonly Dictionary<LastingId, FeedAssignment> _assignments = [];
    readonly List<LastingId> _tickKeys = [];
    readonly HashSet<LastingId> _activelyFeeding = [];
    readonly List<MedicalEvent> _medicalEvents = [];
    readonly FogmenFeedBloodTracker _bloodTracker = new();

    /// <summary>Initializes the predatory feeding system.</summary>
    public FogmenFeedSystem(
        PopulationData? data,
        SettingsBridge settings,
        Action<string> log,
        PlayableHiversTranslator? translator = null,
        RngPurpose rngPurpose = FogmenFeedTypes.DefaultRngPurpose)
    {
        _data = data;
        _settings = settings;
        _log = log;
        _translator = translator ?? PlayableHiversTranslator.English;
        _rngPurpose = rngPurpose;
    }

    /// <summary>Implements <see cref="IWorldReady.Ready"/> — clears feeding state cleanly on new worlds.</summary>
    public void Ready(World world, bool fromSave)
    {
        if (!fromSave)
        {
            _assignments.Clear();
            _bloodTracker.Clear();
        }
    }

    /// <summary>Implements <see cref="ICharacterRemovedObserver.Removed"/> — cleans up internal feeding and bloodspatter state when a character is removed.</summary>
    public void Removed(World world, in CharacterRemoved removed)
    {
        var id = removed.Character;
        var lastingId = LastingId.None;
        if ((uint)id.Slot < (uint)world.Characters.HighWater
            && world.Characters.Cold(id.Slot) is { LastingId: { IsNone: false } foundLasting })
        {
            lastingId = foundLasting;
            _assignments.Remove(foundLasting);
        }

        _bloodTracker.Remove(lastingId, id);
    }

    /// <summary>Implements <see cref="ISnapshotSource.Publish"/> — publishes active feeding bloodspatter lock-free.</summary>
    public object? Publish(World world) => _bloodTracker.BuildSnapshot();

    /// <summary>Number of active feeding assignments (for diagnostics and tests).</summary>
    internal int ActiveCount => _assignments.Count;

    /// <summary>Display-only feeding bloodspatter tracker (for diagnostics and tests).</summary>
    internal FogmenFeedBloodTracker BloodTracker => _bloodTracker;

    /// <summary>Implements <see cref="ITickSystem.Inputs"/>.</summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        HashSet<(int Faction, int TargetFaction, int Reason)>? postedRefusals = null;
        foreach (var command in commands.OfType<FogmenFeedCommand>())
            StartFeed(world, command, ref postedRefusals);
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
            hasher.Add(assignment.HasWalkedToTarget ? 1 : 0);
            hasher.Add(assignment.PendingWarProvocation ? 1 : 0);
            if (assignment.PendingWarProvocation && assignment.WarDeclarantKey is { Length: > 0 } key)
            {
                hasher.Add(key.Length);
                foreach (char ch in key)
                    hasher.Add(ch);
            }
            else
            {
                hasher.Add(0);
            }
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
            writer.Write(assignment.HasWalkedToTarget);
            writer.Write(assignment.PendingWarProvocation);
            if (assignment.PendingWarProvocation)
            {
                byte[] keyBytes = string.IsNullOrEmpty(assignment.WarDeclarantKey)
                    ? []
                    : Encoding.UTF8.GetBytes(assignment.WarDeclarantKey);
                if (keyBytes.Length > MaxDeclarantKeyBytes)
                    keyBytes = [];

                writer.Write((ushort)keyBytes.Length);
                if (keyBytes.Length > 0)
                    writer.Write(keyBytes);
            }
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

        int boolCount = version >= 4 ? 5 : (version >= 2 ? 3 : 2);
        int entryBytes = sizeof(ulong) * 2 + sizeof(float) * 5 + sizeof(bool) * boolCount;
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
            bool hasWalkedToTarget = version >= 4 && reader.ReadBoolean();
            bool pendingWarProvocation = version >= 4 && reader.ReadBoolean();
            string? warDeclarantKey = null;
            if (version >= 4 && pendingWarProvocation)
            {
                if (stream.Length - stream.Position < sizeof(ushort))
                {
                    isTruncated = true;
                    break;
                }

                ushort declarantByteLen = reader.ReadUInt16();
                if (declarantByteLen > MaxDeclarantKeyBytes || stream.Length - stream.Position < declarantByteLen)
                {
                    isTruncated = true;
                    break;
                }

                if (declarantByteLen > 0)
                    warDeclarantKey = Encoding.UTF8.GetString(reader.ReadBytes(declarantByteLen));
            }

            if (feederIdValue == 0 || targetIdValue == 0)
                continue;

            _assignments[new LastingId(feederIdValue)] = new FeedAssignment
            {
                TargetLastingId = new LastingId(targetIdValue),
                InitialConsumableHp = initialConsumableHp,
                InitialHunger = initialHunger,
                ConsumedHp = consumedHp,
                IsWorking = isWorking,
                HasWalkedToTarget = hasWalkedToTarget,
                ElapsedSeconds = elapsedSeconds,
                NextBarkSeconds = nextBarkSeconds,
                HasReportedCrime = hasReportedCrime,
                ResumeSneakAfterFeed = resumeSneakAfterFeed,
                PendingWarProvocation = pendingWarProvocation,
                WarDeclarantKey = warDeclarantKey,
            };
        }

        if (!isTruncated && version >= 3)
            _bloodTracker.Read(reader);
    }

    const int RefusalReasonMutualWar = 1;
    const int RefusalReasonLeadership = 2;

    void StartFeed(
        World world,
        FogmenFeedCommand command,
        ref HashSet<(int Faction, int TargetFaction, int Reason)>? postedRefusals)
    {
        var characters = world.Characters;
        bool hasFeederSlot = characters.TryResolveNext(command.Feeder, out int feederSlot);
        CharacterCold? feederCold = hasFeederSlot ? characters.Cold(feederSlot) : null;
        var feederHumanFaction = PlayerFactionHelper.ResolveHumanFaction(world, feederCold);
        if (!hasFeederSlot
            || feederCold is null
            || feederCold.Departed
            || PlayerFactionHelper.IsHeldInCreation(world, command.Feeder, feederHumanFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, feederHumanFaction)
            || !PlayerFactionHelper.IsCommandFromOwner(world, command, feederCold)
            || !TryGetEligibleFeeder(feederCold, out var feederHive, out var feederMedical))
        {
            return;
        }

        if (command.Feeder == command.Target)
            return;

        bool hasTargetSlot = characters.TryResolveNext(command.Target, out int targetSlot);
        CharacterCold? targetCold = hasTargetSlot ? characters.Cold(targetSlot) : null;
        if (!hasTargetSlot
            || targetCold is null
            || !TryGetEligibleTarget(world, feederCold, feederHive, command.Target, targetCold, out var targetMedical, out _))
        {
            return;
        }

        if (FogmenFeedTypes.IsAlreadyFullToStart(feederMedical.Hunger, feederMedical.Fed))
        {
            world.Post(command, _translator.Tr("Already full."));
            return;
        }

        float consumableHp = FogmenFeedTypes.ComputeConsumableHp(targetMedical);
        if (consumableHp <= FogmenFeedTypes.ExhaustedEpsilon)
        {
            world.Post(command, _translator.Tr("Nothing edible remains on this body."));
            return;
        }

        if (IsMutualWarShielded(world, feederSlot, feederCold, targetSlot, targetCold, out var shieldedTargetFaction)
            && shieldedTargetFaction is not null)
        {
            int ffIndex = feederHumanFaction?.Index ?? feederCold.Faction;
            int tfIndex = shieldedTargetFaction.Index;
            postedRefusals ??= [];
            if (postedRefusals.Add((ffIndex, tfIndex, RefusalReasonMutualWar)))
            {
                string targetLabel = GetClanLabel(world, ResolveRelations(world), shieldedTargetFaction);
                world.Post(command, _translator.TrFormat("You are not at war with {1}.", targetLabel));
            }

            return;
        }

        bool wouldProvoke = WouldProvokeInterClanWar(
            world,
            feederSlot,
            feederCold,
            targetSlot,
            targetCold,
            targetMedical.Dead,
            out var provokingFaction,
            out var provokedFaction);
        var commandSeat = world.Players.SeatOf(command);
        if (wouldProvoke
            && provokingFaction is not null
            && provokedFaction is not null
            && commandSeat is { Id: not 0 }
            && !commandSeat.Faction.Roles.Leads(commandSeat.MemberKey))
        {
            postedRefusals ??= [];
            if (postedRefusals.Add((provokingFaction.Index, provokedFaction.Index, RefusalReasonLeadership)))
                world.Post(command, _translator.Tr("Only your faction's leaders can declare war."));

            return;
        }

        var feederPosition = characters.Next[feederSlot].Position;
        IsInReach(world, feederSlot, feederPosition, feederCold, targetSlot, targetCold, allowSettledSlack: false, out var approachPoint);
        if (!IsTargetAccessible(world, feederSlot, feederPosition, feederCold, targetSlot, targetCold, approachPoint, clearRunningForCheck: true))
            return;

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
            world.Tick,
            _rngPurpose);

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
            PendingWarProvocation = wouldProvoke,
            WarDeclarantKey = wouldProvoke && commandSeat is { Id: > 0 } ? commandSeat.MemberKey : null,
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
            if (PlayerFactionHelper.IsHeldInTable(characters, feederLastingId))
                return;

            _assignments.Remove(feederLastingId);
            return;
        }

        bool hasFeederSlot = characters.TryResolveNext(feederId, out int feederSlot);
        CharacterCold? feederCold = hasFeederSlot ? characters.Cold(feederSlot) : null;
        if (!hasFeederSlot || feederCold is null)
        {
            if (PlayerFactionHelper.IsHeldInTable(characters, feederId))
                return;

            _assignments.Remove(feederLastingId);
            return;
        }

        var feederHumanFaction = PlayerFactionHelper.ResolveHumanFaction(world, feederCold);
        if (feederCold.Departed
            || PlayerFactionHelper.IsHeldInCreation(world, feederId, feederHumanFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, feederHumanFaction))
        {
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
        if (!hasTargetSlot
            || targetCold is null
            || !TryGetEligibleTarget(world, feederCold, feederHive, targetId, targetCold, out var targetMedical, out var targetRace))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target no longer eligible");
            return;
        }

        if (IsMutualWarShielded(world, feederSlot, feederCold, targetSlot, targetCold, out _))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "mutual war shield");
            return;
        }

        if (WouldProvokeInterClanWar(world, feederSlot, feederCold, targetSlot, targetCold, targetMedical.Dead, out _, out _))
        {
            if (!assignment.PendingWarProvocation)
            {
                StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "no longer at war or left pvp zone");
                return;
            }
        }
        else if (assignment.PendingWarProvocation)
        {
            assignment.PendingWarProvocation = false;
            assignment.WarDeclarantKey = null;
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
        var currentTask = (CharacterTask)feederHot.Task;
        bool hasSettledWalk = assignment.HasWalkedToTarget && currentTask != CharacterTask.GoTo;
        if (hasSettledWalk && feederCold.WalkEnd == WalkEnd.Failed)
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "path failed");
            return;
        }

        if (!IsInReach(world, feederSlot, feederPosition, feederCold, targetSlot, targetCold, hasSettledWalk, out var approachPoint))
        {
            if (assignment.IsWorking)
            {
                ClearPresentation(feederCold, assignment);
                assignment.IsWorking = false;
            }

            if (!WalkToTarget(world, feederSlot, feederPosition, feederCold, targetSlot, targetCold, assignment, approachPoint))
                StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target inaccessible");
            return;
        }

        if (!IsTargetAccessible(world, feederSlot, feederPosition, feederCold, targetSlot, targetCold, approachPoint, clearRunningForCheck: false))
        {
            StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "target inaccessible");
            return;
        }

        if (assignment.PendingWarProvocation)
        {
            assignment.PendingWarProvocation = false;
            string? declarantKey = assignment.WarDeclarantKey;
            assignment.WarDeclarantKey = null;

            if (WouldProvokeInterClanWar(
                    world,
                    feederSlot,
                    feederCold,
                    targetSlot,
                    targetCold,
                    targetMedical.Dead,
                    out var provokingFaction,
                    out var provokedFaction)
                && provokingFaction is not null
                && provokedFaction is not null)
            {
                if (declarantKey is { Length: > 0 } && !provokingFaction.Roles.Leads(declarantKey))
                {
                    world.Post(provokingFaction, _translator.Tr("Only your faction's leaders can declare war."));
                    StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "no longer leader");
                    return;
                }

                if (!TryProvokeInterClanWar(world, provokingFaction, provokedFaction))
                {
                    StopFeed(world, feederLastingId, feederSlot, feederCold, assignment, "war declaration failed");
                    return;
                }

                ClearSiblingWarProvocations(world, provokingFaction, provokedFaction);
            }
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
            if (feederCold.Running is null)
            {
                TaskStart.Stand(characters, feederSlot);
                feederCold.Running = new RunningTask(CharacterTask.Idle, FogmenFeedTypes.FeedTaskType, TaskSource.Order, -1, targetId, null, world.Tick);
                feederCold.DrawnWeapon = WeaponKinds.None;
            }

            feederCold.ModClip = new ModClip(FogmenFeedTypes.FeedClip, world.Tick);
        }

        FaceTarget(characters, feederSlot, targetSlot);

        // Feeding on any lawful non-criminal, non-bandit, non-hostile target maintains a pending Assault crime
        // (viaWrapper: true closes disguised-uniform bypasses) and runs a serial witness-escalation sweep for
        // non-booking factions (Swampers, Tech Hunters, Nomads) without violating ICrimeObserver contracts.
        ReportAndEscalateLawfulFeeding(world, feederSlot, feederId, feederCold, targetId, targetCold);

        float dt = world.TickSeconds;
        assignment.ElapsedSeconds += dt;
        bool isBarkDue = assignment.ElapsedSeconds >= assignment.NextBarkSeconds;
        if (isBarkDue)
        {
            float nextBarkInterval = FogmenFeedTypes.ComputeNextBarkIntervalSeconds(
                world.Seed,
                feederLastingId,
                assignment.TargetLastingId,
                world.Tick,
                _rngPurpose);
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

        bool justDied = !wasDead && targetMedical.Dead;
        if (!wasDead && fleshRemoved > 0f)
        {
            if (justDied)
                Deaths.Report(world, targetId, feederId, DeathSite.Eaten);

            if (!assignment.HasReportedCrime || justDied)
            {
                world.SystemOf<CombatSystem>()?.ModBlow(world, feederSlot, targetSlot, death: justDied);
                assignment.HasReportedCrime = true;
            }
        }

        if (justDied
            && PlayerFactionHelper.ResolveHumanFaction(world, targetCold) is { Exists: true, Dissolved: false } victimFaction
            && victimFaction != PlayerFactionHelper.ResolveHumanFaction(world, feederCold))
        {
            var db = (_data ?? world.SystemOf<PopulationSystem>()?.Data)?.Db;
            string rawName = targetCold.Name;
            string shownName = !ShownText.Any
                ? rawName
                : db is not null
                    ? db.ShownName("character", targetCold.RecordId, rawName, targetCold.LastingId.Value, ShownPlace.Notice)
                    : ShownText.Name("character", targetCold.RecordId, "", rawName, targetCold.LastingId.Value, ShownPlace.Notice);
            if (!string.IsNullOrWhiteSpace(shownName))
                world.Post(victimFaction, _translator.TrFormat("{1} has been eaten alive.", shownName));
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

        if (!feederCold.IsPlayer
            || feederCold.Race is not { } feederRace
            || (feederRace.IsRobot && feederRace.HungerRate <= 0f))
        {
            return false;
        }

        if (!HiveLineageRegistry.TryGetPlayableHive(feederRace.StringId, out feederHive))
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
        CharacterCold feederCold,
        HiveId feederHive,
        CharacterId targetId,
        CharacterCold targetCold,
        [NotNullWhen(true)] out MedicalState? medical,
        [NotNullWhen(true)] out RaceData? race)
    {
        medical = null;
        race = null;
        if (targetCold.Departed || targetCold.Medical is not { } foundMedical)
            return false;

        if (!targetCold.CarriedBy.IsNone)
            return false;

        if (targetCold.Race is not { IsRobot: false } foundRace)
            return false;

        var targetFaction = PlayerFactionHelper.ResolveHumanFaction(world, targetCold);
        if (PlayerFactionHelper.IsHeldInCreation(world, targetId, targetFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, targetFaction))
        {
            return false;
        }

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

        if (PlayerFactionHelper.IsSamePlayerFaction(world, feederCold, targetCold))
            return false;

        bool isRestrained = targetCold.IsImprisoned && targetCold.InWhat is not null;
        bool isDownOnGround = targetCold.InSomething == HeldState.None && foundMedical.Incapacitated;
        if (!isRestrained && !isDownOnGround)
            return false;

        medical = foundMedical;
        race = foundRace;
        return true;
    }

    FactionRelations? ResolveRelations(World world) =>
        _data?.Relations
        ?? world.SystemOf<PopulationSystem>()?.Data.Relations
        ?? world.SystemOf<AggroSystem>()?.Relations
        ?? world.SystemOf<CrimeSystem>()?.Relations;

    string GetClanLabel(World world, FactionRelations? relations, PlayerFaction faction)
    {
        if (faction.FactionName is { Length: > 0 } customName)
            return customName;

        var popData = _data ?? world.SystemOf<PopulationSystem>()?.Data;
        if (popData is not null && popData.Relations.Knows(faction.Index))
            return popData.ShownFactionName(faction.Index);

        return relations?.FactionOf(faction.Index)?.Name ?? string.Empty;
    }

    static bool AreBothInPvpZone(World world, int feederSlot, int targetSlot) =>
        world.PvpZone is { } zone
        && zone.Holds(world.Characters.Next[feederSlot].Position)
        && zone.Holds(world.Characters.Next[targetSlot].Position);

    bool IsMutualWarShielded(
        World world,
        int feederSlot,
        CharacterCold feederCold,
        int targetSlot,
        CharacterCold targetCold,
        [NotNullWhen(true)] out PlayerFaction? targetFaction)
    {
        targetFaction = null;
        if (!world.Players.MutualWar)
            return false;

        var feederFaction = PlayerFactionHelper.ResolveHumanFaction(world, feederCold);
        var resolvedTarget = PlayerFactionHelper.ResolveHumanFaction(world, targetCold);
        if (feederFaction is not { Exists: true, Dissolved: false }
            || resolvedTarget is not { Exists: true, Dissolved: false }
            || feederFaction == resolvedTarget)
        {
            return false;
        }

        if (ResolveRelations(world) is not { } relations
            || relations.Treaty(feederFaction.Index, resolvedTarget.Index) == FactionTreaty.War
            || AreBothInPvpZone(world, feederSlot, targetSlot))
        {
            return false;
        }

        targetFaction = resolvedTarget;
        return true;
    }

    bool WouldProvokeInterClanWar(
        World world,
        int feederSlot,
        CharacterCold feederCold,
        int targetSlot,
        CharacterCold targetCold,
        bool isTargetDead,
        [NotNullWhen(true)] out PlayerFaction? feederFaction,
        [NotNullWhen(true)] out PlayerFaction? targetFaction)
    {
        feederFaction = null;
        targetFaction = null;
        if (isTargetDead
            || world.Players.Mode != PlayerMode.FreeClans
            || world.Players.MutualWar
            || !feederCold.IsPlayer
            || !targetCold.IsPlayer)
        {
            return false;
        }

        var ff = PlayerFactionHelper.ResolveHumanFaction(world, feederCold);
        var tf = PlayerFactionHelper.ResolveHumanFaction(world, targetCold);
        if (ff is not { Exists: true, Dissolved: false }
            || tf is not { Exists: true, Dissolved: false }
            || ff == tf)
        {
            return false;
        }

        if (ResolveRelations(world) is not { } relations
            || !relations.IsHuman(ff.Index)
            || !relations.IsHuman(tf.Index)
            || relations.Treaty(ff.Index, tf.Index) == FactionTreaty.War
            || AreBothInPvpZone(world, feederSlot, targetSlot))
        {
            return false;
        }

        feederFaction = ff;
        targetFaction = tf;
        return true;
    }

    bool TryProvokeInterClanWar(World world, PlayerFaction feederFaction, PlayerFaction targetFaction)
    {
        if (ResolveRelations(world) is not { } relations
            || !relations.IsHuman(feederFaction.Index)
            || !relations.IsHuman(targetFaction.Index))
        {
            return false;
        }

        relations.SetTreaty(feederFaction.Index, targetFaction.Index, FactionTreaty.War);
        if (relations.Treaty(feederFaction.Index, targetFaction.Index) != FactionTreaty.War)
            return false;

        world.Announce(_translator.TrFormat(
            "{1} declared war on {2}.",
            GetClanLabel(world, relations, feederFaction),
            GetClanLabel(world, relations, targetFaction)));
        return true;
    }

    static string? ResolveCharacterBuilding(World world, int slot, Vector3 position, CharacterCold? cold = null)
    {
        if (cold is { IsImprisoned: true, InWhat: { } cageId }
            && world.Fixtures.Find(cageId) is { Building.Length: > 0 } cage
            && (world.Sight.HasRoom(cage.Building) || world.Fixtures.IsShut(cage.Building)))
        {
            return cage.Building;
        }

        return world.Sight.LocationBuildingOf(slot) ?? DestinationAccess.BuildingAt(world, position);
    }

    static bool IsTargetAccessible(
        World world,
        int feederSlot,
        Vector3 feederPosition,
        CharacterCold feederCold,
        int targetSlot,
        CharacterCold targetCold,
        Vector3 approachPoint,
        bool clearRunningForCheck)
    {
        string? feederBuilding = ResolveCharacterBuilding(world, feederSlot, feederPosition);
        string? targetBuilding = ResolveCharacterBuilding(world, targetSlot, approachPoint, targetCold);
        if (string.Equals(feederBuilding, targetBuilding, StringComparison.Ordinal))
            return true;

        var savedRunning = feederCold.Running;
        if (clearRunningForCheck)
            feederCold.Running = null;
        try
        {
            if (DestinationAccess.WalkRefused(world, feederSlot, TaskType.MoveOnFreeWillFast, approachPoint))
                return false;

            return targetBuilding is null
                || DestinationAccess.Accessible(world, feederSlot, targetBuilding, animalDefault: false, restricted: false);
        }
        finally
        {
            if (clearRunningForCheck)
                feederCold.Running = savedRunning;
        }
    }

    static bool IsInReach(
        World world,
        int feederSlot,
        Vector3 feederPosition,
        CharacterCold feederCold,
        int targetSlot,
        CharacterCold targetCold,
        bool allowSettledSlack,
        out Vector3 approachPoint)
    {
        string? feederBuilding = ResolveCharacterBuilding(world, feederSlot, feederPosition, feederCold);
        if (targetCold is { IsImprisoned: true, InWhat: { } cageId }
            && world.Fixtures.Find(cageId) is { } cage)
        {
            approachPoint = world.Fixtures.FloorMarker(cage.Id, feederPosition, world.Walkability) ?? cage.Position;
            string? cageBuilding = ResolveCharacterBuilding(world, targetSlot, approachPoint, targetCold);
            return string.Equals(feederBuilding, cageBuilding, StringComparison.Ordinal)
                && world.Fixtures.AtCage(cage, feederPosition, moving: false, world.Walkability);
        }

        var targetPosition = world.Characters.Next[targetSlot].Position;
        approachPoint = targetPosition;
        string? targetBuilding = ResolveCharacterBuilding(world, targetSlot, targetPosition, targetCold);
        if (!string.Equals(feederBuilding, targetBuilding, StringComparison.Ordinal))
            return false;

        if (MathF.Abs(feederPosition.Y - targetPosition.Y) >= FixtureRegistry.WorkHeight)
            return false;

        float distance = Vector2.Distance(
            new Vector2(feederPosition.X, feederPosition.Z),
            new Vector2(targetPosition.X, targetPosition.Z));
        float reach = allowSettledSlack ? FogmenFeedTypes.GroundSlack : FogmenFeedTypes.GroundReach;
        return distance <= reach;
    }

    void ClearSiblingWarProvocations(World world, PlayerFaction provokingFaction, PlayerFaction provokedFaction)
    {
        foreach (var (otherFeederLastingId, other) in _assignments)
        {
            if (!other.PendingWarProvocation)
                continue;

            var otherFeederId = world.LastingIds.Find(otherFeederLastingId);
            var otherTargetId = world.LastingIds.Find(other.TargetLastingId);
            if (!otherFeederId.IsNone
                && !otherTargetId.IsNone
                && world.Characters.TryResolveNext(otherFeederId, out int otherFeederSlot)
                && world.Characters.TryResolveNext(otherTargetId, out int otherTargetSlot)
                && world.Characters.Cold(otherFeederSlot) is { } otherFeederCold
                && world.Characters.Cold(otherTargetSlot) is { } otherTargetCold
                && PlayerFactionHelper.ResolveHumanFaction(world, otherFeederCold) == provokingFaction
                && PlayerFactionHelper.ResolveHumanFaction(world, otherTargetCold) == provokedFaction)
            {
                other.PendingWarProvocation = false;
                other.WarDeclarantKey = null;
            }
        }
    }

    static bool WalkToTarget(
        World world,
        int feederSlot,
        Vector3 feederPosition,
        CharacterCold feederCold,
        int targetSlot,
        CharacterCold targetCold,
        FeedAssignment assignment,
        Vector3 approachPoint)
    {
        if (!IsTargetAccessible(world, feederSlot, feederPosition, feederCold, targetSlot, targetCold, approachPoint, clearRunningForCheck: false))
            return false;

        var characters = world.Characters;
        var currentTask = (CharacterTask)characters.Next[feederSlot].Task;
        bool isAlreadyWalking = currentTask == CharacterTask.GoTo
            && feederCold.Running is { Row: FogmenFeedTypes.FeedTaskType };
        if (isAlreadyWalking)
            return true;

        feederCold.WalkEnd = WalkEnd.None;
        var result = TaskStart.Walk(world, feederSlot, approachPoint, SpeedMode.Run, FogmenFeedTypes.FeedTaskType, TaskSource.Order);
        if (result != StartResult.Started)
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

    void ReportAndEscalateLawfulFeeding(
        World world,
        int feederSlot,
        CharacterId feederId,
        CharacterCold feederCold,
        CharacterId targetId,
        CharacterCold targetCold)
    {
        if (feederCold.IsPlayer && targetCold.IsPlayer)
            return;

        var crimeSystem = world.SystemOf<CrimeSystem>();
        if (crimeSystem is null)
            return;

        if (!IsLawfulFeedingTarget(crimeSystem, feederCold, targetCold))
            return;

        // Pass viaWrapper: true so working disguises cannot eat a faction's people in plain sight crime-free.
        crimeSystem.SetPending(world, feederSlot, CrimeCode.Assault, targetCold.Faction, targetId, CrimeSystem.MinTimer, viaWrapper: true);

        int sweepEvery = Math.Max(1, world.Every(crimeSystem.Settings.SweepEveryTicks));
        if (world.Tick % sweepEvery != 0)
            return;

        EscalateLawfulFeedingToNonBookingWitnesses(world, crimeSystem, feederSlot, feederId, feederCold, targetCold);
    }

    static bool IsLawfulFeedingTarget(CrimeSystem crimeSystem, CharacterCold feederCold, CharacterCold targetCold)
    {
        if (targetCold.Faction == feederCold.Faction)
            return false;

        if (IsCriminalOrBanditTarget(crimeSystem, targetCold))
            return false;

        // Mirror CrimeSystem.Assault: eating a faction already hostile to the feeder does not flag a crime.
        bool isWarEnemy = AggroSystem.IsEnemy(crimeSystem.Relations, targetCold.Faction, feederCold.Faction);
        return !isWarEnemy;
    }

    void EscalateLawfulFeedingToNonBookingWitnesses(
        World world,
        CrimeSystem crimeSystem,
        int feederSlot,
        CharacterId feederId,
        CharacterCold feederCold,
        CharacterCold targetCold)
    {
        var dialogueSystem = world.SystemOf<DialogueSystem>();
        if (dialogueSystem is null)
            return;

        var characters = world.Characters;
        var next = characters.Next;
        var feederPosition = next[feederSlot].Position;
        var relations = _data?.Relations ?? crimeSystem.Relations;
        float baseSight = world.SystemOf<AggroSystem>()?.Settings.SightRange ?? AggroSystem.OutdoorSight;

        int highWater = Math.Min(characters.HighWater, next.Length);
        for (int witnessSlot = 0; witnessSlot < highWater; witnessSlot++)
        {
            if (witnessSlot == feederSlot || !next[witnessSlot].Alive)
                continue;

            var witnessCold = characters.Cold(witnessSlot);
            if (!IsEligibleNonBookingWitness(world, crimeSystem, relations, witnessCold, feederCold, targetCold))
                continue;

            bool isAlreadyFlagged = dialogueSystem.Memory.HasShort(world, witnessCold.SquadId, feederId, MemoryTag.TempEnemy)
                && dialogueSystem.Memory.HasShort(world, witnessCold.SquadId, feederId, MemoryTag.Aggressor);
            if (isAlreadyFlagged)
                continue;

            bool isFriendlyToFeeder = IsWitnessFriendlyToFeeder(world, relations, dialogueSystem.Memory, witnessCold, feederId, feederCold);
            if (isFriendlyToFeeder && witnessCold.Faction != targetCold.Faction)
                continue;

            float range = MathF.Max(0f, AggroSystem.RangeOf(witnessCold, baseSight));
            bool canSeeFeeder = range > 0f
                && CanObserverSee(world, witnessSlot, feederSlot, next[witnessSlot].Position, feederPosition, range) > 0f;
            if (!canSeeFeeder)
                continue;

            if (isFriendlyToFeeder)
                dialogueSystem.Memory.ClearTempAlly(world, witnessCold.SquadId, feederId);

            dialogueSystem.Memory.Flag(world, witnessCold.SquadId, feederId, MemoryTag.TempEnemy);
            dialogueSystem.Memory.Flag(world, witnessCold.SquadId, feederId, MemoryTag.Aggressor);
            crimeSystem.Alarm(world, witnessSlot, feederSlot);
            RequestSquadReplan(world, witnessCold);
        }
    }

    static bool IsEligibleNonBookingWitness(
        World world,
        CrimeSystem crimeSystem,
        FactionRelations relations,
        [NotNullWhen(true)] CharacterCold? witnessCold,
        CharacterCold feederCold,
        CharacterCold targetCold)
    {
        if (witnessCold is not { IsPlayer: false, IsImprisoned: false, Medical.Incapacitated: false })
            return false;

        bool isCarriedOrAnimal = !witnessCold.CarriedBy.IsNone || SquadRegistry.IsAnimal(witnessCold);
        if (isCarriedOrAnimal)
            return false;

        bool isSameSideOrSquadless = witnessCold.SquadId < 0 || witnessCold.Faction == feederCold.Faction;
        if (isSameSideOrSquadless)
            return false;

        // Preserve vanilla arrest / fine / bounty flows for police-like witnesses of booking factions.
        bool isBookingPolice = crimeSystem.IsPoliceLike(world, witnessCold)
            && crimeSystem.Factions.Books(witnessCold.Faction);
        if (isBookingPolice)
            return false;

        bool caresAboutVictim = relations.Knows(witnessCold.Faction)
            && relations.Knows(targetCold.Faction)
            && !relations.IsHostile(witnessCold.Faction, targetCold.Faction);
        return caresAboutVictim;
    }

    static bool IsWitnessFriendlyToFeeder(
        World world,
        FactionRelations relations,
        SquadMemory memory,
        CharacterCold witnessCold,
        CharacterId feederId,
        CharacterCold feederCold)
    {
        bool isAlliedFaction = relations.Knows(witnessCold.Faction)
            && relations.Knows(feederCold.Faction)
            && relations.IsAlly(witnessCold.Faction, feederCold.Faction);
        bool isTempAlly = memory.HasShort(world, witnessCold.SquadId, feederId, MemoryTag.TempAlly);
        return isAlliedFaction || isTempAlly;
    }

    static void RequestSquadReplan(World world, CharacterCold witnessCold)
    {
        DecisionSystem.Request(witnessCold);
        if (witnessCold.Ai is { } witnessMind)
            witnessMind.Replan = true;

        if (world.Squads.Find(witnessCold.SquadId) is not { } squad)
            return;

        var characters = world.Characters;
        foreach (var memberId in squad.Members)
        {
            bool hasMemberSlot = characters.TryResolveNext(memberId, out int memberSlot);
            CharacterCold? memberCold = hasMemberSlot ? characters.Cold(memberSlot) : null;
            if (!hasMemberSlot || memberCold is not { Medical.Incapacitated: false })
                continue;

            DecisionSystem.Request(memberCold);
            if (memberCold.Ai is { } memberMind)
                memberMind.Replan = true;
        }
    }

    static bool IsCriminalOrBanditTarget(CrimeSystem crimeSystem, CharacterCold targetCold)
    {
        bool isLawless = crimeSystem.Relations.IsClan(targetCold.Faction)
            ? crimeSystem.Factions.NotReal(targetCold.Faction)
            : crimeSystem.Factions.Lawless(targetCold.Faction);
        if (isLawless)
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
        var relations = ResolveRelations(world);
        float baseSight = world.SystemOf<AggroSystem>()?.Settings.SightRange ?? AggroSystem.OutdoorSight;

        int highWater = Math.Min(characters.HighWater, next.Length);
        for (int observerSlot = 0; observerSlot < highWater; observerSlot++)
        {
            if (observerSlot == feederSlot || !next[observerSlot].Alive)
                continue;

            var observerCold = characters.Cold(observerSlot);
            if (observerCold is not { IsImprisoned: false, Medical.Incapacitated: false })
                continue;

            if (!observerCold.CarriedBy.IsNone)
                continue;

            if (PlayerFactionHelper.IsSamePlayerFaction(world, feederCold, observerCold))
                continue;

            if (relations is not null
                && relations.Knows(observerCold.Faction)
                && relations.Knows(feederCold.Faction)
                && relations.IsAlly(observerCold.Faction, feederCold.Faction))
            {
                continue;
            }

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

        if (assignment.ActiveBar is { } ownedBar && feederCold.ModTaskBar == ownedBar)
            feederCold.ModTaskBar = null;

        assignment.ActiveBar = null;
    }

    static readonly Action<World, CharacterId>? s_itemsGoneNote = ResolveItemsGoneNote();

    internal static bool IsItemsGoneNoteReady => s_itemsGoneNote is not null;

    static Action<World, CharacterId>? ResolveItemsGoneNote()
    {
        var type = typeof(World).Assembly.GetType("Meitou.Simulation.Trading.ItemsGone");
        var method = type?.GetMethod(
            "Note",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            types: [typeof(World), typeof(CharacterId)],
            modifiers: null);
        return method is null ? null : (Action<World, CharacterId>)Delegate.CreateDelegate(typeof(Action<World, CharacterId>), method);
    }

    static void RemoveExhaustedCorpse(World world, CharacterId targetId)
    {
        if (world.Characters.TryResolveNext(targetId, out int slot)
            && world.Characters.Cold(slot) is { } targetCold)
        {
            if (targetCold.IsImprisoned)
                world.Fixtures.Release(world, targetId);
            else if (targetCold.InSomething != HeldState.None)
                world.Fixtures.ReleaseHeld(world, targetId);
        }

        s_itemsGoneNote?.Invoke(world, targetId);
        world.Uniques.Left(targetId);
        world.Characters.Remove(targetId);
    }

    static bool IsUnseenIndoors(World world, int slot)
    {
        if (world.Sight.BuildingOf(slot) is not { } buildingKey)
            return false;

        bool hasAnyView = false;
        if (world.ShownInteriors is { } hostInteriors)
        {
            hasAnyView = true;
            if (hostInteriors.Contains(buildingKey))
                return false;
        }

        foreach (var seat in world.Players.Seats)
        {
            if (seat.Id <= 0 || seat.Away || seat.ShownInteriors is not { } seatInteriors)
                continue;

            hasAnyView = true;
            if (seatInteriors.Contains(buildingKey))
                return false;
        }

        return hasAnyView;
    }

    static float SanitizeNonNegative(float value) => float.IsFinite(value) && value >= 0f ? value : 0f;
}
