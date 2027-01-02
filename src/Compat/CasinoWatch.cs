using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>A casino game that a slime can watch: its name and where it stands.</summary>
    internal struct CasinoGame
    {
        public string Name;
        public Vector3 Pos;
        public Transform? Root;
        /// <summary>The spot is known to be in the hall in front of the game. Touring takes it without the roof test.</summary>
        public bool Watch;
    }

    /// <summary>Where the casino door is: the middle of the gap, a point outside and a point inside, both on the ground.</summary>
    internal sealed class CasinoDoor
    {
        public Vector3 Center, Outside, Inside;
        public float Width, NormalX, NormalZ;
        /// <summary>The old nearest-face point: no opening was found in the walls.</summary>
        public bool Guess;
    }

    /// <summary>A game that runs now. The slimes watch it until a result, an end, or the expiry.</summary>
    internal sealed class CasinoActive
    {
        public string Key = "";
        public string Game = "";
        public Vector3 Pos;
        public ulong? Player;
        public float Until;
        public int Step;
    }

    /// <summary>
    /// The hub for Lethal Casino and Lethal Casino Plus. The game readers report neutral events here. The host reads the building,
    /// the games that run and the players inside. Everything is by reflection and never throws. Without the casino mods, it does nothing.
    /// </summary>
    internal static class CasinoWatch
    {
        public const string BuildingTypeName = "LethalCasino.Custom.CasinoBuilding";
        public const string HallName = "Casino Plus Expanded Hall";
        private const float StartSeconds = 25f;
        private const float RunningSeconds = 4f;

        /// <summary>Games that cannot be read. One log line per game and member.</summary>
        public static readonly CasinoMemberLog Members = new CasinoMemberLog();

        /// <summary>Raised on the host for every game event.</summary>
        public static event Action<CasinoGameEvent>? OnEvent;

        private static readonly Dictionary<string, CasinoActive> Active = new Dictionary<string, CasinoActive>();
        private static Type? _buildingType;
        private static Component? _building;
        private static Bounds? _bounds;
        private static Bounds? _solidBounds;
        private static float _nextLook;
        private static List<CasinoGame> _games = new List<CasinoGame>();
        private static float _nextGames;
        private static List<CasinoInterior> _interiors = new List<CasinoInterior>();
        private static string _interiorText = "";
        private static readonly RaycastHit[] RayHits = new RaycastHit[24];

        /// <summary>Set after the first failure in the watch itself. The watch then logs once and stays off.</summary>
        private static bool _off;

        private static void Off(string what, Exception ex)
        {
            if (_off) return;
            _off = true;
            ModLog.Warn($"Casino watch: {what} failed ({ex.GetType().Name}: {ex.Message}); casino reactions are off.");
        }

        /// <summary>Logs a missing member once. The game then stops reacting (it is still watched).</summary>
        public static void Missing(string game, string member)
        {
            var line = Members.Missing(game, member);
            if (line != null) ModLog.Warn(line);
        }

        /// <summary>Logs a missing member once but keeps reacting. For a detail the reaction can live without.</summary>
        public static void Soft(string game, string member)
        {
            if (Members.ShouldLog(game, member))
                ModLog.Warn($"Casino game {game}: {member} was not found. The slime reacts without it.");
        }

        public static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        // ---- Events ----

        /// <summary>Called by a game reader on the host. Updates the active games, then raises the event. Never throws.</summary>
        public static void Report(string key, CasinoGameEvent e)
        {
            if (_off) return;
            try
            {
                if (!IsHost) return;
                if (e.Kind == CasinoEventKind.Result && Members.IsBroken(e.Game)) { /* watched, not reacted to */ }
                var pos = new Vector3(e.X, e.Y, e.Z);
                var who = NotePlay(e, pos);
                bool wasActive = Active.ContainsKey(key);
                bool newRound = e.Kind == CasinoEventKind.Running && !Active.ContainsKey(key);
                bool stepped = e.Kind == CasinoEventKind.Running && Active.TryGetValue(key, out var prev) && prev.Step != e.Step;
                if (!(e.Kind == CasinoEventKind.Result && Members.IsBroken(e.Game)) && ModLog.DebugOn
                    && (e.Kind != CasinoEventKind.Running || newRound || stepped))
                    ModLog.Debug($"Casino event {e.Game} {e.Kind} bet {e.Bet} payout {e.Payout} won {e.Won} step {e.Step} at {e.X:0.0},{e.Y:0.0},{e.Z:0.0}.");
                if (e.Kind == CasinoEventKind.Start || e.Kind == CasinoEventKind.Running)
                {
                    if (!Active.TryGetValue(key, out var a)) Active[key] = a = new CasinoActive { Key = key, Game = e.Game };
                    a.Pos = pos;
                    a.Player = e.Player ?? a.Player;
                    a.Step = e.Step;
                    a.Until = Time.time + (e.Kind == CasinoEventKind.Start ? StartSeconds : RunningSeconds);
                    CasinoAudienceHost.Note(key, e, pos, who, !wasActive);
                }
                else CasinoAudienceHost.Note(key, e, pos, who, false);
                if (e.Kind == CasinoEventKind.Result && Members.IsBroken(e.Game)) { Active.Remove(key); return; }
                try { OnEvent?.Invoke(e); }
                catch (Exception ex) { Off("an event handler", ex); }
                if (e.Kind == CasinoEventKind.Result || e.Kind == CasinoEventKind.End) Active.Remove(key);
            }
            catch (Exception ex)
            {
                Off("reading a game event", ex);
            }
        }

        private static readonly Dictionary<ulong, (Vector3 game, float at)> LastPlays = new Dictionary<ulong, (Vector3, float)>();

        /// <summary>Remembers where and when a player last played. Uses the event's player, else the nearest player inside within 8 m.</summary>
        private static ulong? NotePlay(CasinoGameEvent e, Vector3 pos)
        {
            ulong? who = e.Player;
            if (!who.HasValue)
            {
                float best = 8f;
                foreach (var p in PlayersInside())
                {
                    float d = Vector3.Distance(p.transform.position, pos);
                    if (d <= best) { best = d; who = p.actualClientId; }
                }
            }
            if (who.HasValue) LastPlays[who.Value] = (pos, Time.time);
            return who;
        }

        /// <summary>Where and when a player last played a game. False when they never did.</summary>
        public static bool LastPlay(ulong id, out Vector3 game, out float at)
        {
            if (LastPlays.TryGetValue(id, out var v)) { game = v.game; at = v.at; return true; }
            game = default; at = 0f;
            return false;
        }

        /// <summary>Called every frame on the host. Polls Plus, drops expired games.</summary>
        public static void Tick()
        {
            if (!IsHost || _off) return;
            try
            {
                float now = Time.time;
                List<string>? gone = null;
                foreach (var kv in Active)
                    if (kv.Value.Until < now) (gone ??= new List<string>()).Add(kv.Key);
                if (gone != null) foreach (var k in gone) Active.Remove(k);
                LethalCasinoPlusGames.Poll(now);
            }
            catch (Exception ex)
            {
                Off("the tick", ex);
            }
        }


        /// <summary>True while the game with this reader key runs a round.</summary>
        public static bool IsActive(string key) => Active.ContainsKey(key);

        /// <summary>The active game this player owns: the event named them, or their last play is at it. Null when none.</summary>
        public static CasinoActive? OwnedActive(ulong id)
        {
            bool has = LastPlay(id, out var last, out _);
            foreach (var a in Active.Values)
                if (a.Player == id || (has && Vector3.Distance(a.Pos, last) <= 1f)) return a;
            return null;
        }

        /// <summary>The nearest game that runs, and its distance to a point. False when none runs.</summary>
        public static bool NearestActive(Vector3 from, out CasinoActive? best, out float dist)
        {
            best = null;
            dist = float.MaxValue;
            foreach (var a in Active.Values)
            {
                float d = Vector3.Distance(from, a.Pos);
                if (d < dist) { dist = d; best = a; }
            }
            return best != null;
        }

        // ---- The building ----

        private static readonly CasinoBuildingScan BuildingScan = new CasinoBuildingScan();
        private static Collider[] _solidCols = new Collider[0];
        private static bool _hall;

        private static void Look()
        {
            if (_off || Time.time < _nextLook) return;
            _nextLook = Time.time + 2f;
            try
            {
                // In orbit the moon is not loaded: no casino can exist, so run no scene scan there.
                var round = StartOfRound.Instance;
                if (round != null && round.inShipPhase) { BuildingScan.Reset(); _solidCols = new Collider[0]; _building = null; _bounds = null; _solidBounds = null; _interiors = new List<CasinoInterior>(); return; }
                if (!LethalCasino.Loaded) { _building = null; _bounds = null; _interiors = new List<CasinoInterior>(); return; }
                _buildingType ??= Reflect.FindTypeAnywhere(BuildingTypeName);
                if (_buildingType == null) return;
                if (_building == null) _building = UnityEngine.Object.FindObjectOfType(_buildingType) as Component;
                if (_building == null) { _bounds = null; _solidBounds = null; BuildingScan.Reset(); _solidCols = new Collider[0]; _interiors = new List<CasinoInterior>(); return; }
                Bounds? solid = null;
                // The walk of every collider and transform is the costly part. Redo it only when the hierarchy changed.
                if (BuildingScan.NeedsScan(_building.GetInstanceID(), _building.transform.hierarchyCount))
                {
                    using (FrameWatch.Time("casino building scan"))
                    {
                        _solidCols = _building.GetComponentsInChildren<Collider>(true);
                        _hall = false;
                        foreach (var t in _building.GetComponentsInChildren<Transform>(true))
                            if (t != null && t.name == HallName) { _hall = true; break; }
                    }
                }
                foreach (var c in _solidCols)
                {
                    if (c == null || c.isTrigger || !c.enabled) continue;
                    if (solid.HasValue) { var x = solid.Value; x.Encapsulate(c.bounds); solid = x; } else solid = c.bounds;
                }
                _solidBounds = solid;
                // The interior is the trigger box on the building object itself (Plus grows that same box). Child triggers are not rooms.
                var boxes = new List<CasinoInterior>();
                Bounds? b = null;
                foreach (var c in _building.GetComponents<BoxCollider>())
                {
                    if (c == null || !c.isTrigger || !c.enabled) continue;
                    var t = c.transform;
                    var ls = t.lossyScale;
                    var centre = t.TransformPoint(c.center);
                    float hx = c.size.x * 0.5f * Mathf.Abs(ls.x), hy = c.size.y * 0.5f * Mathf.Abs(ls.y), hz = c.size.z * 0.5f * Mathf.Abs(ls.z);
                    var box = new CasinoInterior(centre.x, centre.z, hx, hz, t.eulerAngles.y, centre.y - hy, centre.y + hy);
                    boxes.Add(box);
                    var aabb = box.Aabb();
                    var bb = new Bounds(new Vector3((aabb.minX + aabb.maxX) * 0.5f, centre.y, (aabb.minZ + aabb.maxZ) * 0.5f),
                        new Vector3(aabb.maxX - aabb.minX, hy * 2f, aabb.maxZ - aabb.minZ));
                    if (b.HasValue) { var x = b.Value; x.Encapsulate(bb); b = x; } else b = bb;
                }
                if (boxes.Count == 0 && solid.HasValue)
                {
                    var sb = solid.Value;
                    boxes.Add(new CasinoInterior(sb.center.x, sb.center.z, sb.extents.x, sb.extents.z, 0f, sb.min.y, sb.max.y));
                    b = sb;
                }
                _bounds = b;
                _interiors = boxes;
                var text = Describe(boxes) + $" (from the CasinoBuilding trigger, Plus hall included: {(_hall ? "yes" : "no")})";
                if (text != _interiorText)
                {
                    _interiorText = text;
                    ModLog.Debug("Casino interior: " + text + ".");
                }
            }
            catch (Exception ex)
            {
                Off("reading the casino building", ex);
            }
        }

        /// <summary>True when the casino building exists on this moon.</summary>
        public static bool Present { get { Look(); return _building != null; } }

        public static Bounds? Bounds { get { Look(); return _building != null ? _bounds : null; } }

        /// <summary>The box of the building's solid (non-trigger) colliders: the walls and roof. Null when it has none.</summary>
        public static Bounds? SolidBounds { get { Look(); return _building != null ? _solidBounds : null; } }

        /// <summary>The casino's footprint (the solid box, else the trigger and hall box). Null when the casino is absent.</summary>
        public static CasinoFootprint? Footprint
        {
            get
            {
                var b = SolidBounds ?? Bounds;
                if (!b.HasValue) return null;
                var mn = b.Value.min; var mx = b.Value.max;
                return new CasinoFootprint(mn.x, mx.x, mn.y, mx.y, mn.z, mx.z);
            }
        }

        /// <summary>True when the point lies in the casino footprint grown by the margin. False without the casino.</summary>
        public static bool InFootprint(Vector3 p, float margin)
        {
            var fp = Footprint;
            return fp.HasValue && fp.Value.Holds(p.x, p.y, p.z, margin);
        }

        private static string Describe(List<CasinoInterior> boxes)
        {
            if (boxes.Count == 0) return "none";
            var parts = new List<string>();
            foreach (var x in boxes) parts.Add(x.Describe());
            return string.Join("; ", parts);
        }

        /// <summary>True when the point is in an interior box and under the building's roof. Open ground in a grown box fails the roof check.</summary>
        public static bool Inside(Vector3 p)
        {
            Look();
            if (_building == null) return false;
            CasinoInterior? hit = null;
            foreach (var box in _interiors)
                if (box.Contains(p.x, p.y, p.z, 0.3f)) { hit = box; break; }
            if (!hit.HasValue)
            {
                // The strip between the trigger box and the walls is inside too, when the building's roof is over it.
                var fp = Footprint;
                return fp.HasValue && fp.Value.Holds(p.x, p.y, p.z, 0f) && Roofed(p, fp.Value.MaxY - p.y);
            }
            return Roofed(p, hit.Value.MaxY + 1f - p.y);
        }

        /// <summary>Which test made Inside false for this point: "no interior box at x,z", "height outside the box", "no roof" or "inside".</summary>
        public static string WhyNotInside(Vector3 p)
        {
            Look();
            if (_building == null) return "no casino";
            bool xz = false;
            foreach (var box in _interiors)
            {
                if (box.Contains(p.x, p.y, p.z, 0.3f)) return Inside(p) ? "inside" : "no roof";
                if (box.ContainsXZ(p.x, p.z)) xz = true;
            }
            return xz ? "height outside the box" : "outside the interior box in x,z";
        }

        /// <summary>True when a ray up from the point (0.5 m up) meets a solid collider that belongs to the casino building.</summary>
        private static bool Roofed(Vector3 p, float reach)
        {
            if (_building == null) return false;
            var root = _building.transform;
            var round = StartOfRound.Instance;
            int mask = round != null ? round.collidersAndRoomMaskAndDefault : Physics.DefaultRaycastLayers;
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 0.5f, Vector3.up, RayHits, Mathf.Max(2f, reach), mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = RayHits[i].collider;
                if (c != null && !c.isTrigger && c.transform.IsChildOf(root)) return true;
            }
            return false;
        }

        /// <summary>The height band of the interior box that holds this column. False when the column is outside every box.</summary>
        public static bool InteriorColumn(float x, float z, out float minY, out float maxY)
        {
            minY = maxY = 0f;
            if (!Present) return false;
            foreach (var box in _interiors)
                if (box.ContainsXZ(x, z)) { minY = box.MinY; maxY = box.MaxY; return true; }
            return false;
        }

        /// <summary>The living players inside the casino building: in an interior box and under its roof.</summary>
        public static List<PlayerControllerB> PlayersInside()
        {
            var list = new List<PlayerControllerB>();
            var round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null || !Present) return list;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead && Inside(p.transform.position)) list.Add(p);
            return list;
        }

        /// <summary>True when a living player is outside, not on the ship, and within the range of the casino.</summary>
        public static bool PlayerGoing(float range)
        {
            var b = Bounds;
            var round = StartOfRound.Instance;
            if (!b.HasValue || round == null || round.allPlayerScripts == null) return false;
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInHangarShipRoom || p.isInsideFactory) continue;
                if (Inside(p.transform.position)) continue;
                var near = ColliderPoint.OnBounds(b.Value, p.transform.position);
                near.y = p.transform.position.y;
                if (Vector3.Distance(near, p.transform.position) <= range) return true;
            }
            return false;
        }

        // ---- The door ----

        private static CasinoDoor? _door;
        private static string _doorKey = "";
        private static float _doorSince;
        private static float _nextDoorTry;
        private static string _doorLogged = "";

        /// <summary>
        /// The casino door. It is found once per building box by casting rays out from the games and noting where they leave the roof
        /// without a wall. The guess is the old nearest-face point. Null when there is no casino.
        /// </summary>
        /// <summary>The door found so far. Never searches.</summary>
        public static CasinoDoor? KnownDoor => _door;

        public static CasinoDoor? Door()
        {
            Look();
            if (_building == null || _interiors.Count == 0) return null;
            var round = StartOfRound.Instance;
            string key = _interiorText;
            if (_door != null && _doorKey == key && (!_door.Guess || Time.time < _nextDoorTry)) return _door;
            if (_doorKey != key) { _doorKey = key; _doorSince = Time.time; _door = null; _nextDoorTry = 0f; }
            if (Time.time < _nextDoorTry) return _door;
            try
            {
                var ship = round != null && round.shipLandingPosition != null ? round.shipLandingPosition.position
                    : (round != null && round.elevatorTransform != null ? round.elevatorTransform.position : Vector3.zero);
                var found = FindDoorByWalk(ship, out string text) ?? FindDoor(ship, out text);
                if (found != null)
                {
                    _door = found;
                    LogDoor(found, text);
                    return _door;
                }
                // Not found. Look again for 10 s (the games may not exist yet), then use the guess and look again now and then.
                _nextDoorTry = Time.time + (Time.time - _doorSince < 10f ? 2f : 10f);
                if (Time.time - _doorSince >= 10f)
                {
                    var guess = GuessDoor(ship);
                    if (guess != null) { _door = guess; LogDoor(guess, text); }
                }
            }
            catch (Exception ex)
            {
                _nextDoorTry = Time.time + 10f;
                Off("finding the casino door", ex);
            }
            return _door;
        }

        private static void LogDoor(CasinoDoor d, string how)
        {
            string line = $"Casino entrance at ({d.Center.x:0.0}, {d.Center.y:0.0}, {d.Center.z:0.0}), {d.Width:0.0} m wide, facing ({d.NormalX:0.0}, {d.NormalZ:0.0}): {how}.";
            // Once per landing, or again only when the door moved by more than 1 m.
            if (_doorLogged == line) return;
            _doorLogged = line;
            ModLog.Debug(line);
        }

        private static CasinoDoor? GuessDoor(Vector3 toward)
        {
            var b = Bounds;
            if (!b.HasValue) return null;
            var x = b.Value;
            var close = ColliderPoint.OnBounds(x, toward);
            var dir = toward - close;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = toward - x.center;
            dir.y = 0f;
            dir = dir.sqrMagnitude < 0.01f ? Vector3.forward : dir.normalized;
            var outside = close + dir * 2.5f;
            outside.y = Mathf.Max(x.min.y, outside.y);
            var inside = close - dir * 1.5f;
            inside.y = outside.y;
            return new CasinoDoor { Center = close, Outside = outside, Inside = inside, Width = EntranceMeters, NormalX = dir.x, NormalZ = dir.z, Guess = true };
        }

        public const float EntranceMeters = 3f;
        private const float DoorStep = 2f;
        private const float DoorRayMeters = 45f;
        private const float DoorMarch = 0.5f;

        private const float WalkCell = 0.5f;
        private const float WalkMargin = 4f;

        /// <summary>
        /// The door by a walk over the floor from under the games, as the ship's exit is found: the place where a player steps from
        /// the building to the open ground. Null when there is no such place (the ray finder and the guess follow).
        /// </summary>
        private static CasinoDoor? FindDoorByWalk(Vector3 ship, out string text)
        {
            text = "no walk out of the building";
            var round = StartOfRound.Instance;
            var bb = Bounds;
            if (_building == null || round == null || !bb.HasValue) return null;
            var b = bb.Value;
            int mask = FloorMask.Of(round);
            var root = _building.transform;
            float ox = b.min.x - WalkMargin, oz = b.min.z - WalkMargin;
            int nx = Mathf.CeilToInt((b.size.x + 2f * WalkMargin) / WalkCell) + 1, nz = Mathf.CeilToInt((b.size.z + 2f * WalkMargin) / WalkCell) + 1;
            if (nx * nz > 400000) { text = "walk grid too large"; return null; }
            var starts = new List<(int ix, int iz)>();
            float refY = 0f; int refN = 0;
            foreach (var g in Games())
                foreach (var box in _interiors)
                    if (box.Contains(g.Pos.x, g.Pos.y, g.Pos.z, 0.3f))
                    {
                        starts.Add((Mathf.RoundToInt((g.Pos.x - ox) / WalkCell), Mathf.RoundToInt((g.Pos.z - oz) / WalkCell)));
                        refY += g.Pos.y; refN++;
                        break;
                    }
            if (refN == 0) { text = "no games to walk from"; return null; }
            refY /= refN;
            var floor = new float[nx * nz];
            var inside = new bool[nx * nz];
            var ys = new List<float>();
            var hitsY = new List<float>();
            var hits = new RaycastHit[24];
            float top = b.max.y + 2f, span = b.size.y + 12f;
            for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = ox + ix * WalkCell, z = oz + iz * WalkCell;
                    int n = Physics.RaycastNonAlloc(new Vector3(x, top, z), Vector3.down, hits, span, mask, QueryTriggerInteraction.Ignore);
                    hitsY.Clear();
                    for (int k = 0; k < n; k++)
                    {
                        var c = hits[k].collider;
                        if (c == null || c.isTrigger) continue;
                        if (c.GetComponentInParent<GrabbableObject>() != null || c.GetComponentInParent<EnemyAI>() != null
                            || c.GetComponentInParent<PlayerControllerB>() != null) continue;
                        hitsY.Add(hits[k].point.y);
                    }
                    int idx = iz * nx + ix;
                    floor[idx] = float.NaN;
                    if (hitsY.Count > 0) floor[idx] = hitsY[ProbeSurface.Pick(hitsY, refY)];
                    inside[idx] = InteriorColumn(x, z, out _, out _);
                }
            bool oldBack = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            try
            {
                bool Joined(int ax, int az, int bx, int bz)
                {
                    float y = Mathf.Max(floor[az * nx + ax], floor[bz * nx + bx]);
                    var from = new Vector3(ox + ax * WalkCell, 0f, oz + az * WalkCell);
                    var to = new Vector3(ox + bx * WalkCell, 0f, oz + bz * WalkCell);
                    foreach (float up in new[] { 0.5f, 1.2f })
                    {
                        from.y = to.y = y + up;
                        int n = Physics.RaycastNonAlloc(from, (to - from).normalized, hits, WalkCell, mask, QueryTriggerInteraction.Ignore);
                        for (int k = 0; k < n; k++)
                        {
                            var c = hits[k].collider;
                            if (c != null && !c.isTrigger && c.transform.IsChildOf(root)) return false;
                        }
                    }
                    return true;
                }
                if (!CasinoDoorScan.Find(nx, nz, WalkCell, ox, oz, floor, inside, Joined, starts, ship.x, ship.z, out var d))
                {
                    text = "no walk out of the building";
                    return null;
                }
                var centre = new Vector3(d.X, d.Y, d.Z);
                var outsideP = Grounded(centre + new Vector3(d.NormalX, 0f, d.NormalZ) * 2.2f, d.Y, mask);
                var insideP = Grounded(centre - new Vector3(d.NormalX, 0f, d.NormalZ) * 1.5f, d.Y, mask);
                text = $"found by a walk from the games ({d.Openings} openings)";
                return new CasinoDoor { Center = centre, Outside = outsideP, Inside = insideP, Width = d.Width, NormalX = d.NormalX, NormalZ = d.NormalZ, Guess = false };
            }
            finally { Physics.queriesHitBackfaces = oldBack; }
        }

        private static CasinoDoor? FindDoor(Vector3 ship, out string text)
        {
            text = "guess: no opening found in the walls";
            var round = StartOfRound.Instance;
            if (_building == null || round == null) return null;
            int mask = round.collidersAndRoomMaskAndDefault;
            var origins = new List<Vector3>();
            float sumY = 0f;
            foreach (var g in Games())
            {
                foreach (var box in _interiors)
                    if (box.Contains(g.Pos.x, g.Pos.y, g.Pos.z, 0.3f)) { origins.Add(g.Pos + Vector3.up); sumY += g.Pos.y + 1f; break; }
            }
            if (origins.Count == 0) { text = "guess: no games to cast from"; return null; }
            float y = sumY / origins.Count;
            foreach (var box in _interiors) origins.Add(new Vector3(box.CenterX, y, box.CenterZ));
            var exits = new List<CasinoDoorway.Exit>();
            bool oldBack = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true; // the casino walls are single planes: hit them from either side
            try
            {
                foreach (var o in origins)
                {
                    for (float a = 0f; a < 360f; a += DoorStep)
                    {
                        float r = a * Mathf.Deg2Rad;
                        var dir = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
                        float wall = WallDistance(o, dir, mask);
                        if (wall <= 0f) continue; // a wall of the building stops this ray
                        float reach = wall < DoorRayMeters ? wall : DoorRayMeters;
                        for (float d = DoorMarch; d <= reach; d += DoorMarch)
                        {
                            var pt = o + dir * d;
                            if (Roofed(pt - Vector3.up * 0.5f, 12f)) continue;
                            exits.Add(new CasinoDoorway.Exit(pt.x, pt.z, dir.x, dir.z));
                            break;
                        }
                    }
                }
            }
            finally { Physics.queriesHitBackfaces = oldBack; }
            var openings = CasinoDoorway.Openings(exits);
            if (!CasinoDoorway.Choose(openings, ship.x, ship.z, out var op))
            {
                text = $"guess: no opening found in the walls ({exits.Count} exits)";
                return null;
            }
            var centre = new Vector3(op.X, y, op.Z);
            var outsideP = Grounded(centre + new Vector3(op.NormalX, 0f, op.NormalZ) * (1.5f + 0.7f), y, mask);
            var insideP = Grounded(centre - new Vector3(op.NormalX, 0f, op.NormalZ) * 1.5f, y, mask);
            text = $"found by rays from the games ({openings.Count} openings: {CasinoDoorway.Describe(openings)})";
            return new CasinoDoor { Center = centre, Outside = outsideP, Inside = insideP, Width = op.Width, NormalX = op.NormalX, NormalZ = op.NormalZ, Guess = false };
        }

        /// <summary>
        /// The distance to the first wall of the building on a flat ray. Zero or less means a building wall stops it. A positive value is
        /// the distance to something else (or the full reach when nothing is hit).
        /// </summary>
        private static float WallDistance(Vector3 origin, Vector3 dir, int mask)
        {
            int n = Physics.RaycastNonAlloc(origin, dir, RayHits, DoorRayMeters, mask, QueryTriggerInteraction.Ignore);
            float nearestBuilding = float.MaxValue, nearestOther = DoorRayMeters;
            for (int i = 0; i < n; i++)
            {
                var c = RayHits[i].collider;
                if (c == null || c.isTrigger) continue;
                if (c.GetComponentInParent<GrabbableObject>() != null || c.GetComponentInParent<EnemyAI>() != null
                    || c.GetComponentInParent<PlayerControllerB>() != null) continue;
                float d = RayHits[i].distance;
                if (c.transform.IsChildOf(_building!.transform)) nearestBuilding = Mathf.Min(nearestBuilding, d);
                else nearestOther = Mathf.Min(nearestOther, d);
            }
            // The ray stays in the casino's roofed space only until it meets the first building wall; past that it is blocked.
            if (nearestBuilding < float.MaxValue) return nearestBuilding < nearestOther ? -1f : nearestOther;
            return nearestOther;
        }

        private static Vector3 Grounded(Vector3 p, float y, int mask)
        {
            if (Physics.Raycast(new Vector3(p.x, y + 0.5f, p.z), Vector3.down, out var hit, 6f, mask, QueryTriggerInteraction.Ignore)) return hit.point;
            return new Vector3(p.x, y - 1f, p.z);
        }

        // ---- All games, played or not ----

        public static IReadOnlyList<CasinoGame> Games()
        {
            if (Time.time >= _nextGames)
            {
                _nextGames = Time.time + 3f;
                var list = new List<CasinoGame>();
                try
                {
                    LethalCasinoGames.CollectGames(list);
                    LethalCasinoPlusGames.CollectGames(list);
                }
                catch (Exception ex) { Off("listing the games", ex); }
                _games = list;
            }
            return _games;
        }

        /// <summary>The nearest game to a point within a range, played or not. False when none.</summary>
        public static bool NearestGame(Vector3 from, float range, out CasinoGame best, out float dist)
        {
            best = default;
            dist = float.MaxValue;
            bool found = false;
            foreach (var g in Games())
            {
                float d = Vector3.Distance(from, g.Pos);
                if (d <= range && d < dist) { dist = d; best = g; found = true; }
            }
            return found;
        }

        /// <summary>Forget everything. Called when a round ends.</summary>
        public static void Reset()
        {
            Active.Clear();
            CasinoAudienceHost.Reset();
            LastPlays.Clear();
            _building = null;
            _bounds = null;
            BuildingScan.Reset(); _solidCols = new Collider[0]; _hall = false;
            _door = null; _doorKey = ""; _doorLogged = ""; _interiorText = "";
            _interiors = new List<CasinoInterior>();
            _nextLook = 0f;
            _games = new List<CasinoGame>();
            _nextGames = 0f;
            LethalCasinoPlusGames.Reset();
        }
    }
}
