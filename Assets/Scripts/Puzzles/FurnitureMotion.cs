using UnityEngine;

/// <summary>
/// The shared motion curves used for furniture (<see cref="Openable"/>) and doors (<see cref="Door"/>), so that every
/// drawer, lid, locker and door moves with the same feel:
///   - Opening: a short "unlatch" (the part frees itself by a few percent, then pauses for a moment), then the main
///     eased motion, which ends with a very small overshoot and settles.
///   - Closing: an eased push shut, then a small rebound off the frame that dies out. The rebound always moves toward
///     open, never past closed, so a door or drawer never clips into its frame.
///   - Duration: heavier (larger) parts take longer, from a light lid or poster up to a full-height locker door.
/// These are pure functions with no state and no allocations. Progress is 0 = closed (rest pose) and 1 = open, and
/// both curves end exactly on their target.
/// </summary>
public static class FurnitureMotion
{
    /// <summary>How far (fraction of the full motion) the part frees itself during the unlatch.</summary>
    public const float LatchAmount = 0.03f;
    /// <summary>Fractions of the opening time spent freeing the latch and pausing after it.</summary>
    public const float LatchPart = 0.11f, LatchHold = 0.07f;
    /// <summary>Fraction of the closing time spent on the rebound after the part reaches its frame.</summary>
    public const float SettlePart = 0.16f;
    /// <summary>How far the part rebounds off its frame (fraction of the full motion).</summary>
    public const float SettleAmount = 0.014f;

    /// <summary>Opening progress at normalised time u (0..1). <paramref name="overshoot"/> 0 = no overshoot.</summary>
    public static float Open(float u, float overshoot, bool unlatch = true)
    {
        u = Mathf.Clamp01(u);
        if (!unlatch) return overshoot > 0f ? EaseOutBack(u, overshoot) : EaseOutCubic(u);
        if (u < LatchPart) return LatchAmount * EaseOutCubic(u / LatchPart);
        if (u < LatchPart + LatchHold) return LatchAmount;
        float v = (u - LatchPart - LatchHold) / (1f - LatchPart - LatchHold);
        float k = overshoot > 0f ? EaseOutBack(v, overshoot) : EaseOutCubic(v);
        return Mathf.LerpUnclamped(LatchAmount, 1f, k);
    }

    /// <summary>Closing progress (1 = open, 0 = closed) at normalised time u (0..1), including the small rebound at the end.</summary>
    public static float Close(float u, bool settle = true)
    {
        u = Mathf.Clamp01(u);
        if (!settle) return 1f - EaseInOutCubic(u);
        float main = 1f - SettlePart;
        if (u < main) return 1f - EaseInOutCubic(u / main);
        float w = (u - main) / SettlePart;
        return SettleAmount * Mathf.Sin(w * Mathf.PI) * (1f - w);
    }

    /// <summary>True once the closing part has reached its frame (the moment for the "shut" sound).</summary>
    public static bool HasClosed(float u, bool settle = true) => u >= (settle ? 1f - SettlePart : 1f);

    /// <summary>
    /// Seconds to open a part whose largest dimension is <paramref name="size"/> metres: about 0.45 s for a small lid
    /// or clock, 0.55-0.6 s for a drawer, 0.7 s for a poster, and up to 0.95 s for a full-height locker door.
    /// </summary>
    public static float DurationForSize(float size) => Mathf.Lerp(0.45f, 0.95f, Mathf.InverseLerp(0.25f, 1.8f, size));

    /// <summary>A frame step that never jumps more than 1/20 s, so a hitch (loading, a GC pause) doesn't skip the motion.</summary>
    public static float Step(float seconds) => Mathf.Min(Time.deltaTime, 0.05f) / Mathf.Max(0.05f, seconds);

    public static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
    public static float EaseInOutCubic(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

    public static float EaseOutBack(float t, float s)
    {
        float c3 = s + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + s * Mathf.Pow(t - 1f, 2f);
    }
}
