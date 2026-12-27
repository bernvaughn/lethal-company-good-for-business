using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A slime outside the ship that is refused NoFloor 5 times in a row where it landed, with no hop since, is stranded.
    /// It moves itself to the nearest ground that passes the launch floor test, and logs it. It never hangs in place for a whole visit.
    /// </summary>
    public partial class BusinessGooAI
    {
        private readonly NoFloorWatch _noFloor = new NoFloorWatch();
        private int _noFloorLanding;
        private int _noFloorNoneLogged;

        private void NoteNoFloor(StartOfRound round, HopRefusal why, Vector3 pos)
        {
            if (_noFloorLanding != SlimeLaunch.LandingId) { _noFloorLanding = SlimeLaunch.LandingId; _noFloor.NewLanding(); }
            if (IsFloating || InFacility || IsAboard(round) || round.elevatorTransform == null) { _noFloor.Reset(); return; }
            _noFloor.Note(why, (pos.x, pos.z));
            if (_noFloor.Due) RescueFromNoFloor(round, pos);
        }

        private void RescueFromNoFloor(StartOfRound round, Vector3 pos)
        {
            var ship = round.elevatorTransform;
            float r = TargetRadius;
            float step = Mathf.Max(0.5f, r * 0.6f);
            var local = ship.InverseTransformPoint(pos);
            Vector3 best = default;
            bool found = false;
            ForeignStructures.Ensure(round);
            bool Good(Vector3 g)
            {
                if (GoodForBusinessAPI.IsWanderBlocked(g) || WaterSurface.TryFind(g, g.y, out _)) return false;
                if (BodyBlockedAt(g) || ForeignStructures.Blocks(g, r)) return false;
                return HopFloorProbe.Passes(round, g, HopScale, transform, "rescue", out _);
            }
            foreach (var c in ClearSpots.Candidates((pos.x, pos.z), step, 25f, (-1e6f, -1e6f), (1e6f, 1e6f), 0f, null, 0f, step))
            {
                if (!ProbedGround.Sample(new Vector3(c.x, pos.y, c.z), 2f, out var g)) continue;
                if (!Good(g)) continue;
                best = g; found = true;
                break; // the candidates run nearest first
            }
            if (!found)
            {
                var foot = ShipGroundPoint(round);
                if (ProbedGround.Sample(foot, 6f, out var fg) && Good(fg)) { best = fg; found = true; }
            }
            if (!found)
            {
                if (_noFloorNoneLogged != SlimeLaunch.LandingId)
                {
                    _noFloorNoneLogged = SlimeLaunch.LandingId;
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime self-rescue ({Kind}): refused NoFloor {NoFloorWatch.Refusals} times at ship-local ({local.x:0.0}, {local.y:0.0}, {local.z:0.0}), no ground found within 25 m.");
                }
                _noFloor.Reset();
                return;
            }
            var to = ship.InverseTransformPoint(best);
            float d = Flat(best, pos);
            _noFloor.Reset();
            if (MoveTo(best, "no floor where it landed"))
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Slime self-rescue ({Kind}): refused NoFloor {NoFloorWatch.Refusals} times at ship-local ({local.x:0.0}, {local.y:0.0}, {local.z:0.0}), moved {d:0.0} m to ({to.x:0.0}, {to.y:0.0}, {to.z:0.0}).");
        }
    }
}
