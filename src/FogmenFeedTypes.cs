using Meitou.Data.Gameplay.Ai;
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

    /// <summary>Context menu verb label shown on hold-right-click over eligible targets.</summary>
    public const string FeedVerbCaption = "Feed";

    /// <summary>Floating overhead progress bar caption while feeding.</summary>
    public const string TaskBarCaption = "Feeding";

    /// <summary>Native humanoid eating animation clip (<c>43889-rebirth.mod</c> <c>cannibaleating</c>).</summary>
    public const string FeedClip = CaptiveSystem.EatClip;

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

    /// <summary>Seconds between eating/screaming dialogue barks.</summary>
    public const float BarkIntervalSeconds = 10f;

    /// <summary>Minimum remaining consumable tissue HP before a body is considered exhausted.</summary>
    public const float ExhaustedEpsilon = 0.01f;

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
    /// Converts actually removed flesh HP into feeder hunger (0–3 scale) scaled by <paramref name="efficiency"/>.
    /// </summary>
    public static float HungerGainForFlesh(float fleshDeltaHp, float efficiency)
    {
        if (!float.IsFinite(fleshDeltaHp) || fleshDeltaHp <= 0f || !float.IsFinite(efficiency) || efficiency <= 0f)
            return 0f;

        return fleshDeltaHp * BaseHungerPerHp * efficiency;
    }
}
