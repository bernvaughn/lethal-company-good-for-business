using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Where the too-big slimes that found no landing spot wait while the ship is landed: flat, slow rings above the roof, clear of
    /// the ground and of buildings. All slimes of one ring turn together, so they never meet. Rings are one body apart, and a full
    /// layer of rings is followed by a second layer above it. Pure maths in ship-local space, relative to the orbit centre.
    /// </summary>
    public static class RoofRing
    {
        /// <summary>Slow turn: linear speed on the ring, in metres per second.</summary>
        public const float LinearSpeed = 0.15f;
        /// <summary>Clear height between the roof and the lowest body, in metres.</summary>
        public const float RoofClearance = 2f;
        /// <summary>The rings of one layer reach this far past the hull's half diagonal.</summary>
        public const float ReachPastHull = 4f;
        /// <summary>The tilt direction every roof ring carries (outside 0 to 2 pi, so no orbit uses it). Peers read it to know a slime waits above the roof.</summary>
        public const float TiltYawMark = 7f;
        private const float MinShellRatio = 0.34f; // OrbitShells.Position clamps the height to 95 % of the shell radius

        /// <summary>One shell per slime, in the order of <paramref name="radii"/>. Heights are above the orbit centre.</summary>
        public static ShellOrbit[] Layout(IReadOnlyList<float> radii, float roofAboveCentre, float hullHalfDiag, float gap)
        {
            int n = radii.Count;
            var result = new ShellOrbit[n];
            if (n == 0) return result;
            float maxR = 0f;
            foreach (float r in radii) maxR = Math.Max(maxR, r);
            float bob = OrbitFloat.BobMeters;
            float pitch = 2f * maxR + gap;
            float layerStep = 2f * maxR + gap + 2f * bob;
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) => radii[a] != radii[b] ? radii[b].CompareTo(radii[a]) : a.CompareTo(b));
            int next = 0;
            for (int layer = 0; next < n; layer++)
            {
                float h = roofAboveCentre + maxR + RoofClearance + bob + layer * layerStep;
                float rc = Math.Max(pitch, h * MinShellRatio + bob);
                float limit = Math.Max(rc, hullHalfDiag + ReachPastHull);
                for (; next < n && rc <= limit + 1e-3f; rc += pitch)
                {
                    int fit = Math.Max(1, (int)Math.Floor(2.0 * Math.PI * rc / pitch));
                    int count = Math.Min(fit, n - next);
                    float rho = (float)Math.Sqrt(rc * rc + h * h);
                    float omega = LinearSpeed / rc;
                    for (int k = 0; k < count; k++)
                    {
                        float a0 = (float)(2.0 * Math.PI * k / count);
                        result[order[next++]] = new ShellOrbit(rho, h, 0f, TiltYawMark, omega, a0, 0f, 0.1f);
                    }
                }
            }
            return result;
        }
    }
}
