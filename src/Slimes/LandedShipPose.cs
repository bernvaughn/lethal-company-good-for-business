using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The ship's pose as the landing starts, and the moment the descent starts. The pose is recorded every frame while the ship
    /// is in orbit and frozen at the landing start edge. It stands for the landed pose: landing spots are chosen against it, not
    /// against the ship's pose at the time, which can move while the ship descends. The descent starts when the ship has moved
    /// more than a metre from that pose, when it has landed, or a short grace time after the landing start.
    /// </summary>
    public static class LandedShipPose
    {
        /// <summary>Seconds after the landing start at which the descent counts as started, if nothing else showed it.</summary>
        public const float GraceSeconds = 0.75f;
        private const float MoveMeters = 1f;

        private static Vector3 _pos;
        private static Quaternion _rot = Quaternion.identity;
        private static bool _has, _frozen;
        private static int _descentId;
        private static float _descentTime = -1f;

        public static bool HasPose => _has;
        public static Vector3 Position => _pos;

        /// <summary>True from the descent start until the ship leaves.</summary>
        public static bool DescentStarted => _descentId == SlimeLaunch.LandingId && SlimeLaunch.LandingId != 0 && _descentTime >= 0f;

        /// <summary>Time.time at the descent start.</summary>
        public static float DescentStartTime => _descentTime;

        /// <summary>Every frame, every peer. Called by SlimeLaunch after it has read the ship edges.</summary>
        public static void Update(StartOfRound round, ShipEdge edge)
        {
            var ship = round.elevatorTransform;
            if (ship == null) return;
            if (round.inShipPhase)
            {
                _pos = ship.position; _rot = ship.rotation; _has = true; _frozen = false;
                return;
            }
            if ((edge & ShipEdge.LandingStart) != 0 && _has)
            {
                _frozen = true;
                _descentTime = -1f;
                _descentId = SlimeLaunch.LandingId;
                Debug($"Landing start: ship at {Fmt(ship.position)}, rest pose {Fmt(_pos)}");
            }
            if (!_frozen || _descentTime >= 0f || _descentId != SlimeLaunch.LandingId) return;
            bool moved = (ship.position - _pos).sqrMagnitude > MoveMeters * MoveMeters;
            bool grace = Time.time - SlimeLaunch.LandingStartTime >= GraceSeconds;
            if (!(moved || grace || round.shipHasLanded)) return;
            _descentTime = Time.time;
            Debug($"Descent start ({(moved ? "ship moved" : round.shipHasLanded ? "ship landed" : "grace time")}): ship at {Fmt(ship.position)}, rest pose {Fmt(_pos)}");
        }

        /// <summary>The ship-local point in the landed pose, in world space.</summary>
        public static Vector3 ToWorld(StartOfRound round, Vector3 local) =>
            _has ? _pos + _rot * local : round.elevatorTransform.TransformPoint(local);

        /// <summary>The world point in ship-local space of the landed pose.</summary>
        public static Vector3 ToLocal(StartOfRound round, Vector3 world) =>
            _has ? Quaternion.Inverse(_rot) * (world - _pos) : round.elevatorTransform.InverseTransformPoint(world);

        private static string Fmt(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";

        private static void Debug(string text)
        {
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + text);
        }
    }
}
