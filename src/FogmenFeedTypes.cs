using Meitou.Data.Gameplay.Ai;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Kidnap;

namespace PlayableHivers;

/// <summary>
/// Shared constants and deterministic nutrition helpers for Fogmen predatory feeding.
/// Uses Garden Goblin reserved <see cref="TaskType"/> <c>400002</c>.
/// </summary>
public static class FogmenFeedTypes
{
    /// <summary>Garden Goblin reserved task type (<c>400002</c>) for Playable Hivers Fogmen feeding.</summary>
    public const TaskType FeedTaskType = (TaskType)400002;

    /// <summary>
    /// Fallback isolated mod RNG purpose (<c>"PHF"</c> with Meitou's high mod bit <c>0x80000000</c>) used by
    /// offline tests when <see cref="Meitou.Modding.ModContext.RngPurpose"/> is not supplied.
    /// </summary>
    public const RngPurpose DefaultRngPurpose = (RngPurpose)0x8050_4846u;

    /// <summary>Context menu verb label shown on hold-right-click over eligible targets.</summary>
    public const string FeedVerbCaption = "Feed";

    /// <summary>Floating overhead progress bar caption while feeding.</summary>
    public const string TaskBarCaption = "Feeding";

    /// <summary>Native humanoid eating animation clip (<c>43889-rebirth.mod</c> <c>cannibaleating</c>).</summary>
    public const string FeedClip = CaptiveSystem.EatClip;

    /// <summary>
    /// Vanilla Fogman <c>eating sounds</c> dialogue root (<c>42044-rebirth.mod</c> → <c>42045-rebirth.mod</c>:
    /// <c>*crunch*</c>, <c>*munch*</c>, <c>*grind*</c>, <c>*crack*</c>, <c>*snap*</c>, <c>*gurgle*</c>,
    /// <c>*bite*</c>, <c>*squelch*</c>).
    /// </summary>
    public const string EatingSoundsDialogueId = "42044-rebirth.mod";

    /// <summary>Base tissue degradation rate (HP/second) at 0 toughness (~20–30 s for a full meal at 1.0×).</summary>
    public const float BaseEatRateHpPerSecond = 14f;

    /// <summary>Minimum toughness scale factor at 100 toughness (halves bite speed on hardened targets).</summary>
    public const float MinToughnessRateScale = 0.5f;

    /// <summary>Base hunger restored (0–3 scale) per HP of flesh actually degraded (400 HP = 2.00 = 200 display hunger).</summary>
    public const float BaseHungerPerHp = 0.005f;

    /// <summary>Horizontal approach distance to begin feeding on a ground target.</summary>
    public const float GroundReach = 15f;

    /// <summary>Slack distance when a walk ends just outside <see cref="GroundReach"/>.</summary>
    public const float GroundSlack = 24f;

    /// <summary>Nominal average seconds between eating/screaming dialogue barks.</summary>
    public const float BarkIntervalSeconds = 10f;

    /// <summary>Minimum initial delay (seconds) before a feeder's first eating noise so packs stagger naturally.</summary>
    public const float InitialBarkMinSeconds = 0.25f;

    /// <summary>Maximum initial delay (seconds) before a feeder's first eating noise.</summary>
    public const float InitialBarkMaxSeconds = 3.0f;

    /// <summary>Minimum randomized interval (seconds) between consecutive eating noises.</summary>
    public const float BarkMinIntervalSeconds = 6.0f;

    /// <summary>Maximum randomized interval (seconds) between consecutive eating noises.</summary>
    public const float BarkMaxIntervalSeconds = 14.0f;

    /// <summary>Minimum remaining consumable tissue HP before a body is considered exhausted.</summary>
    public const float ExhaustedEpsilon = 0.01f;

    /// <summary>Tolerance below <see cref="MedicalState.MaxHunger"/> at which an active feeding session tops out cleanly.</summary>
    public const float FullStopEpsilon = 0.001f;

    /// <summary>
    /// Hunger threshold (0–3 scale; <c>2.98</c> = 298/300) at or above which a Deadhive character is already full
    /// and will not receive a new <c>Feed</c> order or walk toward a body after brief natural hunger decay.
    /// Active feeding sessions still fill cleanly all the way to <see cref="MedicalState.MaxHunger"/>.
    /// </summary>
    public const float StartFeedFullThreshold = 2.98f;

    /// <summary>
    /// Returns whether a character is already full (or digesting stomach food to full) and should not start
    /// a new feeding order or walk toward a body.
    /// </summary>
    public static bool IsAlreadyFullToStart(float hunger, float stomachFed = 0f)
    {
        if (!float.IsFinite(hunger))
            return true;

        float effectiveHunger = hunger + (float.IsFinite(stomachFed) && stomachFed > 0f ? stomachFed : 0f);
        return hunger >= StartFeedFullThreshold || effectiveHunger >= StartFeedFullThreshold;
    }

    /// <summary>
    /// Returns whether an actively feeding character has reached <see cref="MedicalState.MaxHunger"/>
    /// (or is digesting stomach food to full) and should stop feeding.
    /// </summary>
    public static bool IsFullWhileFeeding(float hunger, float stomachFed = 0f)
    {
        if (!float.IsFinite(hunger))
            return true;

        float threshold = MedicalState.MaxHunger - FullStopEpsilon;
        float effectiveHunger = hunger + (float.IsFinite(stomachFed) && stomachFed > 0f ? stomachFed : 0f);
        return hunger >= threshold || effectiveHunger >= threshold;
    }

    /// <summary>
    /// Computes the calibrated tissue degradation rate (HP/second) for a target with <paramref name="toughness"/>
    /// scaled by <paramref name="speedMultiplier"/> (1.0× preserves baseline rate).
    /// </summary>
    public static float EatRateForToughness(float toughness, float statScale = 1f, float speedMultiplier = 1f)
    {
        float scaled = float.IsFinite(toughness) && float.IsFinite(statScale)
            ? Math.Clamp(toughness * statScale * 0.01f, 0f, 1f)
            : 0f;
        float speed = float.IsFinite(speedMultiplier) && speedMultiplier > 0f ? speedMultiplier : 1f;
        float factor = 1f - (1f - MinToughnessRateScale) * scaled;
        return BaseEatRateHpPerSecond * factor * speed;
    }

    /// <summary>
    /// Sums the total consumable flesh HP remaining across all edible original organic parts of <paramref name="medical"/>,
    /// matching <see cref="MedicalState.BeingEaten"/>'s part traversal and <c>Flesh - 1.1 * Stun &gt; -MaxHp</c> floor.
    /// </summary>
    public static float ComputeConsumableHp(MedicalState medical)
    {
        float total = 0f;
        var parts = medical.Parts;
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            var part = parts[i];
            bool isLimb = part.Template.LimbSlot is >= 0 and < 4;
            if (isLimb && part.Limb != LimbState.Original)
                continue;

            float effective = part.Flesh - 1.1f * part.Stun;
            float floor = -part.MaxHp;
            if (effective <= floor)
                continue;

            total += MathF.Max(0f, effective - floor);
        }

        return total;
    }

    /// <summary>Returns whether <paramref name="medical"/> still has edible tissue remaining.</summary>
    public static bool HasConsumableTissue(MedicalState medical) => ComputeConsumableHp(medical) > ExhaustedEpsilon;

    /// <summary>
    /// Computes a deterministic randomized initial delay in
    /// [<see cref="InitialBarkMinSeconds"/>, <see cref="InitialBarkMaxSeconds"/>] before a feeder's first eating noise
    /// so multiple feeders starting together stagger organically instead of barking in unison.
    /// </summary>
    public static float ComputeInitialBarkDelaySeconds(
        ulong worldSeed,
        LastingId feederLastingId,
        LastingId targetLastingId,
        long startTick,
        RngPurpose rngPurpose = DefaultRngPurpose)
    {
        ulong key = feederLastingId.Value ^ Rng.Mix(targetLastingId.Value);
        float roll = Rng.Float(Rng.Hash(worldSeed, key, rngPurpose, (ulong)startTick));
        return InitialBarkMinSeconds + (InitialBarkMaxSeconds - InitialBarkMinSeconds) * roll;
    }

    /// <summary>
    /// Computes a deterministic randomized interval in
    /// [<see cref="BarkMinIntervalSeconds"/>, <see cref="BarkMaxIntervalSeconds"/>] until the next eating noise.
    /// </summary>
    public static float ComputeNextBarkIntervalSeconds(
        ulong worldSeed,
        LastingId feederLastingId,
        LastingId targetLastingId,
        long tick,
        RngPurpose rngPurpose = DefaultRngPurpose)
    {
        ulong key = Rng.Mix(feederLastingId.Value) ^ targetLastingId.Value;
        float roll = Rng.Float(Rng.Hash(worldSeed, key, rngPurpose, (ulong)tick));
        return BarkMinIntervalSeconds + (BarkMaxIntervalSeconds - BarkMinIntervalSeconds) * roll;
    }

    /// <summary>
    /// Converts actually removed flesh HP into feeder hunger (0–3 scale) scaled by <paramref name="efficiency"/>.
    /// </summary>
    public static float HungerGainForFlesh(float fleshDeltaHp, float efficiency)
    {
        if (!float.IsFinite(fleshDeltaHp) || fleshDeltaHp <= 0f || !float.IsFinite(efficiency) || efficiency <= 0f)
            return 0f;

        return fleshDeltaHp * BaseHungerPerHp * efficiency;
    }
}
