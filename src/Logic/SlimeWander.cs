using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>A comma-separated table of distances in metres, one per size stage. Bad entries are skipped.</summary>
    public static class WanderTable
    {
        public const string DefaultRange = "25,30,40,50";

        public const string DefaultTurnBack = "25,18,12,8";

        public static float[] Parse(string? text, string fallback)
        {
            var list = new List<float>();
            if (text != null)
            {
                foreach (var part in text.Split(','))
                    if (TryOne(part, out var f)) list.Add(f);
            }
            if (list.Count > 0) return list.ToArray();
            return text == fallback ? new[] { 0f } : Parse(fallback, fallback);
        }

        public static float[] ParseRange(string? text) => Parse(text, DefaultRange);
        public static float[] ParseTurnBack(string? text) => Parse(text, DefaultTurnBack);

        public static bool IsValid(string? text)
        {
            if (text == null) return false;
            foreach (var part in text.Split(','))
                if (!TryOne(part, out _)) return false;
            return true;
        }

        private static bool TryOne(string part, out float f) =>
            float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f)
            && !float.IsNaN(f) && !float.IsInfinity(f) && f >= 0f;
    }

    public enum ReturnReason { None, Range, Time, Monster, Recall, NoJob, ShipClosed }

    /// <summary>What the slime is trying to do. The wander range applies only to Idle.</summary>
    public enum WanderGoal { Idle, Facility, Trip, Home }

    public enum WanderAction { Stay, GoOut, KeepWandering, Return, Teleport }

    public struct WanderInput
    {
        public bool Enabled;
        public bool ShipLanded;
        public bool DoorOpen;
        public bool RecallActive;
        public float RecallSecondsLeft;
        public bool IsAboard;
        public bool HeadHomeTime;
        public bool Launched; // the distance is from the landing spot, not the ramp
        public float DistanceFromAnchor;
        public float Range;
        public float NearestMonsterDistance;
        public float TurnBackDistance;
        public float OutsideSecondsLeft;
        public bool RollDue;
        public bool CooldownActive;
        /// <summary>The ship has no walkable way from this slime to the ground, so it cannot leave.</summary>
        public bool NoRouteOut;
        /// <summary>The slime's goal. Default Idle.</summary>
        public WanderGoal Goal;
        /// <summary>A job holds the slime: it is inside the facility for the job, or on its way to the door for it. The wander range and the no-job timer do not apply.</summary>
        public bool JobHolds;
    }

    /// <summary>Rules for a grown slime that wanders outside the ship. The game code only reads the answers.</summary>
    public static class SlimeWander
    {
        public const string CompanySceneName = "CompanyBuilding";
        public const float CompanyRangeMultiplierDefault = 2f;
        public const float RecallGraceSeconds = 4f;
        public const float RangeSlack = 2f;
        public const float CooldownMin = 20f;
        public const float CooldownMax = 30f;

        /// <summary>How far from the launch spot or ramp the slime may go. Stage 0 never goes above its table entry.</summary>
        public static float RangeFor(IReadOnlyList<float> table, int stage, float factor)
        {
            if (table == null || table.Count == 0) return 0f;
            float r = SlimeSize.Bravery(table, stage, factor);
            if (stage <= 0) r = Math.Min(r, table[0]);
            return Math.Max(0f, r);
        }

        /// <summary>How close a monster may come before the slime turns back. A bigger slime lets it come closer.</summary>
        public static float TurnBackDistanceFor(IReadOnlyList<float> table, int stage, float factor)
        {
            if (table == null || table.Count == 0) return 0f;
            int s = Math.Max(0, Math.Min(table.Count - 1, stage));
            float value = table[s] / SlimeSize.Sanitize(factor);
            float lo = table[s], hi = table[s];
            if (s > 0) { lo = Math.Min(lo, table[s - 1]); hi = Math.Max(hi, table[s - 1]); }
            if (s + 1 < table.Count) { lo = Math.Min(lo, table[s + 1]); hi = Math.Max(hi, table[s + 1]); }
            return Math.Max(lo, Math.Min(hi, value));
        }

        /// <summary>The wander range to use. On the Company moon (a safe moon) it grows by the multiplier.</summary>
        public static float EffectiveRange(float range, bool onCompanyMoon, float multiplier)
        {
            if (!onCompanyMoon) return range;
            return range * ConfigRules.Clamp(multiplier, ConfigRules.CompanyRangeMultiplierMin, ConfigRules.CompanyRangeMultiplierMax);
        }

        /// <summary>Home wins over Trip, Trip over Facility, Facility over Idle.</summary>
        public static WanderGoal GoalFor(bool returning, bool headHome, bool tripActive, bool facilityBound) =>
            returning || headHome ? WanderGoal.Home
            : tripActive ? WanderGoal.Trip
            : facilityBound ? WanderGoal.Facility
            : WanderGoal.Idle;

        /// <summary>True while a job holds the slime. A trip home owns it instead.</summary>
        public static bool JobHolds(bool inFacility, bool toDoor, bool growingHome, bool insideJobStays) =>
            !growingHome && (toDoor || (inFacility && insideJobStays));

        /// <summary>The measured distance and the range, for the turn-back log.</summary>
        public static string RangeDetail(float distance, float range, bool launched) =>
            string.Format(CultureInfo.InvariantCulture, "{0:0.0} m from {1}, range {2:0.0} m",
                distance, launched ? "its landing spot" : "the ramp", range);

        public static WanderAction Decide(WanderInput i) => Decide(i, out _);

        public static WanderAction Decide(WanderInput i, out ReturnReason reason)
        {
            reason = ReturnReason.None;
            if (i.RecallActive) reason = ReturnReason.Recall;
            else if (!i.Enabled || !i.ShipLanded || !i.DoorOpen) reason = ReturnReason.ShipClosed;
            else if (i.NearestMonsterDistance < i.TurnBackDistance) reason = ReturnReason.Monster;
            else if (!i.IsAboard && i.Goal == WanderGoal.Idle && !i.JobHolds && i.DistanceFromAnchor > i.Range + RangeSlack) reason = ReturnReason.Range;
            else if (!i.IsAboard && (i.HeadHomeTime || (!i.JobHolds && i.OutsideSecondsLeft <= 0f)))
                reason = i.HeadHomeTime ? ReturnReason.Time : ReturnReason.NoJob;

            if (reason != ReturnReason.None)
            {
                if (i.IsAboard) return WanderAction.Stay;
                if (i.RecallActive && i.RecallSecondsLeft <= 0f) return WanderAction.Teleport;
                return WanderAction.Return;
            }
            if (!i.IsAboard) return WanderAction.KeepWandering;
            if (i.RollDue && !i.CooldownActive && i.Range > 0f && !i.NoRouteOut) return WanderAction.GoOut;
            return WanderAction.Stay;
        }

        /// <summary>A random point in a disc around the wander anchor. The caller puts it on the nav mesh.</summary>
        public static (float x, float z) PickTarget((float x, float z) ramp, float range, Random rng)
        {
            double angle = rng.NextDouble() * Math.PI * 2.0;
            double r = range * Math.Sqrt(rng.NextDouble());
            return (ramp.x + (float)(Math.Cos(angle) * r), ramp.z + (float)(Math.Sin(angle) * r));
        }
    }
}
