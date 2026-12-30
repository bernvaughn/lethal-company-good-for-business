using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The one spot rule for the landing plan and the roof retry. Checks run from cheap to costly: hull, door lane, ground, structure and
    /// danger, body, then the walk checks (skipped in the probe-only pass). The results of one landing stay in static caches, so a
    /// later slice or retry pays only for new ground. A result the budget cut short is never kept.
    /// </summary>
    internal sealed class LandingSpotCheck
    {
        private static int _cacheFor;
        private static readonly Dictionary<(float, float), (bool ok, Vector3 p)> _ground = new Dictionary<(float, float), (bool ok, Vector3 p)>();
        private static readonly Dictionary<(float, float), bool> _walk = new Dictionary<(float, float), bool>();
        private static readonly Dictionary<(float, float, float), bool> _body = new Dictionary<(float, float, float), bool>();
        /// <summary>Refusals already counted, so a replay of the search does not count a point twice.</summary>
        private static readonly HashSet<(float, float, float, int)> _counted = new HashSet<(float, float, float, int)>();

        /// <summary>Keeps the results of one landing for all its slices and retries. Keys are ship-local.</summary>
        public static void EnsureFor(int id)
        {
            if (_cacheFor == id) return;
            Clear(id);
        }

        public static void Clear(int id)
        {
            _cacheFor = id;
            _ground.Clear(); _walk.Clear(); _body.Clear(); _counted.Clear();
        }

        /// <summary>Forgets the points that had no ground, so ground that has loaded since is found. Other results stay.</summary>
        public static void ForgetNoGround()
        {
            var drop = new List<(float, float)>();
            foreach (var kv in _ground) if (!kv.Value.ok && kv.Value.p == default) drop.Add(kv.Key);
            foreach (var k in drop) { _ground.Remove(k); _counted.RemoveWhere(x => x.Item1 == k.Item1 && x.Item2 == k.Item2 && x.Item4 == (int)SpotRefusal.NoGround); }
        }

        private readonly StartOfRound _round;
        private readonly BusinessGooAI _lead;
        private readonly float _groundY, _scale;
        private readonly bool _haveOrigin;
        private readonly Vector3 _origin;
        private readonly (float x, float z) _hmin, _hmax, _lf, _lane;
        private readonly List<DangerZone> _dangers;
        private readonly RoofTally _tally;
        private readonly LaunchSearchBudget _queries = BusinessGooAI.SearchBudget;
        private readonly NavMeshPath _path = new NavMeshPath();
        private readonly HashSet<(float, float)> _tried = new HashSet<(float, float)>();

        public LandingSpotCheck(StartOfRound round, BusinessGooAI lead, float groundY, bool haveOrigin, Vector3 origin, float scale,
            (float x, float z) hmin, (float x, float z) hmax, (float x, float z) lf, (float x, float z) lane, List<DangerZone> dangers, RoofTally tally)
        {
            _round = round; _lead = lead; _groundY = groundY; _haveOrigin = haveOrigin; _origin = origin; _scale = scale;
            _hmin = hmin; _hmax = hmax; _lf = lf; _lane = lane; _dangers = dangers; _tally = tally;
        }

        /// <summary>Distinct points this check looked at.</summary>
        public int Points => _tried.Count;

        /// <summary>The ground point under a candidate the check accepted (call after <see cref="Valid"/> returned true).</summary>
        public Vector3 GroundOf((float x, float z) c) => _ground[c].p;

        private bool Refuse(SpotRefusal why, (float x, float z) c, float r)
        {
            if (_counted.Add((c.x, c.z, r, (int)why))) _tally.Add(why);
            return false;
        }

        public bool Valid((float x, float z) c, float r, bool probeOnly)
        {
            _tried.Add(c);
            if (ShipHull.Distance(c, _hmin, _hmax) < r + 2f) return Refuse(SpotRefusal.Hull, c, r); // clear of the ship's landing path
            if (DoorLane.Blocks(c, _lf, _lane, r)) return Refuse(SpotRefusal.DoorLane, c, r);
            if (!_ground.TryGetValue(c, out var hit))
            {
                hit = Ground(c);
                if (_queries.Exhausted) return false; // cut short: not kept
                _ground[c] = hit;
            }
            if (!hit.ok) return false;
            if (ForeignStructures.Blocks(hit.p, r)) return Refuse(SpotRefusal.Structure, c, r);
            if (_dangers.Count > 0 && !DangerZones.Safe(_dangers, (hit.p.x, hit.p.z), r)) return Refuse(SpotRefusal.Danger, c, r);
            if (BodyRefused(c, hit.p, r)) return false;
            if (probeOnly) return true; // real ground, dry, not blocked: the walk checks are skipped
            if (!_walk.TryGetValue(c, out bool walk))
            {
                walk = Walk(c, hit.p);
                if (_queries.Exhausted) return false;
                _walk[c] = walk;
            }
            return walk;
        }

        private bool BodyRefused((float x, float z) c, Vector3 p, float r)
        {
            var key = (c.x, c.z, r);
            if (_body.TryGetValue(key, out bool blocked)) return blocked;
            if (!_queries.Charge(LaunchSearchBudget.BodyClearCost)) return true;
            blocked = _lead.BodyBlockedAtRadius(p, r, out var by);
            if (blocked) _tally.AddSolid(by);
            _body[key] = blocked;
            return blocked;
        }

        /// <summary>Ground at a ship-local candidate, at the landed height: walkable, dry, not blocked.</summary>
        private (bool ok, Vector3 p) Ground((float x, float z) c)
        {
            const float r0 = 0f;
            var w = LandedShipPose.ToWorld(_round, new Vector3(c.x, 0f, c.z));
            w.y = _groundY;
            if (!_queries.Charge(LaunchSearchBudget.SampleCost)) return (false, default);
            if (!ProbedGround.Sample(w, 6f, out var p)) { Refuse(SpotRefusal.NoGround, c, r0); return (false, default); }
            if (!_queries.Charge(2)) return (false, default); // floor and water
            p = LandingLaunchHost.SnapToFloor(_round, p);
            if (GoodForBusinessAPI.IsWanderBlocked(p)) { Refuse(SpotRefusal.Blocked, c, r0); return (false, p); }
            if (WaterSurface.TryFind(p, p.y, out _)) { Refuse(SpotRefusal.Water, c, r0); return (false, p); }
            return (true, p);
        }

        /// <summary>Joined to the ship's ground by a nav path, and the hop's own floor test.</summary>
        private bool Walk((float x, float z) c, Vector3 p)
        {
            if (_haveOrigin && !_queries.Charge(LaunchSearchBudget.PathCost)) return false;
            if (_haveOrigin && !(NavMesh.CalculatePath(_origin, p, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete)) { Refuse(SpotRefusal.NoNavPath, c, 0f); return false; }
            if (!HopFloorProbe.Passes(_round, p, _scale, null, "too big", out _, _queries)) { Refuse(SpotRefusal.HopNoStartFloor, c, 0f); return false; }
            return true;
        }
    }
}
