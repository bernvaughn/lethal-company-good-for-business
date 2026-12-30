using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A slime on its way to a goal goes around a dangerous monster instead of turning back.
    /// The rules are in <see cref="MonsterDetour"/>. This part reads the monsters and the nav mesh.
    /// </summary>
    public partial class BusinessGooAI
    {
        private static readonly MonsterTrack Tracks = new MonsterTrack();
        private static float _trackAt = -10f;

        private struct TripGateCache
        {
            public bool Valid;
            public Vector3 Goal;
            public float At;
            public DetourVerdict Verdict;
            public List<(float x, float z)> Threats;
            public bool KeepClearHold;
        }

        private TripGateCache _tripGate;
        private string _goAroundKey = "";

        /// <summary>The monsters that can hurt this slime, with what the track says about each.</summary>
        private List<TravelThreat> TravelThreats(out List<EnemyAI> enemies)
        {
            var result = new List<TravelThreat>();
            enemies = new List<EnemyAI>();
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return result;
            if (Time.time - _trackAt >= 0.5f)
            {
                _trackAt = Time.time;
                var alive = new HashSet<int>();
                foreach (var e in list)
                {
                    if (e == null || e.isEnemyDead) continue;
                    int id = e.GetInstanceID();
                    alive.Add(id);
                    Tracks.Sample(id, Time.time, Flat2(e.transform.position));
                }
                Tracks.Prune(alive);
            }
            var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
            var me = Flat2(transform.position);
            foreach (var e in list)
            {
                bool keep = IsKeepClear(e, sets);
                if (!keep && !IsThreat(e, sets)) continue;
                int id = e!.GetInstanceID();
                bool still = Tracks.Stationary(id, Time.time);
                result.Add(new TravelThreat
                {
                    Pos = Flat2(e.transform.position),
                    Stationary = still,
                    Chasing = !still && Tracks.Closing(id, Time.time, me),
                    Name = e.enemyType != null ? e.enemyType.enemyName : "monster",
                    KeepClear = keep,
                });
                enemies.Add(e);
            }
            // Fixed dangers: a bee hive and an active turret. They stand still and are gone around, never turned back from.
            var skipTurret = Kind == SlimeType.Porter && IsTooBig ? _porter?.HuntTurret : null;
            foreach (var z in DangerScan.Zones(Kind))
            {
                if (!z.Fixed) continue;
                if (skipTurret != null && DangerScan.IsZoneOf(z, skipTurret)) continue;
                // A turret is gone around at its fire range. A bee hive uses the keep-clear radius.
                result.Add(new TravelThreat { Pos = z.Pos, Stationary = true, Chasing = false, Name = z.Name, KeepClear = true, Radius = z.Forward.HasValue ? z.Range : 0f });
                enemies.Add(null!);
            }
            // A live landmine that the dropship delivered: a slime on a job goes around its blast range. Facility mines are left as they are.
            if ((Porter != null && Porter.Active) || (Scav != null && Scav.Active))
            {
                var eating = Porter?.HuntMineEating;
                foreach (var (disk, no) in DeliveredMines.Disks(EquipmentDrop.BodyRadius(this), eating))
                {
                    result.Add(new TravelThreat { Pos = (disk.X, disk.Z), Stationary = true, Chasing = false, Name = "delivered landmine", KeepClear = true, Radius = disk.Range });
                    enemies.Add(null!);
                }
            }
            return result;
        }

        private bool DetourWalkable((float x, float z) p)
        {
            var v = new Vector3(p.x, transform.position.y, p.z);
            if (!NavMesh.SamplePosition(v, out var hit, 3f, NavMesh.AllAreas)) return false;
            if (Flat(hit.position, v) > 1.5f) return false;
            if (GoodForBusinessAPI.IsWanderBlocked(hit.position)) return false;
            var round = StartOfRound.Instance;
            if (round == null || InFacility) return true;
            if (round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(hit.position)) return false;
            return ShipHullBox.Distance(round, hit.position) >= 1f;
        }

        private bool DetourLegOk((float x, float z) a, (float x, float z) b)
        {
            float y = transform.position.y;
            var va = new Vector3(a.x, y, a.z);
            var vb = new Vector3(b.x, y, b.z);
            if (!NavMesh.SamplePosition(va, out var ha, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(vb, out var hb, 3f, NavMesh.AllAreas)) return false;
            if (!NavMesh.Raycast(ha.position, hb.position, out _, NavMesh.AllAreas)) return true;
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete
                && PathLength(path) <= Vector3.Distance(ha.position, hb.position) * 1.5f + 0.5f;
        }

        private static float PathLength(NavMeshPath path)
        {
            float len = 0f;
            for (int i = 0; i + 1 < path.corners.Length; i++) len += Vector3.Distance(path.corners[i], path.corners[i + 1]);
            return len;
        }

        /// <summary>The verdict for a route that starts at the slime. Logs the go-around line once per monster and goal.</summary>
        private DetourVerdict AssessRoute(List<(float x, float z)> route, List<TravelThreat> threats, List<EnemyAI> enemies, Vector3 goal, out List<(float x, float z)>? detour)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var me = Flat2(transform.position);
            if (route.Count == 0 || Mathf.Abs(route[0].x - me.x) + Mathf.Abs(route[0].z - me.z) > 0.3f) route.Insert(0, me);
            if (route.Count > 0)
            {
                // A turret circle that holds the goal or the slime cannot be gone around: leave it out.
                var kept = MonsterDetour.KeepRelevant(threats, me, route[route.Count - 1]);
                if (kept.Count != threats.Count)
                {
                    var t2 = new List<TravelThreat>(); var e2 = new List<EnemyAI>();
                    foreach (var i in kept) { t2.Add(threats[i]); e2.Add(enemies[i]); }
                    threats = t2; enemies = e2;
                }
            }
            var v = MonsterDetour.Assess(route, threats, cfg.KeepClearMeters.Value, cfg.FleeMeters.Value, DetourWalkable, DetourLegOk, out detour, out int who, out float extra, cfg.BraveOnJobs.Value, cfg.AlwaysKeepClearMeters.Value);
            if (v == DetourVerdict.GoAround && who >= 0 && who < enemies.Count)
            {
                string key = (enemies[who] != null ? enemies[who].GetInstanceID().ToString() : threats[who].Name) + "@" + Mathf.RoundToInt(goal.x / 3f) + "," + Mathf.RoundToInt(goal.z / 3f);
                if (key != _goAroundKey)
                {
                    _goAroundKey = key;
                    if (cfg.BraveOnJobs.Value) Porter?.AddDetour(extra);
                    float dist = enemies[who] != null ? Vector3.Distance(enemies[who].transform.position, transform.position) : MonsterDistance(Flat2(transform.position), threats[who].Pos);
                    string line = threats[who].KeepClear
                        ? MonsterDetour.KeepClearLine(Kind.ToString(), threats[who].Name, dist, extra)
                        : MonsterDetour.GoAroundLine(Kind.ToString(), threats[who].Name, dist, extra);
                    ModLog.Debug(line);
                }
            }
            return v;
        }

        private DetourVerdict AssessTo(Vector3 goal, out List<(float x, float z)>? detour)
        {
            var threats = TravelThreats(out var enemies);
            return AssessRoute(PathCorners(transform.position, goal), threats, enemies, goal, out detour);
        }

        /// <summary>True when the slime travels to a goal (a trip, the facility, the door), so monsters are gone around, not turned back from.</summary>
        private bool TravelsToGoal(StartOfRound round)
        {
            if (Captured) return false;
            // A too-big slime goes around a monster only while its Porter or Scavenger job runs, and only with BraveOnJobs.
            if (IsTooBig) return GoodForBusinessPlugin.ModConfig.BraveOnJobs.Value && ((Porter != null && Porter.Active) || (Scav != null && Scav.Active));
            if (_mode == Mode.ToDoor || _mode == Mode.Inside) return true;
            var g = CurrentGoal(round, false);
            return g == WanderGoal.Facility || g == WanderGoal.Trip;
        }

        /// <summary>
        /// The monster distance and turn-back distance the trip checks use. For a travelling slime, a monster that can be gone around
        /// does not count (infinite distance); one that cannot does (distance 0, so the hold starts). The turn-back distance is KeepClearMeters.
        /// </summary>
        private void TripValues(StartOfRound round, bool homeNow, ref float monster, ref float turnBack)
        {
            if (homeNow || !TravelsToGoal(round)) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            turnBack = cfg.KeepClearMeters.Value;
            Vector3? goal = null;
            if (_plan.Mode != TravelMode.Resting && (_mode == Mode.ToDoor || _mode == Mode.Inside || InFacility)) goal = new Vector3(_plan.Goal.x, transform.position.y, _plan.Goal.z);
            else if (!InFacility && !(Porter != null && Porter.Active) && !(Scav != null && Scav.Active)) goal = TripOutDoor();
            if (!goal.HasValue) return; // no known goal: the nearest monster counts against the keep-clear distance
            var threats = TravelThreats(out var enemies);
            bool same = _tripGate.Valid && Vector3.Distance(_tripGate.Goal, goal.Value) <= 1.5f && Time.time - _tripGate.At < 1f && _tripGate.Threats.Count == threats.Count;
            if (same)
                for (int i = 0; i < threats.Count && same; i++)
                    if (Vector2.Distance(new Vector2(threats[i].Pos.x, threats[i].Pos.z), new Vector2(_tripGate.Threats[i].x, _tripGate.Threats[i].z)) > MonsterDetour.ReplanMeters) same = false;
            if (!same)
            {
                var v = threats.Count == 0 ? DetourVerdict.Clear : AssessRoute(PathCorners(transform.position, goal.Value), threats, enemies, goal.Value, out _);
                var pos = new List<(float x, float z)>();
                foreach (var t in threats) pos.Add(t.Pos);
                _tripGate = new TripGateCache { Valid = true, Goal = goal.Value, At = Time.time, Verdict = v, Threats = pos, KeepClearHold = v == DetourVerdict.Hold && threats.Exists(t => t.KeepClear) };
            }
            monster = _tripGate.Verdict == DetourVerdict.Hold || _tripGate.Verdict == DetourVerdict.Flee || monster < cfg.FleeMeters.Value ? 0f : float.PositiveInfinity;
        }

        /// <summary>The path bent round dangerous monsters, for a slime that travels to a goal. Any other path comes back as it is.</summary>
        private List<(float x, float z)> AvoidMonsters(StartOfRound round, List<(float x, float z)> corners, Vector3 goal)
        {
            if (Captured || corners.Count == 0) return corners;
            bool travels = TravelsToGoal(round);
            var threats = TravelThreats(out var enemies);
            if (!travels)
            {
                // A slime that does not travel to a goal still goes around a monster on the keep-clear list, never turns back for it.
                for (int i = threats.Count - 1; i >= 0; i--) if (!threats[i].KeepClear) { threats.RemoveAt(i); enemies.RemoveAt(i); }
            }
            if (threats.Count == 0) return corners;
            var route = new List<(float x, float z)>(corners);
            var v = AssessRoute(route, threats, enemies, goal, out var detour);
            if (v == DetourVerdict.GoAround && detour != null) return detour;
            if (v == DetourVerdict.Hold && threats.Exists(t => t.KeepClear)) return StopAtKeepClearEdge(corners, threats);
            return corners;
        }

        /// <summary>The route up to the edge of the first keep-clear circle it enters. The slime waits there. A slime inside stays where it is.</summary>
        private List<(float x, float z)> StopAtKeepClearEdge(List<(float x, float z)> corners, List<TravelThreat> threats)
        {
            float cfgR = Mathf.Max(GoodForBusinessPlugin.ModConfig.KeepClearMeters.Value, GoodForBusinessPlugin.ModConfig.AlwaysKeepClearMeters.Value);
            var result = new List<(float x, float z)> { corners[0] };
            for (int k = 0; k + 1 < corners.Count; k++)
            {
                var a = corners[k]; var b = corners[k + 1];
                for (int s = 1; s <= 20; s++)
                {
                    float t = s / 20f;
                    var p = (x: a.x + (b.x - a.x) * t, z: a.z + (b.z - a.z) * t);
                    foreach (var th in threats)
                        if (th.KeepClear && Mathf.Sqrt((p.x - th.Pos.x) * (p.x - th.Pos.x) + (p.z - th.Pos.z) * (p.z - th.Pos.z)) < (th.Radius > 0f ? th.Radius : cfgR)) return result;
                    result.Add(p);
                }
            }
            return result;
        }

        /// <summary>The keep-clear circles of the listed monsters on the map, for the launch spot filter.</summary>
        private List<((float x, float z) c, float r)> KeepClearCircles()
        {
            var circles = new List<((float x, float z) c, float r)>();
            // A launch on a job does not land in a live delivered landmine's blast range.
            if ((Porter != null && Porter.Active) || (Scav != null && Scav.Active))
                foreach (var (disk, _) in DeliveredMines.Disks(EquipmentDrop.BodyRadius(this), Porter?.HuntMineEating))
                    circles.Add(((disk.X, disk.Z), disk.Range));
            var list = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            if (list == null) return circles;
            var sets = new ThreatSets(GoodForBusinessPlugin.ModConfig);
            float r = Mathf.Max(GoodForBusinessPlugin.ModConfig.KeepClearMeters.Value, GoodForBusinessPlugin.ModConfig.AlwaysKeepClearMeters.Value);
            foreach (var e in list)
                if (IsKeepClear(e, sets)) circles.Add((Flat2(e!.transform.position), r));
            return circles;
        }

        /// <summary>True when the point is inside a danger zone this slime keeps clear of: a listed monster, a hive or a turret's front.</summary>
        private bool InKeepClearCircle(Vector3 p) => !DangerZones.Safe(DangerScan.Zones(Kind), (p.x, p.z), 0f);
    }
}
