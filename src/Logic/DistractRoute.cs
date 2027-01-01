using System;
using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>A monster as the Distraction Slime rules see it. Flat ground position, no game types.</summary>
    public struct DistractMonster
    {
        public string? Name;
        public bool Alive;
        public bool Outside;
        public (float x, float z) Pos;
        /// <summary>Height. The range gate is 3D, so a monster deep in the facility is far even when its flat position is near.</summary>
        public float Y;
        /// <summary>The monster has a player as its target.</summary>
        public bool Chasing;
        /// <summary>The monster's walking speed (agent speed). The start distance scales with it.</summary>
        public float Speed;
        /// <summary>Null when the monster has no anger state. False means calm: it is not a target.</summary>
        public bool? Angry;
        /// <summary>The monster menaces a player before it attacks (a hawk near a player, a fox staring at one). It counts as a threat like a chase.</summary>
        public bool Menaces;
        /// <summary>Threat group id, 1 or more. 0 means the monster is its own group. One slime leads one group.</summary>
        public int Group;
        /// <summary>Seconds left of the shared wait after a failed lure on this monster. 0 for none.</summary>
        public float WaitSeconds;
    }

    /// <summary>Another Distraction Slime, as the far pick sees it.</summary>
    public struct DistractPeer
    {
        public (float x, float z) Pos;
        /// <summary>How far this slime reaches a threat.</summary>
        public float Reach;
        /// <summary>It already leads a monster.</summary>
        public bool Leading;
        /// <summary>It guards a turret that fired in the last 30 s. It leaves that only for a player under attack.</summary>
        public bool GuardingFired;
    }

    /// <summary>Why a monster is not drawn.</summary>
    public enum DistractSkip { None, Dead, NotDrawn, Calm, OtherSide, TooFar, NoThreat, Led, OtherSlime, FarFromCrew, Waiting }

    /// <summary>What the slime does on one plan tick, and why. Text() is the log reason.</summary>
    public enum DistractMove { Safe, LeastBad, HoldAndCall, HoldClear, HoldQuiet }

    /// <summary>Counts the moves of one landing for the take-off summary.</summary>
    public class DistractTally
    {
        public static readonly DistractTally Landing = new DistractTally();
        private readonly int[] _n = new int[5];
        public void Add(DistractMove m) => _n[(int)m]++;
        public int Count(DistractMove m) => _n[(int)m];
        public int Total { get { int t = 0; foreach (var n in _n) t += n; return t; } }
        public void Reset() { for (int i = 0; i < _n.Length; i++) _n[i] = 0; }
        public string Summary()
            => $"Distraction Slime moves this landing: safe {Count(DistractMove.Safe)}, least bad {Count(DistractMove.LeastBad)}, holding and calling {Count(DistractMove.HoldAndCall)}, holding (monster clear) {Count(DistractMove.HoldClear)}, holding quiet {Count(DistractMove.HoldQuiet)}.";
    }

    /// <summary>Pure rules for the Distraction Slime. It never leads a monster toward a player.</summary>
    public static class DistractRoute
    {
        public const float DogHoldSeconds = 2.5f;
        public const float GiantHoldSeconds = 3f;
        public const float KnockBackMeters = 3.5f;
        /// <summary>After a release, the slime cannot be grabbed again for this long.</summary>
        public const float GraceSeconds = 3f;
        /// <summary>A hop goal is never this close to a player.</summary>
        public const float SafeMeters = 12f;
        /// <summary>How far out the hop goals are from the slime.</summary>
        public const float HopRing = 8f;
        /// <summary>A drawn monster is let go beyond NoticeMeters times this. The gap between draw and release stops flicker.</summary>
        public const float ReleaseFactor = 1.5f;

        public static string Text(this DistractMove m)
        {
            switch (m)
            {
                case DistractMove.Safe: return "safe";
                case DistractMove.LeastBad: return "least bad";
                case DistractMove.HoldAndCall: return "holding and calling";
                case DistractMove.HoldClear: return "holding, monster clear";
                default: return "holding quiet, no candidate";
            }
        }

        public static float Dist3((float x, float z) a, float ay, (float x, float z) b, float by)
        {
            float d = Dist(a, b), dy = ay - by;
            return (float)Math.Sqrt(d * d + dy * dy);
        }

        public static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Distance to the nearest player or the ship. Infinity when there are none.</summary>
        public static float CrewDistance((float x, float z) p, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship)
        {
            float best = float.PositiveInfinity;
            foreach (var pl in players) best = Math.Min(best, Dist(p, pl));
            if (ship.HasValue) best = Math.Min(best, Dist(p, ship.Value));
            return best;
        }

        /// <summary>True when a Distraction Slime draws this monster: it is not on the never list (NeverDistracts plus the not-hostile creatures).</summary>
        public static bool Draws(string? name, ISet<string> never)
            => SlimeCombat.Attacks(name, SlimeType.Distraction, never);

        /// <summary>Why the slime does not draw this monster, or None. Range is slime to monster in 3D, chasing or not.</summary>
        public static DistractSkip Skip(DistractMonster m, (float x, float z) slime, float slimeY, bool slimeOutside, float noticeMeters, ISet<string> never)
        {
            if (!m.Alive) return DistractSkip.Dead;
            if (!Draws(m.Name, never)) return DistractSkip.NotDrawn;
            if (m.Angry == false) return DistractSkip.Calm;
            if (m.Outside != slimeOutside) return DistractSkip.OtherSide;
            if (Dist3(slime, slimeY, m.Pos, m.Y) > noticeMeters) return DistractSkip.TooFar;
            return DistractSkip.None;
        }

        /// <summary>True when a led monster is let go: it is on the other side of the facility door, or beyond ReleaseFactor x noticeMeters.</summary>
        public static bool ShouldRelease((float x, float z) slime, float slimeY, bool slimeOutside, DistractMonster m, float noticeMeters)
            => m.Outside != slimeOutside || Dist3(slime, slimeY, m.Pos, m.Y) > noticeMeters * ReleaseFactor;

        /// <summary>
        /// The drawn monster within noticeMeters of the slime, on the slime's side of the facility door.
        /// A monster is drawn only when a chase is on or it is within DistractStart.StartMeters of a player (else NoThreat).
        /// A monster that chases a player wins over a calm one. Then the one nearest the crew wins. Returns the index, or -1.
        /// Skip reasons for the others go to skips when given.
        /// </summary>
        public static int PickTarget(IReadOnlyList<DistractMonster> monsters, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, (float x, float z) slime, float slimeY, bool slimeOutside, float noticeMeters, ISet<string> never, List<(int index, DistractSkip why)>? skips = null, float jumpReach = 0f, ISet<int>? ledGroups = null, IReadOnlyList<DistractPeer>? peers = null)
        {
            int best = -1;
            float bestDist = float.PositiveInfinity;
            int bestRank = -1;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                var why = Skip(m, slime, slimeY, slimeOutside, noticeMeters, never);
                bool far = false;
                if (why == DistractSkip.TooFar && (m.Chasing || m.Menaces) && Dist(slime, m.Pos) <= jumpReach && jumpReach > 0f)
                {
                    if (m.Chasing && !m.Menaces && DistractStart.FarFromCrew(NearestPlayer(m.Pos, players), m.Speed, noticeMeters)) why = DistractSkip.FarFromCrew;
                    else { why = DistractSkip.None; far = true; }
                }
                if (why == DistractSkip.None && m.Group > 0 && ledGroups != null && ledGroups.Contains(m.Group)) why = DistractSkip.Led;
                if (why == DistractSkip.None && far && peers != null && NearestFreeTakes(slime, peers, m)) why = DistractSkip.OtherSlime;
                if (why == DistractSkip.None && !DistractStart.Triggers(m.Chasing || m.Menaces, NearestPlayer(m.Pos, players), m.Speed, noticeMeters)) why = DistractSkip.NoThreat;
                if (why == DistractSkip.None && m.WaitSeconds > 0f) why = DistractSkip.Waiting;
                if (why != DistractSkip.None) { skips?.Add((i, why)); continue; }
                float d = CrewDistance(m.Pos, players, ship);
                int rank = m.Chasing ? 2 : m.Menaces ? 1 : 0;
                if (best >= 0 && (rank < bestRank || rank == bestRank && d >= bestDist)) continue;
                best = i;
                bestDist = d;
                bestRank = rank;
            }
            return best;
        }

        /// <summary>
        /// True when another slime takes this far monster: a peer that is free, reaches it, and is nearer than this slime.
        /// A peer guarding a turret that fired recently is free only for a monster that chases (attacks) a player.
        /// </summary>
        public static bool NearestFreeTakes((float x, float z) me, IReadOnlyList<DistractPeer> peers, DistractMonster m)
        {
            float mine = Dist(me, m.Pos);
            foreach (var p in peers)
            {
                if (p.Leading || p.GuardingFired && !m.Chasing) continue;
                float d = Dist(p.Pos, m.Pos);
                if (d <= p.Reach && d < mine) return true;
            }
            return false;
        }

        /// <summary>Flat distance to the nearest player. Infinity when there are none.</summary>
        public static float NearestPlayer((float x, float z) p, IReadOnlyList<(float x, float z)> players)
        {
            float best = float.PositiveInfinity;
            foreach (var pl in players) best = Math.Min(best, Dist(p, pl));
            return best;
        }

        /// <summary>True when the slime should leave a calm monster for one that chases a player.</summary>
        public static bool ShouldSwitch(bool currentChasing, bool candidateChasing) => !currentChasing && candidateChasing;

        /// <summary>
        /// True when the slime may pull the monster off its path. Like CanLure, except a player near the monster who is
        /// farther from the slime than the monster is does not block: the monster already stands between them.
        /// The slime must be within noticeMeters of the monster and safeMeters from every player and the ship.
        /// </summary>
        public static bool CanRedirect((float x, float z) slime, (float x, float z) monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, float noticeMeters, float safeMeters)
        {
            if (Dist(slime, monster) > noticeMeters) return false;
            if (CrewDistance(slime, players, ship) < safeMeters) return false;
            float monsterToSlime = Dist(monster, slime);
            foreach (var pl in players)
            {
                if (Dist(pl, monster) < safeMeters && Dist(pl, slime) > monsterToSlime) continue;
                if (SegmentDistance(pl, monster, slime) < safeMeters) return false;
            }
            return true;
        }

        /// <summary>Shortest distance from a point to the segment a-b.</summary>
        public static float SegmentDistance((float x, float z) p, (float x, float z) a, (float x, float z) b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len2 = dx * dx + dz * dz;
            float t = len2 <= 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.x - a.x) * dx + (p.z - a.z) * dz) / len2));
            return Dist(p, (a.x + t * dx, a.z + t * dz));
        }

        /// <summary>True when the spot is a safe place to hop to. It is never nearer a player, nor within safeMeters of one, nor nearer the ship, and the monster does not pass a player on its way.</summary>
        public static bool IsSafeHop((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, (float x, float z) spot, float safeMeters)
        {
            foreach (var pl in players)
            {
                float d = Dist(spot, pl);
                if (d < Dist(slime, pl)) return false;
                if (d < safeMeters) return false;
                if (monster.HasValue && SegmentDistance(pl, monster.Value, spot) < safeMeters) return false;
            }
            if (ship.HasValue && Dist(spot, ship.Value) < Dist(slime, ship.Value)) return false;
            // During a lure the slime is never nearer the crew than the monster it leads.
            if (monster.HasValue && CrewDistance(spot, players, ship) < CrewDistance(monster.Value, players, ship)) return false;
            return true;
        }

        /// <summary>
        /// The safe candidate that is farthest from the nearest player or the ship. Returns false when none is safe: ChooseMove then picks a least bad hop or a hold.
        /// </summary>
        public static bool PickAwayHop((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, IReadOnlyList<(float x, float z)> candidates, float safeMeters, out (float x, float z) spot)
        {
            spot = default;
            float best = float.NegativeInfinity;
            bool found = false;
            foreach (var c in candidates)
            {
                if (!IsSafeHop(slime, monster, players, ship, c, safeMeters)) continue;
                float score = CrewDistance(c, players, ship);
                if (score > best) { best = score; spot = c; found = true; }
            }
            return found;
        }

        /// <summary>
        /// True when a too-big slime may keep calling from where it stands: the monster is nearer the slime than any player,
        /// and its straight line to the slime passes no player within safeMeters. A too-big slime cannot be killed by what it draws.
        /// </summary>
        public static bool CanCallFromHere((float x, float z) slime, (float x, float z) monster, IReadOnlyList<(float x, float z)> players, bool tooBig, float safeMeters)
        {
            if (!tooBig) return false;
            float d = Dist(monster, slime);
            foreach (var pl in players)
            {
                if (Dist(monster, pl) <= d) return false;
                if (SegmentDistance(pl, monster, slime) < safeMeters) return false;
            }
            return true;
        }

        /// <summary>
        /// The candidate that is farthest from every player and the ship door, and does not move toward the monster's line to the nearest player.
        /// Returns false when every candidate does.
        /// </summary>
        public static bool PickLeastBad((float x, float z) slime, (float x, float z) monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? shipDoor, IReadOnlyList<(float x, float z)> candidates, out (float x, float z) spot)
        {
            spot = default;
            bool havePlayer = false;
            (float x, float z) near = default;
            float nd = float.PositiveInfinity;
            foreach (var pl in players)
            {
                float d = Dist(pl, monster);
                if (d < nd) { nd = d; near = pl; havePlayer = true; }
            }
            float here = havePlayer ? SegmentDistance(slime, monster, near) : 0f;
            float best = float.NegativeInfinity, bestFromMonster = 0f;
            bool found = false;
            float monsterCrew = CrewDistance(monster, players, shipDoor);
            foreach (var c in candidates)
            {
                if (CrewDistance(c, players, shipDoor) < monsterCrew) continue; // never nearer the crew or ship than the monster
                if (havePlayer && SegmentDistance(c, monster, near) < here) continue;
                float score = CrewDistance(c, players, shipDoor), fm = Dist(c, monster);
                if (score > best || score == best && fm > bestFromMonster) { best = score; bestFromMonster = fm; spot = c; found = true; }
            }
            return found;
        }

        /// <summary>
        /// The slime's move while it leads a monster. A safe hop first. Else a too-big slime holds and calls when it may.
        /// Else it holds when the monster is at least safeMeters from every player. Else the least bad hop. Never a freeze while the monster is coming.
        /// Without a monster: a safe hop, or a quiet hold.
        /// </summary>
        public static DistractMove ChooseMove((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? shipDoor, IReadOnlyList<(float x, float z)> candidates, float safeMeters, bool tooBig, out (float x, float z) spot)
        {
            if (PickAwayHop(slime, monster, players, shipDoor, candidates, safeMeters, out spot)) return DistractMove.Safe;
            if (!monster.HasValue) return DistractMove.HoldQuiet;
            var mp = monster.Value;
            if (CanCallFromHere(slime, mp, players, tooBig, safeMeters)) return DistractMove.HoldAndCall;
            bool clear = true;
            foreach (var pl in players) if (Dist(pl, mp) < safeMeters) { clear = false; break; }
            if (clear) return DistractMove.HoldClear;
            if (PickLeastBad(slime, mp, players, shipDoor, candidates, out spot)) return DistractMove.LeastBad;
            return DistractMove.HoldQuiet;
        }

        /// <summary>
        /// True when the slime may draw the monster to itself: it is at least safeMeters from every player and the ship,
        /// and the monster's straight line to it passes no player within safeMeters. Otherwise the slime stays quiet,
        /// so a call never pulls a monster toward the crew.
        /// </summary>
        public static bool CanLure((float x, float z) slime, (float x, float z)? monster, IReadOnlyList<(float x, float z)> players, (float x, float z)? ship, float safeMeters)
        {
            if (CrewDistance(slime, players, ship) < safeMeters) return false;
            if (monster.HasValue)
                foreach (var pl in players)
                    if (SegmentDistance(pl, monster.Value, slime) < safeMeters) return false;
            return true;
        }

        /// <summary>Seconds a too-big slime stays held by this monster.</summary>
        public static float HoldSeconds(string? monsterName)
            => string.Equals(monsterName, "ForestGiant", StringComparison.OrdinalIgnoreCase) ? GiantHoldSeconds : DogHoldSeconds;
    }

    /// <summary>
    /// Counts the owner frames in which the monster's own AI replaced the destination we set. After WatchSeconds of draw,
    /// when more than half of the frames were replaced, it reports once that the monster cannot be redirected.
    /// </summary>
    public class RedirectWatch
    {
        public const float WatchSeconds = 3f;
        private float _start = -1f;
        private int _frames, _replaced;
        private bool _reported;

        /// <summary>Feed one owner frame. Returns true once, when the monster is judged not redirectable.</summary>
        public bool Frame(float now, bool replaced)
        {
            if (_reported) return false;
            if (_start < 0f) _start = now;
            _frames++;
            if (replaced) _replaced++;
            if (now - _start < WatchSeconds) return false;
            bool bad = _replaced * 2 > _frames;
            Reset(); // judge the next window on its own frames
            if (bad) { _reported = true; return true; }
            return false;
        }

        /// <summary>Start over for a new monster or a new draw. Clears the one-time report too.</summary>
        public void Reset() { _start = -1f; _frames = 0; _replaced = 0; }
        public void ResetAll() { Reset(); _reported = false; }
    }
}
