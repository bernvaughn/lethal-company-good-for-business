using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    internal struct ShaftInfo
    {
        /// <summary>Nav mesh landings on the top level and the lower level, outside the car's column.</summary>
        public Vector3 Top, Bottom;
        public float CenterX, CenterZ, MinX, MinZ, MaxX, MaxZ;
        public float ShaftMeters;

        public bool InColumn(Vector3 p, float grow) => ShaftRoute.InFootprint(p.x, p.z, MinX, MinZ, MaxX, MaxZ, grow);
    }

    /// <summary>
    /// The mineshaft elevator, found by the game's own controller type. Host side. No controller on this interior means
    /// no shaft and nothing changes. Named "shaft" because the elevator transform in this mod is the ship.
    /// </summary>
    internal static class MineShaft
    {
        private static MineshaftElevatorController? _ctrl;
        private static int _landing = int.MinValue;
        private static bool _has;
        private static ShaftInfo _info;

        internal static bool TryGet(out ShaftInfo s)
        {
            s = default;
            var round = RoundManager.Instance;
            var c = round != null ? round.currentMineshaftElevator : null;
            if (c == null) { _ctrl = null; _has = false; return false; }
            int id = SlimeLaunch.LandingId;
            if (!ReferenceEquals(c, _ctrl) || id != _landing)
            {
                _ctrl = c;
                _landing = id;
                _has = Find(c, out _info);
            }
            s = _info;
            return _has;
        }

        private static bool Sample(Vector3 p, out Vector3 on)
        {
            on = p;
            if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) return false;
            on = hit.position;
            return true;
        }

        private static bool Find(MineshaftElevatorController c, out ShaftInfo s)
        {
            s = default;
            var topT = c.elevatorTopPoint;
            var botT = c.elevatorBottomPointDoor != null ? c.elevatorBottomPointDoor : c.elevatorBottomPoint;
            if (topT == null || botT == null) { ModLog.Debug("Mineshaft elevator found, but it has no top or bottom point: no shaft link."); return false; }
            var inside = c.elevatorInsidePoint != null ? c.elevatorInsidePoint.position : (topT.position + botT.position) * 0.5f;
            float minX, minZ, maxX, maxZ;
            if (c.elevatorBounds != null)
            {
                var b = c.elevatorBounds.bounds;
                minX = b.min.x; maxX = b.max.x; minZ = b.min.z; maxZ = b.max.z;
            }
            else { minX = inside.x - 1.5f; maxX = inside.x + 1.5f; minZ = inside.z - 1.5f; maxZ = inside.z + 1.5f; }
            s.MinX = minX; s.MaxX = maxX; s.MinZ = minZ; s.MaxZ = maxZ;
            s.CenterX = (minX + maxX) * 0.5f;
            s.CenterZ = (minZ + maxZ) * 0.5f;
            string door = c.elevatorBottomPointDoor != null ? "yes" : "none";
            string line() => ShaftRoute.FoundLine((topT.position.x, topT.position.y, topT.position.z), (c.elevatorBottomPoint != null ? c.elevatorBottomPoint.position.x : 0f, c.elevatorBottomPoint != null ? c.elevatorBottomPoint.position.y : 0f, c.elevatorBottomPoint != null ? c.elevatorBottomPoint.position.z : 0f),
                door, inside.ToString("F1"), $"x {minX:0.0}..{maxX:0.0}, z {minZ:0.0}..{maxZ:0.0}");
            if (!Sample(topT.position, out s.Top) || !Sample(botT.position, out s.Bottom))
            {
                ModLog.Debug(line() + " A landing has no nav mesh within 3 m: no shaft link.");
                return false;
            }
            s.Top = Clear(s, s.Top);
            s.Bottom = Clear(s, s.Bottom);
            s.ShaftMeters = ShaftRoute.ShaftMeters(s.Top.y, s.Bottom.y);
            ModLog.Debug(line() + $" Landings: top {s.Top:F1}, bottom {s.Bottom:F1}.");
            return true;
        }

        /// <summary>A landing inside the column footprint moves out along the way from the column centre until clear.</summary>
        private static Vector3 Clear(ShaftInfo s, Vector3 land)
        {
            if (!s.InColumn(land, 0.3f)) return land;
            var d = new Vector3(land.x - s.CenterX, 0f, land.z - s.CenterZ);
            d = d.sqrMagnitude < 0.01f ? Vector3.right : d.normalized;
            var p = land;
            for (int i = 0; i < 12 && s.InColumn(p, 0.8f); i++) p += d * 0.5f;
            return Sample(p, out var on) && !s.InColumn(on, 0.3f) ? on : land;
        }
    }
}
