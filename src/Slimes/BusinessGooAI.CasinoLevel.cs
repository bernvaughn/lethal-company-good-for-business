using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>True for a Casino Slime on a visit that stands inside the casino building.</summary>
        private bool CasinoIndoors(Vector3 pos) =>
            Kind == SlimeType.Casino && Casino != null && Casino.Active && CasinoWatch.Inside(pos);

        /// <summary>
        /// Host only. A short jump between the casino floor levels. It lands near the top of the crossing, on the casino floor, with room for the body.
        /// No super jump. False with the reason when no landing is clear.
        /// </summary>
        internal bool CasinoLevelJump(StartOfRound round, Vector3 pos, Vector3 top, out string why)
        {
            why = "";
            if (IsTooBig || !IsServer || _hopper == null || _hopper.IsHopping || round.elevatorTransform == null) { why = "cannot jump now"; return false; }
            float arcR = Squeeze.ArcRadius(TargetRadius, GoodForBusinessPlugin.ModConfig.SqueezeMinOpening.Value);
            var cands = LadderJump.RingPoints(T3(top), 0f, 0.4f, 0.8f);
            int tried = 0, noFloor = 0, noRoom = 0, arc = 0;
            foreach (var c in cands)
            {
                tried++;
                var f = FloorAt(round, c.x, top.y, c.z);
                if (!f.HasValue || Mathf.Abs(f.Value.y - top.y) > CasinoLevel.StepTolerance) { noFloor++; continue; }
                var land = f.Value;
                if (!CasinoWatch.Inside(land) || !BodyFitsAt(land)) { noRoom++; continue; }
                var peaks = LadderJump.ArcPeaks(pos.y, land.y);
                int k = LadderJump.FirstClearPeak(T3(pos), T3(land), peaks, p => ArcBlockedAt(round, p, arcR));
                if (k < 0) { arc++; continue; }
                var ship = round.elevatorTransform;
                _ladderStall.Reset();
                _indoorFailures = 0;
                _stuck.NoteHop();
                _plan.HopStarted();
                NoteMove(pos, land, DoorCross.LadderJump);
                JumpClientRpc(ship.InverseTransformPoint(pos), ship.InverseTransformPoint(land), peaks[k], FloorJump.Duration(Flat(pos, land), land.y - pos.y));
                return true;
            }
            why = $"{tried} landings tried: {noFloor} no floor, {noRoom} no room, {arc} arc blocked";
            return false;
        }

        /// <summary>
        /// Host only. The indoor last resort for a Casino Slime: the second stall with no hop between, at most once per 30 s,
        /// teleports to the next route point on the goal level, else to the goal. False when it is not due or no point is found.
        /// </summary>
        private bool CasinoLastResort(StartOfRound round, Vector3 pos)
        {
            if (round.elevatorTransform == null || !IndoorLastResort.Due(++_indoorFailures, Time.time, _lastIndoorMove)) return false;
            if (!LastResortAllowed(round)) return true;
            Vector3? target = null;
            string via = "route point";
            var corners = NavCorners3(pos, _ladderGoal, out _);
            if (corners != null)
            {
                foreach (var corner in corners)
                {
                    if (!NavMesh.SamplePosition(corner, out var hit, 1.5f, NavMesh.AllAreas)) continue;
                    float d = Vector3.Distance(pos, hit.position);
                    if (!IndoorLastResort.CanUseCorner(d, CasinoWatch.Inside(hit.position))) continue;
                    if (CasinoLevel.NeedsChange(hit.position.y, _ladderGoal.y) || !BodyFitsAt(hit.position)) continue;
                    target = hit.position;
                    break;
                }
            }
            if (!target.HasValue && CasinoWatch.Inside(_ladderGoal) && Flat(pos, _ladderGoal) >= 1f && BodyFitsAt(_ladderGoal))
            {
                target = _ladderGoal;
                via = "goal";
            }
            if (!target.HasValue) return false;
            ModLog.Debug(IndoorLastResort.Line("Casino", via, target.Value.ToString("F1"), _indoorFailures));
            _lastIndoorMove = Time.time;
            _indoorFailures = 0;
            _ladderStall.Reset();
            _ladderTries.Reset();
            _stallBackoffUntil = 0f;
            Teleport(round.elevatorTransform.InverseTransformPoint(target.Value), true);
            return true;
        }
    }
}
