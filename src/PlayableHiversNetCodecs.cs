using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Network;
using Meitou.Simulation.Population;
using PlayableHivers.Compatibility;

namespace PlayableHivers;

/// <summary>
/// Server-authoritative UI and character-creation rules broadcast from the server simulation to replicas
/// via <see cref="WorldSnapshot.Extras"/> so MP clients always match the host's active Playable Hivers settings.
/// </summary>
public sealed class PlayableHiversServerRulesSnapshot
{
    internal const int HiveCount = 16;
    internal const int BirthKindCount = 5;
    internal const int CostTableLength = HiveCount * BirthKindCount;
    internal const byte ValidFlagsMask = 0x7F;

    readonly ushort[] _birthHungerCosts;

    internal PlayableHiversServerRulesSnapshot(
        byte flags,
        int birthCooldownHours,
        ushort consumeCorpsesHiveMask,
        ushort feedOnIncapacitatedHiveMask,
        ushort attackedOnSightHiveMask,
        ushort[] birthHungerCosts)
    {
        Flags = flags;
        BirthCooldownHours = birthCooldownHours;
        ConsumeCorpsesHiveMask = consumeCorpsesHiveMask;
        FeedOnIncapacitatedHiveMask = feedOnIncapacitatedHiveMask;
        AttackedOnSightHiveMask = attackedOnSightHiveMask;
        _birthHungerCosts = birthHungerCosts;
    }

    internal byte Flags { get; }
    public bool AllowQueenBirths => (Flags & (1 << 0)) != 0;
    public bool AllowQueenOffspring => (Flags & (1 << 1)) != 0;
    public bool AllowHivesExpandedPraetorianBirths => (Flags & (1 << 2)) != 0;
    public bool PlayableQueens => (Flags & (1 << 3)) != 0;
    public bool PlayableHivesExpandedPraetorians => (Flags & (1 << 4)) != 0;
    public bool NpcDeadhiveRecognizePlayerDeadhive => (Flags & (1 << 5)) != 0;
    public bool AllowDeadhiveRecruitment => (Flags & (1 << 6)) != 0;
    public int BirthCooldownHours { get; }
    public ushort ConsumeCorpsesHiveMask { get; }
    public ushort FeedOnIncapacitatedHiveMask { get; }
    public ushort AttackedOnSightHiveMask { get; }

    internal ReadOnlySpan<ushort> BirthHungerCostTable => _birthHungerCosts;

    /// <summary>Returns the live hunger cost (0–3 scale) for <paramref name="hive"/> and <paramref name="kind"/>.</summary>
    public float BirthHungerCost(HiveId hive, BirthKind kind)
    {
        int hiveIndex = (int)hive;
        int kindIndex = (int)kind;
        if ((uint)hiveIndex >= HiveCount || (uint)kindIndex >= BirthKindCount)
            return 0f;

        return _birthHungerCosts[hiveIndex * BirthKindCount + kindIndex] / 100f;
    }

    /// <summary>Returns whether <paramref name="hive"/> permits consuming corpses.</summary>
    public bool ConsumeCorpses(HiveId hive) => (ConsumeCorpsesHiveMask & (ushort)HiveLineageRegistry.MaskBit(hive)) != 0;

    /// <summary>Returns whether <paramref name="hive"/> permits feeding on incapacitated victims.</summary>
    public bool FeedOnIncapacitated(HiveId hive) => (FeedOnIncapacitatedHiveMask & (ushort)HiveLineageRegistry.MaskBit(hive)) != 0;

    /// <summary>Captures a new <see cref="PlayableHiversServerRulesSnapshot"/> from <paramref name="bridge"/>.</summary>
    internal static PlayableHiversServerRulesSnapshot FromSettings(SettingsBridge bridge)
    {
        byte flags = ComputeFlags(bridge);
        int cooldown = Math.Clamp(bridge.LiveBirthCooldownHours(), 0, 72);
        ushort consumeMask = ComputeConsumeCorpsesMask(bridge);
        ushort feedMask = ComputeFeedOnIncapacitatedMask(bridge);
        ushort attackedMask = (ushort)bridge.LiveAttackedOnSightHiveMask();
        var costs = new ushort[CostTableLength];
        for (int h = 0; h < HiveCount; h++)
        {
            var hive = (HiveId)h;
            for (int k = 0; k < BirthKindCount; k++)
            {
                costs[h * BirthKindCount + k] = (ushort)Math.Clamp(bridge.LiveBirthHungerCost(hive, (BirthKind)k), 0, 300);
            }
        }

        return new PlayableHiversServerRulesSnapshot(flags, cooldown, consumeMask, feedMask, attackedMask, costs);
    }

    /// <summary>
    /// Zero-allocation equality check against live <paramref name="bridge"/> settings so <see cref="HiverModifierSystem.Publish"/>
    /// returns the cached instance whenever nothing changed.
    /// </summary>
    internal bool Matches(SettingsBridge bridge)
    {
        if (Flags != ComputeFlags(bridge))
            return false;
        if (BirthCooldownHours != Math.Clamp(bridge.LiveBirthCooldownHours(), 0, 72))
            return false;
        if (ConsumeCorpsesHiveMask != ComputeConsumeCorpsesMask(bridge))
            return false;
        if (FeedOnIncapacitatedHiveMask != ComputeFeedOnIncapacitatedMask(bridge))
            return false;
        if (AttackedOnSightHiveMask != (ushort)bridge.LiveAttackedOnSightHiveMask())
            return false;

        for (int h = 0; h < HiveCount; h++)
        {
            var hive = (HiveId)h;
            for (int k = 0; k < BirthKindCount; k++)
            {
                int liveCost = Math.Clamp(bridge.LiveBirthHungerCost(hive, (BirthKind)k), 0, 300);
                if (_birthHungerCosts[h * BirthKindCount + k] != liveCost)
                    return false;
            }
        }

        return true;
    }

    static byte ComputeFlags(SettingsBridge bridge)
    {
        byte flags = 0;
        if (bridge.LiveAllowQueenBirths()) flags |= 1 << 0;
        if (bridge.LiveAllowQueenOffspring()) flags |= 1 << 1;
        if (bridge.LiveAllowHivesExpandedPraetorianBirths()) flags |= 1 << 2;
        if (bridge.LivePlayableQueens()) flags |= 1 << 3;
        if (bridge.LivePlayableHivesExpandedPraetorians()) flags |= 1 << 4;
        if (bridge.LiveNpcDeadhiveRecognizePlayerDeadhive()) flags |= 1 << 5;
        if (bridge.LiveAllowDeadhiveRecruitment()) flags |= 1 << 6;
        return flags;
    }

    static ushort ComputeConsumeCorpsesMask(SettingsBridge bridge)
    {
        ushort mask = 0;
        foreach (var hive in HiveLineageRegistry.AllHives)
        {
            if (bridge.LiveConsumeCorpses(hive))
                mask |= (ushort)HiveLineageRegistry.MaskBit(hive);
        }

        return mask;
    }

    static ushort ComputeFeedOnIncapacitatedMask(SettingsBridge bridge)
    {
        ushort mask = 0;
        foreach (var hive in HiveLineageRegistry.AllHives)
        {
            if (bridge.LiveFeedOnIncapacitated(hive))
                mask |= (ushort)HiveLineageRegistry.MaskBit(hive);
        }

        return mask;
    }
}

/// <summary>
/// Binary wire codecs and server admission predicates for Playable Hivers' Meitou API v9 networked commands
/// and snapshot extras.
/// </summary>
static class PlayableHiversNetCodecs
{
    internal const float MaxNetworkKnockOutSeconds = 3600f;
    internal const int MaxNetworkProvocations = 4096;

    internal static void Register(ModContext context)
    {
        context.RegisterCommand("queen-birth", new QueenBirthCommandCodec(), AllowsQueenBirth);
        context.RegisterCommand("newborn-ko", new NewbornKnockOutCommandCodec(), AllowsNewbornKnockOut);
        context.RegisterCommand("fogmen-feed", new FogmenFeedCommandCodec(), AllowsFogmenFeed);

        context.RegisterSnapshotExtra("birth-state", new BirthCooldownSnapshotCodec());
        context.RegisterSnapshotExtra("feed-blood", new FeedBloodSnapshotCodec());
        context.RegisterSnapshotExtra("same-hive-provocations", new SameHiveProvocationSnapshotCodec());
        context.RegisterSnapshotExtra("server-rules", new ServerRulesSnapshotCodec());
    }

    internal static void RegisterCommands(Action<ModCommandType> add)
    {
        add(ModCommandType.Of(PlayableHiversMod.ModId, "queen-birth", new QueenBirthCommandCodec(), AllowsQueenBirth));
        add(ModCommandType.Of(PlayableHiversMod.ModId, "newborn-ko", new NewbornKnockOutCommandCodec(), AllowsNewbornKnockOut));
        add(ModCommandType.Of(PlayableHiversMod.ModId, "fogmen-feed", new FogmenFeedCommandCodec(), AllowsFogmenFeed));
    }

    internal static void RegisterSnapshotExtras(Action<ModExtraType> add)
    {
        add(ModExtraType.Of(PlayableHiversMod.ModId, "birth-state", new BirthCooldownSnapshotCodec()));
        add(ModExtraType.Of(PlayableHiversMod.ModId, "feed-blood", new FeedBloodSnapshotCodec()));
        add(ModExtraType.Of(PlayableHiversMod.ModId, "same-hive-provocations", new SameHiveProvocationSnapshotCodec()));
        add(ModExtraType.Of(PlayableHiversMod.ModId, "server-rules", new ServerRulesSnapshotCodec()));
    }

    static bool AllowsQueenBirth(World world, QueenBirthCommand cmd)
    {
        if (!Enum.IsDefined(cmd.Kind))
            return false;

        if (!PlayerFactionHelper.TryResolveCurrent(world.Characters, cmd.Queen, out int slot))
            return false;

        var cold = world.Characters.Cold(slot);
        if (cold is not { IsPlayer: true, Departed: false, Medical.Dead: false, Race: { } race }
            || !PlayerFactionHelper.IsCommandFromOwner(world, cmd, cold))
        {
            return false;
        }

        var queenFaction = PlayerFactionHelper.ResolveHumanFaction(world, cold);
        if (PlayerFactionHelper.IsHeldInCreation(world, cmd.Queen, queenFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, queenFaction))
        {
            return false;
        }

        return QueenProfile.Of(race.StringId, world.SystemOf<PopulationSystem>()?.Data.Db) is not null;
    }

    static bool AllowsNewbornKnockOut(World world, NewbornKnockOutCommand cmd)
    {
        if (!float.IsFinite(cmd.Seconds) || cmd.Seconds < 0f || cmd.Seconds > MaxNetworkKnockOutSeconds)
            return false;

        if (!PlayerFactionHelper.TryResolveCurrent(world.Characters, cmd.Newborn, out int slot))
            return false;

        var cold = world.Characters.Cold(slot);
        if (cold is not { IsPlayer: true, Departed: false, Medical.Dead: false }
            || !PlayerFactionHelper.IsCommandFromOwner(world, cmd, cold))
        {
            return false;
        }

        var faction = PlayerFactionHelper.ResolveHumanFaction(world, cold);
        if (PlayerFactionHelper.IsHeldInCreation(world, cmd.Newborn, faction)
            || PlayerFactionHelper.IsOfflineFrozen(world, faction))
        {
            return false;
        }

        return world.SystemOf<BirthSystem>()?.IsPendingPostEditorKnockOut(cmd.Newborn, cmd.Seat) == true;
    }

    static bool AllowsFogmenFeed(World world, FogmenFeedCommand cmd)
    {
        if (cmd.Feeder == cmd.Target)
            return false;

        if (!PlayerFactionHelper.TryResolveCurrent(world.Characters, cmd.Feeder, out int feederSlot))
            return false;

        var feederCold = world.Characters.Cold(feederSlot);
        var feederFaction = PlayerFactionHelper.ResolveHumanFaction(world, feederCold);
        if (feederCold is not { IsPlayer: true, Departed: false, Medical.Dead: false, Race: { } feederRace }
            || (feederRace.IsRobot && feederRace.HungerRate <= 0f)
            || PlayerFactionHelper.IsHeldInCreation(world, cmd.Feeder, feederFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, feederFaction)
            || !PlayerFactionHelper.IsCommandFromOwner(world, cmd, feederCold))
        {
            return false;
        }

        var db = world.SystemOf<PopulationSystem>()?.Data.Db;
        bool isPlayableHive = db is not null
            ? HiveLineageRegistry.ForDatabase(db).TryGetPlayableHive(feederRace.StringId, out _)
                || FogmenRaces.IsPlayableFogman(feederRace.StringId)
            : HiveLineageRegistry.TryGetPlayableHive(feederRace.StringId, out _);
        if (!isPlayableHive)
            return false;

        if (!PlayerFactionHelper.TryResolveCurrent(world.Characters, cmd.Target, out int targetSlot))
            return false;

        var targetCold = world.Characters.Cold(targetSlot);
        var targetFaction = PlayerFactionHelper.ResolveHumanFaction(world, targetCold);
        if (targetCold is not { Departed: false, Race: { IsRobot: false }, Medical: { } targetMedical }
            || PlayerFactionHelper.IsHeldInCreation(world, cmd.Target, targetFaction)
            || PlayerFactionHelper.IsOfflineFrozen(world, targetFaction))
        {
            return false;
        }

        return targetMedical.Dead || !PlayerFactionHelper.IsSamePlayerFaction(world, feederCold, targetCold);
    }

    static void EnsureEndOfStream(BinaryReader reader)
    {
        if (reader.BaseStream.Position != reader.BaseStream.Length)
            throw new InvalidDataException("Unexpected trailing bytes in Playable Hivers network payload.");
    }

    static CharacterId ReadCharacterId(BinaryReader reader)
    {
        int slot = reader.ReadInt32();
        int generation = reader.ReadInt32();
        if (slot < 0 || generation < 0)
            throw new InvalidDataException("Invalid CharacterId in Playable Hivers network payload.");

        return new CharacterId(slot, generation);
    }

    static void WriteCharacterId(BinaryWriter writer, CharacterId id)
    {
        writer.Write(id.Slot);
        writer.Write(id.Generation);
    }

    sealed class QueenBirthCommandCodec : ICommandCodec<QueenBirthCommand>
    {
        public void Write(BinaryWriter writer, QueenBirthCommand command)
        {
            WriteCharacterId(writer, command.Queen);
            writer.Write((byte)command.Kind);
        }

        public QueenBirthCommand Read(BinaryReader reader, long tick)
        {
            var queen = ReadCharacterId(reader);
            byte rawKind = reader.ReadByte();
            EnsureEndOfStream(reader);

            var kind = (BirthKind)rawKind;
            if (!Enum.IsDefined(kind))
                throw new InvalidDataException("Invalid BirthKind in QueenBirthCommand payload.");

            return new QueenBirthCommand(queen, kind) { Tick = tick };
        }
    }

    sealed class NewbornKnockOutCommandCodec : ICommandCodec<NewbornKnockOutCommand>
    {
        public void Write(BinaryWriter writer, NewbornKnockOutCommand command)
        {
            WriteCharacterId(writer, command.Newborn);
            writer.Write(command.Seconds);
        }

        public NewbornKnockOutCommand Read(BinaryReader reader, long tick)
        {
            var newborn = ReadCharacterId(reader);
            float seconds = reader.ReadSingle();
            EnsureEndOfStream(reader);

            if (!float.IsFinite(seconds) || seconds < 0f || seconds > MaxNetworkKnockOutSeconds)
                throw new InvalidDataException("Invalid Seconds in NewbornKnockOutCommand payload.");

            return new NewbornKnockOutCommand(newborn, seconds) { Tick = tick };
        }
    }

    sealed class FogmenFeedCommandCodec : ICommandCodec<FogmenFeedCommand>
    {
        public void Write(BinaryWriter writer, FogmenFeedCommand command)
        {
            WriteCharacterId(writer, command.Feeder);
            WriteCharacterId(writer, command.Target);
        }

        public FogmenFeedCommand Read(BinaryReader reader, long tick)
        {
            var feeder = ReadCharacterId(reader);
            var target = ReadCharacterId(reader);
            EnsureEndOfStream(reader);

            if (feeder == target)
                throw new InvalidDataException("Feeder and Target cannot be identical in FogmenFeedCommand.");

            return new FogmenFeedCommand(feeder, target) { Tick = tick };
        }
    }

    sealed class BirthCooldownSnapshotCodec : ISnapshotExtraCodec<BirthCooldownSnapshot>
    {
        public void Write(BinaryWriter writer, BirthCooldownSnapshot extra)
        {
            writer.Write(extra.CurrentGameHours);

            var cooldownEntries = extra.LastBirthGameHoursByCharacter
                .OrderBy(kv => kv.Key.Slot)
                .ThenBy(kv => kv.Key.Generation)
                .Take(BirthSystem.MaxSavedCooldowns)
                .ToList();
            writer.Write(cooldownEntries.Count);
            foreach (var (queenId, lastBirthHours) in cooldownEntries)
            {
                WriteCharacterId(writer, queenId);
                writer.Write(lastBirthHours);
            }

            var handoffs = extra.EditorHandoffs
                .OrderBy(h => h.RequestId)
                .Take(BirthSystem.MaxPendingEditorHandoffs)
                .ToList();
            writer.Write(handoffs.Count);
            foreach (var handoff in handoffs)
            {
                writer.Write(handoff.RequestId);
                writer.Write(handoff.TargetSeatId);
                WriteCharacterId(writer, handoff.Newborn);
                writer.Write(handoff.KnockOutSeconds);
            }
        }

        public BirthCooldownSnapshot Read(BinaryReader reader)
        {
            double currentGameHours = reader.ReadDouble();
            if (!double.IsFinite(currentGameHours) || currentGameHours < 0d)
                throw new InvalidDataException("Invalid CurrentGameHours in BirthCooldownSnapshot.");

            int cooldownCount = reader.ReadInt32();
            if (cooldownCount < 0 || cooldownCount > BirthSystem.MaxSavedCooldowns)
                throw new InvalidDataException("Invalid cooldown count in BirthCooldownSnapshot.");

            var cooldowns = new Dictionary<CharacterId, double>(cooldownCount);
            for (int i = 0; i < cooldownCount; i++)
            {
                var queenId = ReadCharacterId(reader);
                double lastBirthHours = reader.ReadDouble();
                if (!double.IsFinite(lastBirthHours) || lastBirthHours < 0d || !cooldowns.TryAdd(queenId, lastBirthHours))
                    throw new InvalidDataException("Invalid or duplicate cooldown entry in BirthCooldownSnapshot.");
            }

            int handoffCount = reader.ReadInt32();
            if (handoffCount < 0 || handoffCount > BirthSystem.MaxPendingEditorHandoffs)
                throw new InvalidDataException("Invalid handoff count in BirthCooldownSnapshot.");

            var handoffs = new List<BirthEditorHandoff>(handoffCount);
            var seenRequestIds = new HashSet<long>(handoffCount);
            for (int i = 0; i < handoffCount; i++)
            {
                long requestId = reader.ReadInt64();
                int targetSeatId = reader.ReadInt32();
                var newborn = ReadCharacterId(reader);
                float knockOutSeconds = reader.ReadSingle();
                if (requestId <= 0
                    || targetSeatId < 0
                    || !float.IsFinite(knockOutSeconds)
                    || knockOutSeconds < 0f
                    || knockOutSeconds > MaxNetworkKnockOutSeconds
                    || !seenRequestIds.Add(requestId))
                {
                    throw new InvalidDataException("Invalid or duplicate handoff entry in BirthCooldownSnapshot.");
                }

                handoffs.Add(new BirthEditorHandoff(requestId, targetSeatId, newborn, knockOutSeconds));
            }

            EnsureEndOfStream(reader);
            return new BirthCooldownSnapshot(currentGameHours, cooldowns, handoffs);
        }
    }

    sealed class FeedBloodSnapshotCodec : ISnapshotExtraCodec<FeedBloodSnapshot>
    {
        public void Write(BinaryWriter writer, FeedBloodSnapshot extra)
        {
            var entries = extra.Entries
                .OrderBy(kv => kv.Key.Slot)
                .ThenBy(kv => kv.Key.Generation)
                .Take(FogmenFeedBloodTracker.MaxSavedSpatters)
                .ToList();
            writer.Write(entries.Count);
            foreach (var (characterId, spatter) in entries)
            {
                WriteCharacterId(writer, characterId);
                writer.Write(spatter.BloodAmounts);
                writer.Write(spatter.Colour.X);
                writer.Write(spatter.Colour.Y);
                writer.Write(spatter.Colour.Z);
                writer.Write(spatter.Intensity);
            }
        }

        public FeedBloodSnapshot Read(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > FogmenFeedBloodTracker.MaxSavedSpatters)
                throw new InvalidDataException("Invalid count in FeedBloodSnapshot.");

            var entries = new Dictionary<CharacterId, ActiveFeedSpatter>(count);
            for (int i = 0; i < count; i++)
            {
                var id = ReadCharacterId(reader);
                ulong bloodAmounts = reader.ReadUInt64();
                float r = reader.ReadSingle();
                float g = reader.ReadSingle();
                float b = reader.ReadSingle();
                float intensity = reader.ReadSingle();
                if (!IsUnitFloat(r) || !IsUnitFloat(g) || !IsUnitFloat(b) || !IsUnitFloat(intensity))
                    throw new InvalidDataException("Invalid spatter colour/intensity in FeedBloodSnapshot.");

                if (!entries.TryAdd(id, new ActiveFeedSpatter(bloodAmounts, new Vector3(r, g, b), intensity)))
                    throw new InvalidDataException("Duplicate character entry in FeedBloodSnapshot.");
            }

            EnsureEndOfStream(reader);
            return new FeedBloodSnapshot(entries);
        }

        static bool IsUnitFloat(float value) => float.IsFinite(value) && value >= 0f && value <= 1f;
    }

    sealed class SameHiveProvocationSnapshotCodec : ISnapshotExtraCodec<SameHiveProvocationSnapshot>
    {
        public void Write(BinaryWriter writer, SameHiveProvocationSnapshot extra)
        {
            var pairs = extra.Pairs
                .OrderBy(p => p.Npc.Slot)
                .ThenBy(p => p.Npc.Generation)
                .ThenBy(p => p.Player.Slot)
                .ThenBy(p => p.Player.Generation)
                .Take(MaxNetworkProvocations)
                .ToList();
            writer.Write(pairs.Count);
            foreach (var (npc, player) in pairs)
            {
                WriteCharacterId(writer, npc);
                WriteCharacterId(writer, player);
            }
        }

        public SameHiveProvocationSnapshot Read(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > MaxNetworkProvocations)
                throw new InvalidDataException("Invalid count in SameHiveProvocationSnapshot.");

            var pairs = new HashSet<(CharacterId Npc, CharacterId Player)>(count);
            for (int i = 0; i < count; i++)
            {
                var npc = ReadCharacterId(reader);
                var player = ReadCharacterId(reader);
                if (!pairs.Add((npc, player)))
                    throw new InvalidDataException("Duplicate pair in SameHiveProvocationSnapshot.");
            }

            EnsureEndOfStream(reader);
            return new SameHiveProvocationSnapshot(pairs);
        }
    }

    sealed class ServerRulesSnapshotCodec : ISnapshotExtraCodec<PlayableHiversServerRulesSnapshot>
    {
        public void Write(BinaryWriter writer, PlayableHiversServerRulesSnapshot extra)
        {
            writer.Write(extra.Flags);
            writer.Write(extra.BirthCooldownHours);
            writer.Write(extra.ConsumeCorpsesHiveMask);
            writer.Write(extra.FeedOnIncapacitatedHiveMask);
            writer.Write(extra.AttackedOnSightHiveMask);
            foreach (ushort cost in extra.BirthHungerCostTable)
                writer.Write(cost);
        }

        public PlayableHiversServerRulesSnapshot Read(BinaryReader reader)
        {
            byte flags = reader.ReadByte();
            if ((flags & ~PlayableHiversServerRulesSnapshot.ValidFlagsMask) != 0)
                throw new InvalidDataException("Undefined flag bits in PlayableHiversServerRulesSnapshot.");

            int cooldownHours = reader.ReadInt32();
            if (cooldownHours < 0 || cooldownHours > 72)
                throw new InvalidDataException("Invalid BirthCooldownHours in PlayableHiversServerRulesSnapshot.");

            ushort consumeMask = reader.ReadUInt16();
            ushort feedMask = reader.ReadUInt16();
            ushort attackedMask = reader.ReadUInt16();

            var costs = new ushort[PlayableHiversServerRulesSnapshot.CostTableLength];
            for (int i = 0; i < costs.Length; i++)
            {
                ushort cost = reader.ReadUInt16();
                if (cost > 300)
                    throw new InvalidDataException("Invalid hunger cost in PlayableHiversServerRulesSnapshot.");
                costs[i] = cost;
            }

            EnsureEndOfStream(reader);
            return new PlayableHiversServerRulesSnapshot(flags, cooldownHours, consumeMask, feedMask, attackedMask, costs);
        }
    }
}
