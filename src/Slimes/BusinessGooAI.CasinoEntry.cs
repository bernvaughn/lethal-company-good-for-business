using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        internal bool CanJumpCasino(Vector3 from, Vector3 to) =>
            !IsTooBig && JumpReach > 0f && Flat(from, to) <= JumpReach;

        private bool _casinoClaim;
        internal bool DoorBusy(string key) => DoorClaims.Discs(key, GetInstanceID(), Time.time).Count != 0;
        internal void ClaimDoor(string key, Vector3 spot, float r) => DoorClaims.Claim(key, GetInstanceID(), spot.x, spot.z, r, Time.time);
        internal List<(float x, float z, float r)> CasinoNeighbors() => LaunchOthers(StartOfRound.Instance);

        // Only these two flights may cross the building shell. The runner checks the entire landing body first.
        internal bool CasinoEntryJump(Vector3 from, Vector3 to, string reason)
        {
            var round = StartOfRound.Instance;
            if (!IsServer || !CanJumpCasino(from, to) || round == null || round.elevatorTransform == null
                || _sync == null || _hopper == null || Hopping || SlimeLaunch.IsLaunching(_sync)
                || Captured || IsFloating || IsAway || isEnemyDead) return false;

            float meters = Flat(from, to);
            float peak = Mathf.Clamp(0.3f * meters, 1.5f, 3f);
            if (Physics.Raycast(to + Vector3.up * 0.1f, Vector3.up, out var roof, 8f,
                round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                peak = Mathf.Min(peak, Mathf.Max(0f, roof.point.y - to.y - EquipmentDrop.BodyHeight(this)));
            // LaunchPath adds lift to the mean height at mid-flight.
            peak += Mathf.Abs(to.y - from.y) * 0.5f;
            _casinoClaim = true;
            _launchInward = false;
            _launchTo = to;
            _ladderStall.Reset();
            _stuck.NoteHop();
            _plan.HopStarted();
            NoteMove(from, to, DoorCross.Launch);
            SendLaunch(from, to, SuperJumpArc.Duration(meters), peak, 0f, false, false, default, default,
                ChargeFor(round, meters, false), reason, travel: true);
            return true;
        }

        private bool CasinoExitOnStall(Vector3 pos)
            => Kind == SlimeType.Casino && _mode == Mode.Returning && Casino != null && !Casino.Active
                && CasinoWatch.Inside(pos) && Casino.TryExitJump(pos);
    }

    internal sealed partial class CasinoRunner
    {
        private float _entryRetry;

        private void EnterByJump(CasinoDoor door, Vector3 pos)
        {
            // Wait outdoors while a landing is occupied. Walking toward it would send us into the columns again.
            if (!_hold) _goo.ScavHalt();
            _goo.CasinoJumpDoor = null;
            _hold = true;
            if (Time.time < _entryRetry) return;
            _entryRetry = Time.time + 2f;
            JumpDoor(door, pos, false);
        }

        internal bool TryExitJump(Vector3 pos)
        {
            var door = CasinoWatch.Door();
            return door != null && _goo.CanJumpCasino(pos, door.Outside) && JumpDoor(door, pos, true);
        }

        private bool JumpDoor(CasinoDoor door, Vector3 pos, bool exiting)
        {
            const string key = "casino-in";
            if (_goo.DoorBusy(key) || !BusinessGooAI.DoorTurns.MayEnter("casino", Time.time)) return false;
            float radius = EquipmentDrop.BodyRadius(_goo);
            var others = _goo.CasinoNeighbors();
            var center = exiting ? door.Outside : door.Center;
            var points = CasinoEntryLanding.Candidates((center.x, center.z), (door.NormalX, door.NormalZ), door.Width, exiting);
            var bags = new List<(float x, float z)>();
            foreach (var b in CasinoRunner.Bags) bags.Add((b.x, b.z));
            if (bags.Count == 0) bags.Add((door.Inside.x, door.Inside.z));
            var cells = exiting ? null : ReadFloorCells(door.Inside);
            var refusals = new SpotRefusals();
            float? Floor(float x, float z)
            {
                if (cells == null)
                {
                    var floor = GroundNear(new Vector3(x, center.y, z));
                    if (!floor.HasValue || Mathf.Abs(floor.Value.y - center.y) > 2f) return null;
                    var hit = FloorAt(new Vector3(x, floor.Value.y, z), floor.Value.y);
                    return hit.HasValue && Mathf.Abs(hit.Value.y - floor.Value.y) <= CasinoFloor.Tolerance ? hit.Value.y : null;
                }
                foreach (var cell in cells)
                {
                    float dx = cell.x - x, dz = cell.z - z;
                    if (dx * dx + dz * dz > 0.3f || Mathf.Abs(cell.y - door.Inside.y) > CasinoFloor.Tolerance) continue;
                    return CheckGround(_goo, x, z, cell.y, refusals, out var ground) ? ground.y : null;
                }
                return null;
            }
            bool Fits(float x, float y, float z)
            {
                var p = new Vector3(x, y, z);
                if (!_goo.CanJumpCasino(pos, p) || Occupied(_goo, p, radius)) return false;
                // CheckGround already checked the interior and the body for entries.
                return !exiting || (!CasinoWatch.Inside(p) && CasinoBodyFits(p, out _));
            }
            string reason = exiting ? "out of the casino, walk stalled" : "into the casino";
            if (!CasinoEntryLanding.ChooseWithBags(points, exiting ? null : door.Inside.y, radius, exiting ? null : bags,
                others, Floor, Fits, out var pick, out string line))
            {
                Log($"super jump {reason} refused ({line}{BlockerSuffix(refusals)}).");
                return false;
            }
            var target = new Vector3(pick.x, pick.y, pick.z);
            if (!_goo.CasinoEntryJump(pos, target, reason)) return false;
            _goo.ClaimDoor(key, target, radius);
            BusinessGooAI.DoorTurns.NoteEnter("casino", Time.time);
            Log($"super jump {reason} from {pos:F1} to {target:F1}, {Flat(pos, target):0.0} m ({line}).");
            return true;
        }
    }
}
