using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum RoamAction { Stay, GoOut, KeepRoaming, ToDeck, Teleport }

    public struct RoamInput
    {
        public bool Enabled;
        public bool ShipLanded;
        public bool DoorOpen;
        public bool RecallActive;
        public float RecallSecondsLeft;
        public bool AtDeck;
        public float DistanceFromAnchor;
        public float Range;
        public float NearestMonsterDistance;
        public float TurnBackDistance;
        public bool CooldownActive;
    }

    /// <summary>Rules for a slime too big for the ship. While landed it roams on the ground near the ship.</summary>
    public static class TooBigRoam
    {
        public const string DefaultRange = "15,15,20,30";
        /// <summary>The slime stays this far from the ramp foot and the door, plus its body radius.</summary>
        public const float KeepOutMeters = 4f;
        /// <summary>Extra gap between two roaming slimes, on top of both body radii.</summary>
        public const float ApartExtra = 1.5f;

        public static float[] ParseRange(string? text) => WanderTable.Parse(text, DefaultRange);

        /// <summary>How far from the ramp the slime roams. <paramref name="extraMeters"/> is for a travelling job.</summary>
        public static float Range(IReadOnlyList<float> table, int stage, float factor, bool onCompanyMoon, float companyMultiplier, float extraMeters = 0f)
        {
            if (table == null || table.Count == 0) return 0f;
            float r = SlimeSize.Bravery(table, stage, factor);
            r = SlimeWander.EffectiveRange(Math.Max(0f, r), onCompanyMoon, companyMultiplier);
            return r + Math.Max(0f, extraMeters);
        }

        public static RoamAction Decide(RoamInput i)
        {
            if (i.RecallActive)
            {
                if (i.AtDeck) return RoamAction.Stay;
                return i.RecallSecondsLeft > 0f ? RoamAction.ToDeck : RoamAction.Teleport;
            }
            if (!i.Enabled || !i.ShipLanded || !i.DoorOpen)
                return i.AtDeck ? RoamAction.Stay : RoamAction.ToDeck;
            if (i.NearestMonsterDistance < i.TurnBackDistance)
                return i.AtDeck ? RoamAction.Stay : RoamAction.ToDeck;
            if (!i.AtDeck)
                return i.DistanceFromAnchor > i.Range + SlimeWander.RangeSlack ? RoamAction.ToDeck : RoamAction.KeepRoaming;
            if (i.CooldownActive || i.Range <= 0f) return RoamAction.Stay;
            return RoamAction.GoOut;
        }

        /// <summary>
        /// A ground spot in a disc around the ramp foot. It keeps clear of the ramp, the door and the other slimes.
        /// Fails when the range is smaller than the keep-out.
        /// </summary>
        public static bool PickSpot((float x, float z) ramp, (float x, float z) door, float range, float minFromRamp, float minFromDoor,
            IReadOnlyList<(float x, float z, float r)> others, float myRadius, Random rng, out (float x, float z) spot)
        {
            spot = default;
            if (range <= minFromRamp) return false;
            for (int n = 0; n < 10; n++)
            {
                var p = SlimeWander.PickTarget(ramp, range, rng);
                if (Dist(p, ramp) < minFromRamp) continue;
                if (Dist(p, door) < minFromDoor) continue;
                bool clear = true;
                foreach (var o in others)
                    if (Dist(p, (o.x, o.z)) < o.r + myRadius + ApartExtra) { clear = false; break; }
                if (!clear) continue;
                spot = p;
                return true;
            }
            return false;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
