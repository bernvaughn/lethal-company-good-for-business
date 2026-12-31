using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Pulls every free slime on the ship out through the door when the crew is fired. It follows the vanilla flag
    /// suckingPlayersOutOfShip, which turns on at the same moment on every peer. The path depends only on time and
    /// the NetworkObjectId, so all players see the same motion. The existing ship reset removes the slimes.
    /// </summary>
    public class SlimeEjection : MonoBehaviour
    {
        private class Entry
        {
            public SlimeNetworkSync Sync = null!;
            public BusinessGooAI? Goo;
            public Vector3 Start;
            public bool Inside;
            public int Seed;
            public float Radius;
            public EjectionPath.Lane Lane;
        }

        private static readonly List<Entry> Active = new List<Entry>();
        private static readonly HashSet<SlimeNetworkSync> Members = new HashSet<SlimeNetworkSync>();
        private static StartOfRound? _round;
        private static bool _wasSucking;
        private static float _startTime;
        private static bool _wasFiring;
        private static float _firingStart;

        /// <summary>True from the fired alarm until the ship resets. The host keeps ship slimes scared.</summary>
        public static bool FiredFearActive { get; private set; }

        /// <summary>True while this slime is flying out. The hop, AI and float code stand still.</summary>
        public static bool IsEjecting(SlimeNetworkSync? sync) => sync != null && Members.Contains(sync);

        public static void Clear()
        {
            Active.Clear();
            Members.Clear();
            _wasSucking = false;
            _wasFiring = false;
            FiredFearActive = false;
        }

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("ejection");
            try
            {
                var round = StartOfRound.Instance;
                if (round != _round)
                {
                    Clear();
                    _round = round;
                }
                if (round == null) return;
                bool firing = round.firingPlayersCutsceneRunning;
                if (firing && !_wasFiring) _firingStart = Time.time;
                _wasFiring = firing;
                bool sucking = round.suckingPlayersOutOfShip;
                bool fear = SlimeEmotions.FiredScared(firing, sucking, Time.time - _firingStart);
                if (fear && !FiredFearActive && ModLog.DebugOn)
                    ModLog.Debug("Fired: slimes scared");
                FiredFearActive = fear || Active.Count > 0;
                if (sucking && !_wasSucking) Begin(round);
                _wasSucking = sucking;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("Entry.Update", faultEx);
            }
        }

        private static void Begin(StartOfRound round)
        {
            Active.Clear();
            Members.Clear();
            _startTime = Time.time;
            int baby = 0, grown = 0, tooBig = 0;
            foreach (var sync in SlimeNetworkSync.All)
            {
                if (sync == null || !sync.IsSpawned || sync.IsCaptured) continue;
                var item = sync.GetComponent<GrabbableObject>();
                if (item != null && (item.isHeld || item.isHeldByEnemy)) continue;
                if (round.elevatorTransform == null || sync.transform.parent != round.elevatorTransform) continue;
                var goo = sync.Goo;
                var pos = sync.transform.position;
                bool inside = round.shipInnerRoomBounds != null && ShipClearance.InShip(pos);
                int stage = goo != null ? goo.SizeStage.Value : 0;
                float radius = SizeConfig.WorldRadius(stage, sync.PersonalSize);
                Active.Add(new Entry { Sync = sync, Goo = goo, Start = pos, Inside = inside, Seed = (int)sync.NetworkObjectId, Radius = radius });
                Members.Add(sync);
                if (item != null) { item.grabbable = false; baby++; }
                else if (goo != null && goo.IsTooBig) tooBig++;
                else grown++;
            }
            Active.Sort((a, b) => a.Sync.NetworkObjectId.CompareTo(b.Sync.NetworkObjectId));
            float maxRadius = 0f;
            foreach (var e in Active) maxRadius = Mathf.Max(maxRadius, e.Radius);
            for (int i = 0; i < Active.Count; i++)
                Active[i].Lane = EjectionPath.Plan(i, Active.Count, Active[i].Seed, maxRadius, !Active[i].Inside);
            if (ModLog.DebugOn)
                ModLog.Debug($"Ejecting {Active.Count} slimes ({baby} baby, {grown} grown, {tooBig} too-big), stagger {EjectionPath.Step(Active.Count) * Active.Count:0.0}s, cone {EjectionPath.ConeDegrees:0} deg");
        }

        private void LateUpdate()
        {
            using var frameTimer = FrameWatch.Time("ejection late");
            try
            {
                if (Active.Count == 0) return;
                var round = StartOfRound.Instance;
                if (round == null || round.shipDoorNode == null || round.middleOfSpaceNode == null) return;
                float t = Time.time - _startTime;
                var door = ToTuple(round.shipDoorNode.position);
                var space = ToTuple(round.middleOfSpaceNode.position);
                for (int i = Active.Count - 1; i >= 0; i--)
                {
                    var e = Active[i];
                    if (e.Sync == null || !e.Sync.IsSpawned)
                    {
                        if (e.Sync != null) Members.Remove(e.Sync);
                        Active.RemoveAt(i);
                        continue;
                    }
                    var p = EjectionPath.Position(ToTuple(e.Start), door, space, e.Inside, t, e.Lane);
                    var r = EjectionPath.Tumble(t, e.Lane);
                    var tr = e.Sync.transform;
                    tr.position = new Vector3(p.x, p.y, p.z);
                    tr.rotation = Quaternion.Euler(r.x, r.y, r.z);
                    if (e.Goo != null && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                        e.Goo.serverPosition = tr.position;
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("Entry.LateUpdate", faultEx);
            }
        }

        private static (float x, float y, float z) ToTuple(Vector3 v) => (v.x, v.y, v.z);
    }
}
