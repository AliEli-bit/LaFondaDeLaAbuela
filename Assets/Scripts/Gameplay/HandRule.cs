using System;

namespace Fonda
{
    public enum FingerKind { Thumb, Index, Middle, Ring, Little }

    /// <summary>
    /// How the grandma's hand closes (S7) with no engine in it: each finger's curl from 0 (open) to 1 (closed) given the
    /// grip and the trigger, and the smooth approach to it. A hand at rest is a little curled, like a real one.
    /// </summary>
    public static class HandRule
    {
        public const float Relaxed = 0.2f;
        const float ThumbRelaxed = 0.1f, ThumbClosed = 0.8f;

        /// <summary>
        /// Target curl of a finger. The grip closes every finger; the trigger closes the index on its own (so she can
        /// squeeze the sauce bottle with a finger while the rest of the hand holds it). The thumb closes less.
        /// </summary>
        public static float Target(FingerKind kind, float grip, float trigger)
        {
            grip = Clamp01(grip);
            trigger = Clamp01(trigger);
            switch (kind)
            {
                case FingerKind.Thumb: return Lerp(ThumbRelaxed, ThumbClosed, grip);
                case FingerKind.Index: return Lerp(Relaxed, 1f, Math.Max(grip, trigger));
                default: return Lerp(Relaxed, 1f, grip);
            }
        }

        /// <summary>The grip she is giving: what the input says, or fully closed when she holds something.</summary>
        public static float GripFor(float input, bool holding) => holding ? 1f : Clamp01(input);

        /// <summary>Moves <paramref name="current"/> towards <paramref name="target"/> smoothly and never overshoots it.</summary>
        public static float Approach(float current, float target, float speed, float deltaTime)
        {
            if (speed <= 0f || deltaTime <= 0f) return current;
            float k = 1f - (float)Math.Exp(-speed * deltaTime);
            return current + (target - current) * k;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
