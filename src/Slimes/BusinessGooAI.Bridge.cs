using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A narrow nav mesh corridor with a drop on both sides (a bridge, a catwalk). The route follows it, so the hop must too:
    /// centre line only, with the nav mesh height as floor. A slime too big or too wide for it refuses it and takes the stall fallback.
    /// Host only.
    /// </summary>
    public partial class BusinessGooAI
    {
        private List<FoundStrip> _strips = new List<FoundStrip>();
        private int _stripScanLanding = -1;
        private Vector3 _stripScanPos;
        private Vector3 _stripScanTo;
        private readonly StripStall _stripStall = new StripStall();
        private FoundStrip? _stripNow;
        private readonly HashSet<(int landing, int x, int z, bool use)> _stripLogged = new HashSet<(int, int, int, bool)>();

        private readonly HashSet<(int, int, int)> _scanNoted = new HashSet<(int, int, int)>();

        private enum BridgeStepResult { None, Use, Handled }

        private static (int, int) Cell(Vector3 v) => (Mathf.RoundToInt(v.x), Mathf.RoundToInt(v.z));

        private bool LogOnce(FoundStrip s, bool use)
        {
            var st = s.Strip.Start;
            return _stripLogged.Add((SlimeLaunch.LandingId, Mathf.RoundToInt(st.x), Mathf.RoundToInt(st.z), use));
        }

        /// <summary>
        /// Looks for a strip just ahead on the nav mesh route. Use: rules and hopGoal are set for a centre-line hop.
        /// Handled: the slime refused the strip and the fallback ran (or it waits), so this tick is done.
        /// </summary>
        private BridgeStepResult BridgeStep(Vector3 pos, Vector3 to, float maxHop, ref HopRules rules, out Vector3 hopGoal)
        {
            hopGoal = pos;
            _stripNow = null;
            if (!rules.Outside || InFacility) return BridgeStepResult.None;
            if (_stripScanLanding != SlimeLaunch.LandingId || Flat(to, _stripScanTo) > 1f || Flat(pos, _stripScanPos) > 8f)
            {
                _stripScanLanding = SlimeLaunch.LandingId;
                _stripScanPos = pos;
                _stripScanTo = to;
                _strips.Clear();
                var corners = NavCorners3(pos, to, out _);
                if (corners != null && corners.Count >= 2)
                {
                    _strips = BridgeStrips.Scan(corners, out int dead, out string? note);
                    if (note != null && GoodForBusinessPlugin.ModConfig.DebugLogging.Value && _scanNoted.Add((SlimeLaunch.LandingId, Mathf.RoundToInt(pos.x / 8f), Mathf.RoundToInt(pos.z / 8f))))
                        GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + note);
                    BridgeStrips.NoteKept(_strips, dead);
                }
            }
            foreach (var s in _strips)
            {
                var centre = s.Strip.Centre;
                var spots = StripHop.Spots((pos.x, pos.z), centre, maxHop);
                if (spots.Count == 0) continue; // behind the slime
                float offset = StripHop.Offset((pos.x, pos.z), centre);
                float onRadius = s.HalfWidth + BodyRadius + 0.5f;
                bool near = offset <= 3f * maxHop;
                if (!near) continue;
                var fit = BridgeStrip.Check(BodyRadius, s.Strip.Narrowest, BridgeStrips.AgentRadius(), IsTooBig, s.Fallen, false);
                if (fit != StripResult.Ok)
                {
                    string reason = BridgeStrip.Reason(fit);
                    string kind = Kind.ToString();
                    if (!LogOnce(s, false)) { NoHop(pos); return BridgeStepResult.Handled; }
                    if (!StallFallback(pos, false, "", other => BridgeStrip.RefusesLine(s.Kind, kind, reason) + ", " + other))
                        GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeStrip.RefusesLine(s.Kind, kind, reason));
                    return BridgeStepResult.Handled;
                }
                // Only hop on the centre line once the slime is at the strip. Before that the route hop brings it there.
                if (offset > onRadius + 0.5f * maxHop) continue;
                if (LogOnce(s, true)) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeStrip.UsesLine(s.Kind, Kind.ToString()));
                rules.Strip = new StripGuide { Centre = centre, HalfWidth = s.HalfWidth };
                rules.Leg = true; // progress is the strip's job: the centre line leads forward
                rules.KeepInBox = false;
                rules.KeepFromDoor = false;
                _stripNow = s;
                hopGoal = new Vector3(spots[0].x, pos.y, spots[0].z);
                return BridgeStepResult.Use;
            }
            return BridgeStepResult.None;
        }

        /// <summary>A strip hop was refused. After three in a row the slime names the real reason and takes the stall fallback.</summary>
        private bool StripHopRefused(Vector3 pos)
        {
            _stripStall.Refused();
            if (!_stripStall.Due || _stripNow == null || _hopper == null) return false;
            _stripStall.Reset();
            var s = _stripNow;
            string reason = $"hop refused {_hopper.LastRefusal}" + (string.IsNullOrEmpty(_hopper.LastBlocker) ? "" : $", blocker {_hopper.LastBlocker}");
            string kind = Kind.ToString();
            if (!StallFallback(pos, false, "", other => BridgeStrip.RefusesLine(s.Kind, kind, reason) + ", " + other))
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + BridgeStrip.RefusesLine(s.Kind, kind, reason));
            return true;
        }
    }
}
