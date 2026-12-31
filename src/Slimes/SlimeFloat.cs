using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Keeps a resting slime at the water surface on every peer. A grown slime moves its transform.
    /// A baby item moves its floor target, so a dropped baby stops at the surface.
    /// </summary>
    public class SlimeFloat : MonoBehaviour
    {
        private const float Interval = 0.2f;
        private const float RayUp = 1f;
        private const float RayReach = 80f;

        private GrabbableObject? _item;
        private SlimeHopper? _hopper;
        private SlimeNetworkSync? _sync;
        private float _next;
        private float _goalWorldY;
        private bool _hasGoal;
        private bool _lifted;

        private void Awake()
        {
            _item = GetComponent<GrabbableObject>();
            _hopper = GetComponent<SlimeHopper>();
            _sync = GetComponent<SlimeNetworkSync>();
        }

        private float Scale => _sync != null && _sync.Grown.Value ? SizeConfig.DrawScale(_sync.Goo != null ? _sync.Goo.SizeStage.Value : 0, _sync.PersonalSize) : SlimeBody.BabyBoost * BabySizeRules.Sanitize(Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.BabySize));

        private bool Skip(StartOfRound round)
        {
            if (transform.parent == null || SlimeEjection.IsEjecting(_sync) || SlimeLaunch.IsLaunching(_sync) || BusinessGooAI.SyncIsFloating(_sync)) return true;
            if (_hopper != null && _hopper.IsHopping) return true;
            if (_sync != null && _sync.IsCaptured) return true;
            if (_item != null && (_item.isHeld || _item.isHeldByEnemy)) return true;
            if (round.shipIsLeaving || (!round.inShipPhase && !round.shipHasLanded)) return true;
            return false;
        }

        private bool GroundBelow(Vector3 world, out float y)
        {
            y = 0f;
            var hits = Physics.RaycastAll(world + Vector3.up * RayUp, Vector3.down, RayReach, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform) || h.distance >= best) continue;
                best = h.distance;
                y = h.point.y;
            }
            return best < float.MaxValue;
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("float");
            try
            {
                var round = StartOfRound.Instance;
                if (round == null || Skip(round)) { _hasGoal = false; return; }
                if (Time.time >= _next)
                {
                    _next = Time.time + Interval + Random.value * 0.05f;
                    _hasGoal = ComputeGoal();
                }
                if (!_hasGoal) return;
                if (_item != null) FollowItem(); else FollowGrown();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeFloat.Update", faultEx);
            }
        }

        private bool ComputeGoal()
        {
            var basePos = _item != null ? transform.parent.TransformPoint(_item.targetFloorPosition) : transform.position;
            if (!GroundBelow(basePos, out float ground)) return false;
            float offset = _item != null ? _item.itemProperties.verticalOffset : 0f;
            float support = WaterSurface.SupportY(basePos, ground, Scale);
            _goalWorldY = support + offset;
            bool inWater = support > ground + 0.001f;
            // Out of water, touch the slime only to settle it back after water lifted it.
            if (!inWater && !_lifted) return false;
            _lifted = inWater;
            return true;
        }

        private void FollowGrown()
        {
            float y = SlimeBuoyancy.Step(transform.position.y, _goalWorldY, SlimeBuoyancy.RiseSpeed, Time.deltaTime);
            if (Mathf.Approximately(y, transform.position.y)) return;
            var p = transform.position;
            p.y = y;
            transform.position = p;
            var ai = GetComponent<EnemyAI>();
            if (ai != null) ai.serverPosition = p;
        }

        private void FollowItem()
        {
            var parent = transform.parent;
            var target = parent.TransformPoint(_item!.targetFloorPosition);
            float y = SlimeBuoyancy.Step(target.y, _goalWorldY, SlimeBuoyancy.RiseSpeed, Time.deltaTime);
            if (Mathf.Approximately(y, target.y)) return;
            target.y = y;
            var local = parent.InverseTransformPoint(target);
            _item.targetFloorPosition = local;
            if (_item.fallTime >= 1f)
            {
                _item.startFallingPosition = local;
                transform.localPosition = local;
            }
        }
    }
}
