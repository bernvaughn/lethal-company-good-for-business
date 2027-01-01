using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Why a napping slime woke. The text goes in the debug log: "Slime nap end (Job)".</summary>
    public enum WakeReason
    {
        Job, Danger, Hit, Recall, TakeOff, Landing, Player, Look, Feed, Hold, LandedOn, StateChanged, Rested, Backstop, Despawn, Overlap, KeepClear
    }

    /// <summary>What the nap rule needs to know about one slime. Filled by the host. No game types.</summary>
    public struct NapInput
    {
        public bool InParade, GrownOrTooBig, Alive, Captured, Held, SeatRider, EatShow, FedRecently;
        public bool PlanResting, HopInFlight;
        public bool HasJobOrTrip, Fleeing, Launching, InShaft, Recall, ShipInTransit, Dancing, CasinoOrCookingBusy;
        public bool MonsterInside, PlayerInside;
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
        public const float WakeShowSeconds = 0.5f;
        public const float LookWakeMeters = 8f;

        /// <summary>True when a slime may start to doze. A seat rider is in a friendly hold, so it never naps (and so is the bottom of a stack: its caller sets SeatRider).</summary>
        public static bool MayNap(in NapInput i)
        {
            if (!i.GrownOrTooBig || !i.Alive) return false;
            if (i.Captured || i.Held || i.SeatRider || i.InParade) return false;
            if (i.EatShow || i.FedRecently) return false;
            if (!i.PlanResting || i.HopInFlight) return false;
            if (i.HasJobOrTrip || i.Fleeing || i.Launching || i.InShaft || i.Recall) return false;
            if (i.ShipInTransit || i.Dancing || i.CasinoOrCookingBusy) return false;
            if (i.MonsterInside || i.PlayerInside) return false;
            if (i.OverlapsSlime || i.InKeepClear) return false;
            return true;
        }

        /// <summary>Flat distance test. <paramref name="radius"/> is the body radius, so the test runs from the body surface.</summary>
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
        public bool Due(float now) => _idleSince >= 0f && now - _idleSince >= _threshold;
    }
}
