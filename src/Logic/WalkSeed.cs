using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Picks the start node of the walk map. The measured exit floor can be low (the floor ray missed the deck, as on Gordion),
    /// so the nearest node by height can sit under the deck. This takes the component with the most covered ship nodes near the point instead.
    /// </summary>
    public static class WalkSeed
    {
        public static int Pick(WalkGraph g, float x, float y, float z, float maxFlat = 2f)
        {
            int nearest = g.NearestNode(x, y, z, maxFlat);
            int best = -1, bestCovered = 0;
            float bestCost = float.MaxValue;
            var done = new Dictionary<int, int>(); // node -> component cover count
            for (int i = 0; i < g.Count; i++)
            {
                float dx = g[i].X - x, dz = g[i].Z - z;
                float flat = (float)Math.Sqrt(dx * dx + dz * dz);
                if (flat > maxFlat || g[i].Kind != FloorKind.Ship) continue;
                if (done.ContainsKey(i)) continue;
                var comp = g.Reachable(i);
                int covered = 0;
                foreach (int j in comp) if (g[j].Kind == FloorKind.Ship && g[j].Covered) covered++;
                foreach (int j in comp) done[j] = covered;
                if (covered == 0) continue;
                // The node of this component nearest the point.
                int rep = -1;
                float repCost = float.MaxValue;
                foreach (int j in comp)
                {
                    float ex = g[j].X - x, ez = g[j].Z - z;
                    float fl = (float)Math.Sqrt(ex * ex + ez * ez);
                    if (fl > maxFlat || g[j].Kind != FloorKind.Ship) continue;
                    float cost = fl + 2f * Math.Abs(g[j].Y - y);
                    if (cost < repCost) { repCost = cost; rep = j; }
                }
                if (rep < 0) continue;
                if (covered > bestCovered || covered == bestCovered && repCost < bestCost) { best = rep; bestCovered = covered; bestCost = repCost; }
            }
            return best >= 0 ? best : nearest;
        }
    }

    /// <summary>Tells when the walk map looks far too thin for the ship and the ground around it.</summary>
    public static class WalkMapHealth
    {
        public const float Fraction = 1f / 3f;

        /// <summary>probeGroundInArea is in walk-map cells (the caller scales the probe's coarser cells).</summary>
        public static string? Check(int rawShip, int keptShip, int walkGround, int probeGroundInArea, bool probeActive)
        {
            if (rawShip > 0 && keptShip < rawShip * Fraction)
                return $"{keptShip} of {rawShip} ship nodes kept";
            if (probeActive && probeGroundInArea > 0 && walkGround < probeGroundInArea * Fraction)
                return $"ground nodes under a third of the probe's";
            return null;
        }
    }

    /// <summary>Why a landing spot was refused. Counted once per candidate cell.</summary>
    public enum SpotRefusal { NoGround, Blocked, Water, NoNavPath, HopNoStartFloor, HopNoWayOut, Structure, Hull, DoorLane, Body }

    public sealed class RoofTally
    {
        private readonly int[] _counts = new int[Enum.GetValues(typeof(SpotRefusal)).Length];
        public const int WarnAbove = 3;
        public void Add(SpotRefusal r) => _counts[(int)r]++;
        public int Get(SpotRefusal r) => _counts[(int)r];

        public static string Label(SpotRefusal r)
        {
            switch (r)
            {
                case SpotRefusal.NoGround: return "no ground";
                case SpotRefusal.Blocked: return "blocked";
                case SpotRefusal.Water: return "water";
                case SpotRefusal.NoNavPath: return "nav path";
                case SpotRefusal.HopNoStartFloor: return "hop start floor";
                case SpotRefusal.HopNoWayOut: return "hop way out";
                case SpotRefusal.Structure: return "structure";
                case SpotRefusal.Hull: return "hull";
                case SpotRefusal.DoorLane: return "door lane";
                default: return "body";
            }
        }

        public string Format()
        {
            var parts = new List<string>();
            foreach (SpotRefusal r in Enum.GetValues(typeof(SpotRefusal)))
                if (_counts[(int)r] > 0) parts.Add($"{Label(r)} {_counts[(int)r]}");
            return parts.Count == 0 ? "none" : string.Join(", ", parts);
        }

        public static bool ShouldWarn(int onRoof) => onRoof > WarnAbove;

        public string Warning(int onRoof) => $"Landing launch: {onRoof} slimes above the roof; spots refused: {Format()}.";
    }

    /// <summary>A slime above the roof looks for a spot again 2 s after it starts to wait, then every 10 s.</summary>
    public static class RoofRetry
    {
        public const float Seconds = 10f;
        public const float FirstSeconds = 2f;
        public static bool Due(float now, float last) => now - last >= Seconds;

        /// <summary>The wait before the next retry: short for the first one, the normal gap after it.</summary>
        public static float Delay(int retriesDone) => retriesDone <= 0 ? FirstSeconds : Seconds;
    }
}
