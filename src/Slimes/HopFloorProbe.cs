using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The floor rays of the hop and of the launch, in one place. A launch spot passes <see cref="Passes"/> only when
    /// the hop could start from it (see HopFloor), so a slime never lands where every hop is refused with NoFloor.
    /// </summary>
    public static class HopFloorProbe
    {
        private static readonly HashSet<(int, int, int)> Logged = new HashSet<(int, int, int)>();
        private static int _loggedLanding;

        /// <summary>Every surface a ray down from the point crosses within span, except the slime's own colliders.</summary>
        public static List<(float y, bool ship)> Surfaces(StartOfRound round, Vector3 from, float span, Transform? self, float scale, LaunchSearchBudget? budget = null)
        {
            var list = new List<(float y, bool ship)>();
            if (budget != null && !budget.Charge(1)) return list;
            foreach (var h in Physics.RaycastAll(from, Vector3.down, span, FloorMask.Of(round), QueryTriggerInteraction.Ignore))
            {
                if (self != null && h.collider.transform.IsChildOf(self)) continue;
                bool onShip = round.elevatorTransform != null && h.collider.transform.IsChildOf(round.elevatorTransform);
                if (budget != null && !budget.Charge(1)) break;
                list.Add((WaterSurface.SupportY(from, h.point.y, scale), onShip));
            }
            return list;
        }

        /// <summary>True when a slime of this scale standing at the point could hop from it.</summary>
        public static bool Passes(StartOfRound round, Vector3 p, float scale, Transform? self, string kind, out string why, LaunchSearchBudget? budget = null)
        {
            why = "";
            float step = HopLanding.OutsideStepLimit(scale);
            var start = Surfaces(round, p + Vector3.up * HopFloor.StartLift, HopFloor.StartSpan, self, scale, budget);
            float radius = HopLength.Range(scale, GoodForBusinessPlugin.ModConfig.HopLengthMultiplier.Value).min;
            var ring = new List<IReadOnlyList<(float y, bool ship)>>();
            foreach (var o in HopFloor.RingOffsets(radius))
            {
                float top = HopLanding.ProbeTop(p.y, p.y, step);
                ring.Add(Surfaces(round, new Vector3(p.x + o.dx, top, p.z + o.dz), HopLanding.ProbeSpan(p.y, p.y, step), self, scale, budget));
            }
            if (budget != null && budget.Exhausted) { why = "launch query limit"; return false; }
            var r = HopFloor.Check(p.y, start, ring, step, HopFloor.MinRing, out _);
            if (r == HopFloorFail.Ok) return true;
            why = r == HopFloorFail.NoStartFloor ? "no floor under the spot" : "no floor to hop onto";
            if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
            {
                if (_loggedLanding != SlimeLaunch.LandingId) { Logged.Clear(); _loggedLanding = SlimeLaunch.LandingId; }
                if (Logged.Add((Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z))))
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Launch spot refused ({kind}): no hop floor at ({p.x:0.0}, {p.y:0.0}, {p.z:0.0}): {why}");
            }
            return false;
        }
    }
}
