using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;

namespace PlayableHivers;

/// <summary>
/// Render-ready feeding bloodspatter snapshot for a single character: packed 8-part blood shader amounts
/// (<see cref="CharacterSnapshot.BloodAmounts"/> layout) and dried victim blood colour in linear 0–1 RGB.
/// </summary>
internal readonly record struct ActiveFeedSpatter(ulong BloodAmounts, Vector3 Colour, float Intensity);

/// <summary>
/// Immutable per-tick snapshot extra published via <see cref="ISnapshotSource"/> carrying render-ready
/// feeding bloodspatter entries from <see cref="FogmenFeedSystem"/> to <see cref="FogmenFeedBloodRuntime"/>
/// on the host/render thread without locks or shared mutable trackers.
/// </summary>
public sealed class FeedBloodSnapshot
{
    readonly IReadOnlyDictionary<CharacterId, ActiveFeedSpatter> _byCharacter;

    internal FeedBloodSnapshot(IReadOnlyDictionary<CharacterId, ActiveFeedSpatter> byCharacter) =>
        _byCharacter = byCharacter;

    internal IReadOnlyDictionary<CharacterId, ActiveFeedSpatter> Entries => _byCharacter;

    /// <summary>Looks up active feeding bloodspatter for <paramref name="characterId"/>.</summary>
    internal bool TryGet(CharacterId characterId, out ActiveFeedSpatter spatter) =>
        _byCharacter.TryGetValue(characterId, out spatter);
}

/// <summary>
/// Display-only per-Fogman feeding bloodspatter tracker. Accumulates victim-coloured blood across the feeder's
/// head, chest, stomach, and arms as flesh is consumed, dries over game time, fades gradually, and washes off
/// faster in rain or water without mutating <see cref="Meitou.Simulation.Bodies.MedicalState"/> or simulation hashes.
/// </summary>
internal sealed class FogmenFeedBloodTracker
{
    internal const int MaxSavedSpatters = 512;

    /// <summary>Flesh HP consumed to reach full feeding spatter intensity (about 5–6 s at 1.0× speed).</summary>
    internal const float FullSpatterFleshHp = 80f;

    /// <summary>Game seconds for fresh wet spatter to dry and darken (mirrors Meitou <c>GearBlood.DrySeconds</c>).</summary>
    internal const float DrySeconds = 180f;

    /// <summary>Game seconds for dry feeding spatter to fade naturally (mirrors Meitou <c>GearBlood.StainFadeSeconds</c>).</summary>
    internal const float FadeSeconds = 1800f;

    /// <summary>Game seconds of full rain or acid rain required to wash feeding spatter clean.</summary>
    internal const float RainWashSeconds = 120f;

    /// <summary>Game seconds wading or swimming in water required to wash feeding spatter clean.</summary>
    internal const float WaterWashSeconds = 12f;

    /// <summary>Minimum spatter intensity kept before clearing the entry and restoring native race blood colour.</summary>
    internal const float ClearThreshold = 0.004f;

    /// <summary>Intensity below which body blood colour blends smoothly back toward the Fogman's own race colour.</summary>
    internal const float NativeBlendThreshold = 0.25f;

    // Body part weights in MedicalOrder: 0 Head, 1 Chest, 2 Stomach, 3 Left Arm, 4 Right Arm (legs untouched).
    const float HeadWeight = 1.0f;
    const float ChestWeight = 0.55f;
    const float StomachWeight = 0.25f;
    const float ArmWeight = 0.85f;

    static readonly Vector3 DryDarkenFactor = new(0.45f, 0.36f, 0.32f);

    sealed class SpatterEntry
    {
        public float Intensity { get; set; }
        public float Wetness { get; set; }
        public Vector3 FreshColour { get; set; }
    }

    readonly Dictionary<LastingId, SpatterEntry> _byFeeder = [];
    readonly Dictionary<CharacterId, ActiveFeedSpatter> _activeByCharacter = [];
    readonly List<LastingId> _removalBuffer = [];
    FeedBloodSnapshot? _cachedSnapshot;

    /// <summary>Number of tracked Fogmen currently carrying feeding bloodspatter.</summary>
    internal int Count => _byFeeder.Count;

    /// <summary>
    /// Converts a 24-bit <c>0xRRGGBB</c> race <c>blood colour</c> into 0–1 RGB channels.
    /// </summary>
    internal static Vector3 RgbFromHex(uint bloodHex) => new(
        ((bloodHex >> 16) & 0xFFu) / 255f,
        ((bloodHex >> 8) & 0xFFu) / 255f,
        (bloodHex & 0xFFu) / 255f);

    /// <summary>
    /// Darkens and browns fresh blood as <paramref name="wetness"/> drops from 1 to 0, quantized to 8-bit steps
    /// so GPU material records only re-upload when a visible channel changes.
    /// </summary>
    internal static Vector3 ApplyDryTint(Vector3 freshColour, float wetness)
    {
        float clampedWet = Math.Clamp(wetness, 0f, 1f);
        var tinted = freshColour * Vector3.Lerp(DryDarkenFactor, Vector3.One, clampedWet);
        return QuantizeRgb(tinted);
    }

    /// <summary>
    /// Blends <paramref name="spatterColour"/> back toward <paramref name="nativeColour"/> once spatter
    /// intensity drops below <see cref="NativeBlendThreshold"/> so injured Fogmen never pop in colour on clear.
    /// </summary>
    internal static Vector3 BlendWithNativeColour(Vector3 spatterColour, Vector3 nativeColour, float intensity)
    {
        if (intensity >= NativeBlendThreshold)
            return spatterColour;

        float weight = Math.Clamp(intensity / NativeBlendThreshold, 0f, 1f);
        return QuantizeRgb(Vector3.Lerp(nativeColour, spatterColour, weight));
    }

    /// <summary>
    /// Packs feeding spatter intensity (0–1) into the 8-byte <see cref="CharacterSnapshot.BloodAmounts"/> format:
    /// Head (byte 0), Chest (byte 1), Stomach (byte 2), Left Arm (byte 3), Right Arm (byte 4).
    /// </summary>
    internal static ulong PackSpatterAmounts(float intensity)
    {
        float clamped = Math.Clamp(intensity, 0f, 1f);
        if (clamped <= 0f)
            return 0UL;

        ulong head = ToByte(clamped * HeadWeight);
        ulong chest = ToByte(clamped * ChestWeight);
        ulong stomach = ToByte(clamped * StomachWeight);
        ulong arm = ToByte(clamped * ArmWeight);
        return head | (chest << 8) | (stomach << 16) | (arm << 24) | (arm << 32);
    }

    /// <summary>
    /// Merges two packed 8-byte <see cref="CharacterSnapshot.BloodAmounts"/> values by taking the maximum per body part.
    /// </summary>
    internal static ulong MergeBloodAmounts(ulong existing, ulong spatter)
    {
        if (spatter == 0UL)
            return existing;

        if (existing == 0UL)
            return spatter;

        ulong merged = 0UL;
        for (int partIndex = 0; partIndex < 8; partIndex++)
        {
            int shift = partIndex * 8;
            ulong existingByte = (existing >> shift) & 0xFFUL;
            ulong spatterByte = (spatter >> shift) & 0xFFUL;
            merged |= Math.Max(existingByte, spatterByte) << shift;
        }

        return merged;
    }

    /// <summary>
    /// Records consumed victim flesh on <paramref name="feederLastingId"/>, ramping spatter intensity scaled by
    /// <paramref name="buildupRate"/>, resetting wetness, and blending in the victim's blood colour proportionally.
    /// </summary>
    internal void RecordBite(LastingId feederLastingId, float fleshRemoved, uint victimBloodHex, float buildupRate = 1.0f)
    {
        if (!float.IsFinite(fleshRemoved) || fleshRemoved <= 0f)
            return;

        float effectiveRate = float.IsFinite(buildupRate) && buildupRate > 0f ? buildupRate : 1f;
        float gain = Math.Clamp(fleshRemoved / FullSpatterFleshHp * effectiveRate, 0f, 1f);
        var fresh = RgbFromHex(victimBloodHex);

        if (!_byFeeder.TryGetValue(feederLastingId, out var entry))
        {
            _byFeeder[feederLastingId] = new SpatterEntry
            {
                Intensity = gain,
                Wetness = 1f,
                FreshColour = fresh,
            };
            return;
        }

        float totalWeight = entry.Intensity + gain;
        entry.FreshColour = totalWeight <= 1e-4f
            ? fresh
            : Vector3.Lerp(entry.FreshColour, fresh, gain / totalWeight);
        entry.Intensity = MathF.Min(1f, entry.Intensity + gain);
        entry.Wetness = 1f;
    }

    /// <summary>
    /// Advances drying, natural fading, and rain/water wash-off (scaled by <paramref name="decayRate"/>) for all
    /// tracked Fogmen and refreshes the per-character spatter map published via <see cref="BuildSnapshot"/>.
    /// </summary>
    internal void Tick(World world, IReadOnlySet<LastingId>? activelyFeeding, float decayRate = 1.0f)
    {
        if (_byFeeder.Count == 0)
        {
            if (_activeByCharacter.Count > 0)
                _activeByCharacter.Clear();
            return;
        }

        float dt = MathF.Max(0f, world.TickSeconds);
        float effectiveDecayRate = float.IsFinite(decayRate) && decayRate > 0f ? decayRate : 1f;
        var characters = world.Characters;
        _removalBuffer.Clear();
        _activeByCharacter.Clear();

        bool canPruneDespawned = characters.Phase != TablePhase.Outside;
        foreach (var (feederLastingId, entry) in _byFeeder)
        {
            var feederId = world.LastingIds.Find(feederLastingId);
            if (feederId.IsNone)
            {
                if (canPruneDespawned && !PlayerFactionHelper.IsHeldInTable(characters, feederLastingId))
                    _removalBuffer.Add(feederLastingId);
                continue;
            }

            bool hasFeederSlot = characters.TryResolveNext(feederId, out int feederSlot);
            CharacterCold? feederCold = hasFeederSlot ? characters.Cold(feederSlot) : null;
            if (!hasFeederSlot || feederCold is null)
                continue;

            bool isActivelyFeeding = activelyFeeding is not null && activelyFeeding.Contains(feederLastingId);
            if (dt > 0f && !isActivelyFeeding)
            {
                float rainStrength = ComputeRainStrength(world, feederSlot, feederCold);
                StepEntry(entry, feederCold, rainStrength, dt * effectiveDecayRate);
            }

            if (!isActivelyFeeding && entry.Intensity < ClearThreshold)
            {
                _removalBuffer.Add(feederLastingId);
                continue;
            }

            var colour = ApplyDryTint(entry.FreshColour, entry.Wetness);
            ulong packedAmounts = PackSpatterAmounts(entry.Intensity);
            if (packedAmounts != 0UL)
                _activeByCharacter[feederId] = new ActiveFeedSpatter(packedAmounts, colour, entry.Intensity);
        }

        foreach (var expiredId in _removalBuffer)
            _byFeeder.Remove(expiredId);

        if (_activeByCharacter.Count == 0)
            _cachedSnapshot = null;
    }

    internal void Remove(LastingId lastingId, CharacterId characterId)
    {
        bool removed = (!lastingId.IsNone && _byFeeder.Remove(lastingId))
            | (!characterId.IsNone && _activeByCharacter.Remove(characterId));
        if (removed)
            _cachedSnapshot = null;
    }

    /// <summary>
    /// Simulation-thread lookup of active feeding bloodspatter for <paramref name="characterId"/> (for tests).
    /// </summary>
    internal bool TryGetActive(CharacterId characterId, out ActiveFeedSpatter spatter) =>
        _activeByCharacter.TryGetValue(characterId, out spatter);

    /// <summary>Builds an immutable <see cref="FeedBloodSnapshot"/> for <see cref="ISnapshotSource.Publish"/>.</summary>
    internal FeedBloodSnapshot? BuildSnapshot()
    {
        if (_activeByCharacter.Count == 0)
        {
            _cachedSnapshot = null;
            return null;
        }

        if (_cachedSnapshot is not null && MatchesSnapshot(_cachedSnapshot))
            return _cachedSnapshot;

        var quantized = new Dictionary<CharacterId, ActiveFeedSpatter>(_activeByCharacter.Count);
        foreach (var (id, spatter) in _activeByCharacter)
        {
            float quantizedIntensity = QuantizeUnit(spatter.Intensity);
            quantized[id] = spatter with { Intensity = quantizedIntensity };
        }

        _cachedSnapshot = new FeedBloodSnapshot(quantized);
        return _cachedSnapshot;
    }

    bool MatchesSnapshot(FeedBloodSnapshot snapshot)
    {
        if (snapshot.Entries.Count != _activeByCharacter.Count)
            return false;

        foreach (var (id, spatter) in _activeByCharacter)
        {
            if (!snapshot.Entries.TryGetValue(id, out var existing)
                || existing.BloodAmounts != spatter.BloodAmounts
                || existing.Colour != spatter.Colour
                || existing.Intensity != QuantizeUnit(spatter.Intensity))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Clears all tracked and published bloodspatter state.</summary>
    internal void Clear()
    {
        _byFeeder.Clear();
        _activeByCharacter.Clear();
        _cachedSnapshot = null;
    }

    /// <summary>Writes persisted display-only spatter state in deterministic <see cref="LastingId"/> order, capped at <see cref="MaxSavedSpatters"/>.</summary>
    internal void Write(BinaryWriter writer)
    {
        var keys = _byFeeder.Count <= MaxSavedSpatters
            ? _byFeeder.Keys.OrderBy(id => id.Value).ToList()
            : _byFeeder
                .OrderByDescending(kv => kv.Value.Intensity)
                .ThenBy(kv => kv.Key.Value)
                .Take(MaxSavedSpatters)
                .Select(kv => kv.Key)
                .OrderBy(id => id.Value)
                .ToList();

        writer.Write(keys.Count);
        foreach (var feederLastingId in keys)
        {
            var entry = _byFeeder[feederLastingId];
            writer.Write(feederLastingId.Value);
            writer.Write(entry.Intensity);
            writer.Write(entry.Wetness);
            writer.Write(entry.FreshColour.X);
            writer.Write(entry.FreshColour.Y);
            writer.Write(entry.FreshColour.Z);
        }
    }

    /// <summary>Reads persisted spatter state, rejecting corrupt counts or non-finite values safely.</summary>
    internal void Read(BinaryReader reader)
    {
        Clear();
        if (reader.BaseStream.Length - reader.BaseStream.Position < sizeof(int))
            return;

        int count = reader.ReadInt32();
        if (count < 0 || count > MaxSavedSpatters)
            return;

        const int BytesPerEntry = sizeof(ulong) + sizeof(float) * 5;
        if (reader.BaseStream.Length - reader.BaseStream.Position < (long)count * BytesPerEntry)
            return;

        for (int index = 0; index < count; index++)
        {
            ulong feederIdValue = reader.ReadUInt64();
            float intensity = SanitizeUnit(reader.ReadSingle());
            float wetness = SanitizeUnit(reader.ReadSingle());
            float red = SanitizeUnit(reader.ReadSingle());
            float green = SanitizeUnit(reader.ReadSingle());
            float blue = SanitizeUnit(reader.ReadSingle());

            if (feederIdValue == 0 || intensity < ClearThreshold)
                continue;

            _byFeeder[new LastingId(feederIdValue)] = new SpatterEntry
            {
                Intensity = intensity,
                Wetness = wetness,
                FreshColour = new Vector3(red, green, blue),
            };
        }
    }

    /// <summary>
    /// Computes exposed rain wash strength (0–1) for <paramref name="feederSlot"/>. Reads <see cref="World.Weather"/>
    /// directly so acid rain washes off acid-immune Fogmen and wet rain weathers without a combat affect type still
    /// count, while keeping characters indoors sheltered.
    /// </summary>
    static float ComputeRainStrength(World world, int feederSlot, CharacterCold feederCold)
    {
        if (world.Sight.Inside(feederSlot))
            return 0f;

        float rainStrength = 0f;
        if (world.Weather is { } weatherSource)
        {
            var feederPosition = world.Characters.Next[feederSlot].Position;
            if (weatherSource.At(feederPosition.X, feederPosition.Z) is { } weatherHere)
            {
                if (float.IsFinite(weatherHere.Wetness) && weatherHere.Wetness > 0f)
                    rainStrength = MathF.Max(rainStrength, Math.Clamp(weatherHere.Wetness, 0f, 1f));

                bool isRainOrAcid = weatherHere.Affect is WeatherAffecting.Rain or WeatherAffecting.Acid;
                if (isRainOrAcid && float.IsFinite(weatherHere.Strength) && weatherHere.Strength > 0f)
                    rainStrength = MathF.Max(rainStrength, Math.Clamp(weatherHere.Strength, 0f, 1f));
            }
        }

        bool hasColdRain = feederCold.Weather is WeatherAffecting.Rain or WeatherAffecting.Acid
            && float.IsFinite(feederCold.WeatherStrength)
            && feederCold.WeatherStrength > 0f;
        if (hasColdRain)
            rainStrength = MathF.Max(rainStrength, Math.Clamp(feederCold.WeatherStrength, 0f, 1f));

        return rainStrength;
    }

    static void StepEntry(SpatterEntry entry, CharacterCold feederCold, float rainStrength, float dt)
    {
        bool isInWater = feederCold.WaterState > 0;

        entry.Wetness = MathF.Max(0f, entry.Wetness - dt / DrySeconds);

        float washRate = 1f / FadeSeconds
            + (isInWater ? 1f / WaterWashSeconds : 0f)
            + rainStrength / RainWashSeconds;
        entry.Intensity = MathF.Max(0f, entry.Intensity - washRate * dt);
    }

    static ulong ToByte(float unitValue) => (ulong)Math.Clamp((int)MathF.Round(unitValue * 255f), 0, 255);

    static Vector3 QuantizeRgb(Vector3 colour) => new(
        MathF.Round(Math.Clamp(colour.X, 0f, 1f) * 255f) / 255f,
        MathF.Round(Math.Clamp(colour.Y, 0f, 1f) * 255f) / 255f,
        MathF.Round(Math.Clamp(colour.Z, 0f, 1f) * 255f) / 255f);

    static float QuantizeUnit(float value) => MathF.Round(Math.Clamp(value, 0f, 1f) * 255f) / 255f;

    static float SanitizeUnit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
