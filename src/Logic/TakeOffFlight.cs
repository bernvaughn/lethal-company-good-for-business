using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One slime's place in the take-off fly-home.</summary>
    public struct TakeOffSlot
    {
        /// <summary>0 for the nearest slime.</summary>
        public int Order;
        /// <summary>Seconds after the start of the take-off before this slime leaves.</summary>
        public float Delay;
        public float Duration;
        /// <summary>False when the flight cannot end before the doors close. The slime is teleported.</summary>
        public bool Fly;
        public string? Reason;
    }

    /// <summary>
    /// The order, the stagger and the flight time for slimes that fly home when the ship starts to leave. Pure maths.
    /// Every flight ends inside the take-off window, which ends before the doors close.
    /// </summary>
    public static class TakeOffFlight
    {
        /// <summary>The point after the start of the take-off by which every flight must be down.</summary>
        public const float WindowSeconds = SlimeWander.RecallGraceSeconds - 0.3f;
        public const float StepSeconds = 0.3f;
        public const float MaxStaggerSeconds = 1.2f;
        public const float MinSeconds = 0.8f;
        public const float MaxSeconds = 3.2f;
        /// <summary>The fastest a slime may fly, in metres per second.</summary>
        public const float MaxSpeed = 45f;
        public const float PeakMax = 24f;

        private static float Clean(float d) => float.IsNaN(d) || d < 0f ? 0f : d;

        /// <summary>Flight time for a distance. It grows with the distance.</summary>
        public static float Duration(float d) => Math.Max(MinSeconds, Math.Min(MaxSeconds, 0.9f + 0.035f * Clean(d)));

        /// <summary>Arc height for a distance. Higher than the launch arc, and capped.</summary>
        public static float Peak(float d) => Math.Min(PeakMax, 2f + 0.25f * Clean(d));

        /// <summary>Time between two starts for a group of the given size.</summary>
        public static float Step(int count) => Math.Min(StepSeconds, MaxStaggerSeconds / Math.Max(1, count));

        /// <summary>
        /// Plans every slime. <paramref name="distances"/> are metres from the hull. <paramref name="elapsed"/> is seconds
        /// since the take-off began. The result is in input order.
        /// </summary>
        public static TakeOffSlot[] Plan(IReadOnlyList<float> distances, float elapsed) => Plan(distances, elapsed, null);

        /// <summary>
        /// As above. <paramref name="leads"/> are the seconds a routed slime (a hop and a glide out of the casino) needs before its arc starts.
        /// The lead counts in the flight time, so the slime is down by <see cref="WindowSeconds"/>.
        /// </summary>
        public static TakeOffSlot[] Plan(IReadOnlyList<float> distances, float elapsed, IReadOnlyList<float>? leads)
        {
            int n = distances.Count;
            var result = new TakeOffSlot[n];
            var idx = new int[n];
            for (int i = 0; i < n; i++) idx[i] = i;
            Array.Sort(idx, (a, b) =>
            {
                int c = Clean(distances[a]).CompareTo(Clean(distances[b]));
                return c != 0 ? c : a.CompareTo(b);
            });
            float step = Step(n);
            int rank = 0;
            for (int k = 0; k < n; k++)
            {
                int i = idx[k];
                float d = Clean(distances[i]);
                float delay = rank * step;
                float lead = leads != null && i < leads.Count ? Clean(leads[i]) : 0f;
                float room = WindowSeconds - Math.Max(0f, elapsed) - delay - lead;
                float duration = Math.Min(Duration(d), room);
                float need = Math.Max(MinSeconds, d / MaxSpeed);
                var slot = new TakeOffSlot { Order = k, Delay = delay, Duration = duration };
                if (duration < need)
                {
                    slot.Fly = false;
                    slot.Delay = 0f;
                    slot.Duration = 0f;
                    slot.Reason = FormattableString.Invariant($"too far to fly before the doors close ({d:0.0} m)");
                }
                else
                {
                    slot.Fly = true;
                    rank++;
                }
                result[i] = slot;
            }
            return result;
        }
    }
}
