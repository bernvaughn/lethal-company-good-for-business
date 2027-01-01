using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Why a napping slime woke. The text goes in the debug log: "Slime nap end (Job)".</summary>
    public enum WakeReason
    {
        Job, Danger, Hit, Recall, TakeOff, Landing, Player, Look, Feed, Hold, LandedOn, StateChanged, Rested, Backstop, Despawn, Overlap, KeepClear
    }

    /// <summary>Why a due slime was refused a nap. The text goes in the debug log: "Nap refused (Job)".</summary>
    public enum NapRefusal
    {
        None, NotGrown, Held, Rider, Fed, Moving, Job, Fleeing, Launching, Shaft, Recall, ShipTransit, Dancing, Busy, Monster, Player, BadPlace, Overlap, KeepClear
    }

    /// <summary>What the nap rule needs to know about one slime. Filled by the host. No game types.</summary>
    public struct NapInput
    {
        public bool GrownOrTooBig, Alive, Captured, Held, SeatRider, EatShow, FedRecently;
        public bool PlanResting, HopInFlight;
        public bool HasJobOrTrip, Fleeing, Launching, InShaft, Recall, ShipInTransit, Dancing, CasinoOrCookingBusy;
        public bool MonsterInside, PlayerInside;
        /// <summary>On the ship (aboard, or floating in orbit). A nearby player does not stop a nap there.</summary>
        public bool OnShip;
        /// <summary>Outside, but under the ship hull or in the door lane (within 1 m of the hull box).</summary>
        public bool BadPlace;
        /// <summary>Overlaps another slime, or stands where a clearing step (doorway, opening, deck spot) would move it.</summary>
        public bool OverlapsSlime, InKeepClear;
    }

    /// <summary>Pure nap rules. Every number is a code constant: there is no setting.</summary>
    public static class NapRules
    {
        public const float IdleMin = 20f, IdleMax = 40f;
        public const float CheckSeconds = 0.5f;
        public const float PlayerWakeMeters = 4f;
        public const float PlayerNapMeters = 6f;
        public const float RestMin = 90f, RestMax = 240f;
        public const float BackstopSeconds = 10f;
        /// <summary>A napper probes a signal change at most once per this many seconds.</summary>
        public const float ProbeSeconds = 2f;
        public const float WakeShowSeconds = 0.5f;
        public const float LookWakeMeters = 8f;
        /// <summary>How long a player must keep looking at the same napper, without a break, before the look wakes it. Tune here.</summary>
        public const float LookHoldSeconds = 2f;

        /// <summary>The hold count for one napper on the looking client. Pure: the caller passes a time step.</summary>
        public struct LookHold
        {
            public float Held;

            /// <summary>Adds <paramref name="dt"/> while the player looks at this slime, else restarts. True once the look has lasted the full hold.</summary>
            public bool Step(bool hovering, float dt)
            {
                if (!hovering) { Held = 0f; return false; }
                Held += dt;
                return Held >= LookHoldSeconds;
            }

            public void Reset() => Held = 0f;
        }

        /// <summary>True when a slime may start to doze. A seat rider is in a friendly hold, so it never naps on its own (a stack naps through its base).</summary>
        public static bool MayNap(in NapInput i) => Refusal(i) == NapRefusal.None;

        /// <summary>The first reason a slime may not doze, or None.</summary>
        public static NapRefusal Refusal(in NapInput i)
        {
            if (!i.GrownOrTooBig || !i.Alive) return NapRefusal.NotGrown;
            if (i.Captured || i.Held) return NapRefusal.Held;
            if (i.SeatRider) return NapRefusal.Rider;
            if (i.EatShow || i.FedRecently) return NapRefusal.Fed;
            if (!i.PlanResting || i.HopInFlight) return NapRefusal.Moving;
            if (i.HasJobOrTrip) return NapRefusal.Job;
            if (i.Fleeing) return NapRefusal.Fleeing;
            if (i.Launching) return NapRefusal.Launching;
            if (i.InShaft) return NapRefusal.Shaft;
            if (i.Recall) return NapRefusal.Recall;
            if (i.ShipInTransit) return NapRefusal.ShipTransit;
            if (i.Dancing) return NapRefusal.Dancing;
            if (i.CasinoOrCookingBusy) return NapRefusal.Busy;
            if (i.MonsterInside) return NapRefusal.Monster;
            if (i.PlayerInside && !i.OnShip) return NapRefusal.Player;
            if (i.BadPlace) return NapRefusal.BadPlace;
            if (i.OverlapsSlime) return NapRefusal.Overlap;
            if (i.InKeepClear) return NapRefusal.KeepClear;
            return NapRefusal.None;
        }

        /// <summary>
        /// True when a due idle slime that is still walking to an idle spot should stop and rest where it stands: it has no job, no hop
        /// is in flight, and the nap gate would pass if its plan were at rest. Idle wandering must not keep a due slime from napping.
        /// </summary>
        public static bool Settles(in NapInput i, bool clockDue)
        {
            if (!clockDue || i.PlanResting || i.HopInFlight || i.HasJobOrTrip) return false;
            var rest = i;
            rest.PlanResting = true;
            return Refusal(rest) == NapRefusal.None;
        }

        /// <summary>True for a refusal that a move can cure: the slime must pick a new spot again.</summary>
        public static bool PlaceRefusal(NapRefusal r) => r == NapRefusal.BadPlace || r == NapRefusal.Overlap || r == NapRefusal.KeepClear;

        /// <summary>The first term that makes a slime count as having a job or a trip, for the log line. "none" when there is no such term.</summary>
        public static string JobTerm(bool onTrip, bool travelPace, bool flea, bool medic, bool jobFlee, bool goHome, bool hold, bool distract, bool notIdleMode)
            => onTrip ? "on trip" : travelPace ? "travel pace" : flea ? "flea target" : medic ? "medic target" : jobFlee ? "job flee"
            : goHome ? "going home" : hold ? "trip hold" : distract ? "distract target" : notIdleMode ? "mode not idle" : "none";

        /// <summary>Flat distance test. <paramref name="radius"/> is the body radius, so the test runs from the body surface.</summary>
        /// <summary>True when the slime counts as on the ship: floating in orbit, or aboard and not too big, not in the facility, not away.</summary>
        public static bool OnShip(bool floating, bool tooBig, bool inFacilityOrAway, bool aboard) => floating || (!tooBig && !inFacilityOrAway && aboard);

        /// <summary>A player near wakes a napper only off the ship.</summary>
        public static bool PlayerWakesNapper(bool playerNear, bool onShip) => playerNear && !onShip;

        /// <summary>A close look wakes a napper only off the ship. Client and host both use this.</summary>
        public static bool LookWakesNapper(bool lookNear, bool onShip) => lookNear && !onShip;

        public static bool PlayerWakes(float dx, float dz, float radius)
        {
            float r = PlayerWakeMeters + Math.Max(0f, radius);
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>True when a player stands too near to start a nap (wider than the wake distance: hysteresis).</summary>
        public static bool PlayerBlocksNap(float dx, float dz, float radius)
        {
            float r = PlayerNapMeters + Math.Max(0f, radius);
            return dx * dx + dz * dz <= r * r;
        }

        public static bool MonsterWakes(float distance, float turnBackDistance) => distance <= turnBackDistance;

        /// <summary>The separation test: flat distance under the summed radii less the tolerance. The same strict test the separation steps use, so two slimes that touch after a separation may nap.</summary>
        public static bool Overlaps(float dx, float dz, float radiusA, float radiusB)
        {
            float r = Math.Max(0f, radiusA) + Math.Max(0f, radiusB) - Separation.Tolerance;
            return dx * dx + dz * dz < r * r && r > 0f;
        }

        /// <summary>A slime landed on this one: the landing point is inside the napper's disc (flat, radii added).</summary>
        public static bool LandedOn(float dx, float dz, float radiusA, float radiusB)
        {
            float r = Math.Max(0f, radiusA) + Math.Max(0f, radiusB);
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>Seconds a napper rests before it wakes by itself and wanders. From a 0..1 roll.</summary>
        public static float RestSeconds(float roll01) => RestMin + (RestMax - RestMin) * Clamp01(roll01);

        public static string Text(WakeReason r) => r.ToString();

        internal static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }

    /// <summary>Idle seconds of one slime. The threshold (20 to 40 s) is random per slime, set from its id.</summary>
    public sealed class NapClock
    {
        private readonly float _threshold;
        private float _idleSince = -1f;

        public NapClock(ulong id)
        {
            ulong h = (id + 0x9E3779B97F4A7C15UL) * 0xBF58476D1CE4E5B9UL;
            h ^= h >> 31;
            float u = (h & 0xFFFFFF) / (float)0x1000000;
            _threshold = NapRules.IdleMin + (NapRules.IdleMax - NapRules.IdleMin) * u;
        }

        public float Threshold => _threshold;
        public bool Counting => _idleSince >= 0f;
        public void NoteIdle(float now) { if (_idleSince < 0f) _idleSince = now; }
        public void NoteBusy() { _idleSince = -1f; }
        /// <summary>A wander hop of an idle slime. The clock keeps running: the interval before it was idle, and a hop for a job was not.</summary>
        public void NoteHop() { }
        public bool Due(float now) => _idleSince >= 0f && now - _idleSince >= _threshold;
    }
}
