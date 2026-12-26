using System.Collections.Generic;
using DunGen;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. The rooms (dungeon tiles) of the current facility, the doorways between them, and the scrap no player has held.
    /// The pure picker in <see cref="ProspectorRooms"/> makes the choice. This class only reads the game.
    /// </summary>
    internal static class ProspectorRoomMap
    {
        private const float RefreshSeconds = 2f;

        private static Dungeon? _dungeon;
        private static readonly List<Tile> Tiles = new List<Tile>();
        private static readonly List<RoomLink> Links = new List<RoomLink>();
        private static readonly List<(Doorway A, Doorway B)> LinkDoors = new List<(Doorway, Doorway)>();
        private static RoomInfo[] _rooms = new RoomInfo[0];
        private static readonly List<List<Vector3>> ScrapPoints = new List<List<Vector3>>();
        private static float _next = -1f;
        private static int _blocked;

        public static int RoomCount => Tiles.Count;

        /// <summary>Reads the game again when the last read is old, or the facility changed. Returns false when there is no facility.</summary>
        public static bool Refresh()
        {
            var round = RoundManager.Instance;
            var dungeon = round != null && round.dungeonGenerator != null && round.dungeonGenerator.Generator != null
                ? round.dungeonGenerator.Generator.CurrentDungeon : null;
            if (dungeon == null) { Reset(); return false; }
            if (dungeon != _dungeon || Tiles.Count != dungeon.AllTiles.Count) Build(dungeon);
            if (Time.time < _next) return Tiles.Count > 0;
            _next = Time.time + RefreshSeconds;
            Update();
            return Tiles.Count > 0;
        }

        public static void Reset()
        {
            _dungeon = null;
            Tiles.Clear(); Links.Clear(); LinkDoors.Clear(); ScrapPoints.Clear();
            _rooms = new RoomInfo[0];
            _next = -1f;
        }

        private static void Build(Dungeon dungeon)
        {
            Reset();
            _dungeon = dungeon;
            var index = new Dictionary<Tile, int>();
            foreach (var t in dungeon.AllTiles)
            {
                if (t == null) continue;
                index[t] = Tiles.Count;
                Tiles.Add(t);
                ScrapPoints.Add(new List<Vector3>());
            }
            _rooms = new RoomInfo[Tiles.Count];
            for (int i = 0; i < Tiles.Count; i++)
            {
                var c = Tiles[i].Bounds.center;
                _rooms[i] = new RoomInfo(c.x, c.y, c.z, 0);
            }
            foreach (var conn in dungeon.Connections)
            {
                if (conn == null || conn.A == null || conn.B == null || conn.A.Tile == null || conn.B.Tile == null) continue;
                if (!index.TryGetValue(conn.A.Tile, out int a) || !index.TryGetValue(conn.B.Tile, out int b)) continue;
                var da = conn.A.transform.position;
                var ca = Tiles[a].Bounds.center;
                var cb = Tiles[b].Bounds.center;
                float w = ProspectorRooms.LinkWeight((ca.x, ca.y, ca.z), (da.x, da.y, da.z), (cb.x, cb.y, cb.z));
                Links.Add(new RoomLink(a, b, w));
                LinkDoors.Add((conn.A, conn.B));
            }
        }

        private static void Update()
        {
            _blocked = 0;
            for (int i = 0; i < Links.Count; i++)
            {
                var l = Links[i];
                l.Blocked = IsBlocked(LinkDoors[i].A) || IsBlocked(LinkDoors[i].B);
                if (l.Blocked) _blocked++;
                Links[i] = l;
            }
            for (int i = 0; i < ScrapPoints.Count; i++) ScrapPoints[i].Clear();
            var all = Object.FindObjectsOfType<GrabbableObject>();
            foreach (var g in all)
            {
                if (g == null || !g.isInFactory || g.itemProperties == null) continue;
                if (!ProspectorRooms.IsUntouched(g.itemProperties.isScrap, g.hasBeenHeld, g.isHeld || g.isHeldByEnemy, g.deactivated, g.isInShipRoom)) continue;
                int room = RoomAt(g.transform.position);
                if (room >= 0) ScrapPoints[room].Add(g.transform.position);
            }
            for (int i = 0; i < _rooms.Length; i++) _rooms[i].UntouchedScrap = ScrapPoints[i].Count;
        }

        /// <summary>A locked door, or a closed secure door, blocks the doorway. A slime cannot open either.</summary>
        private static bool IsBlocked(Doorway? d)
        {
            if (d == null) return false;
            var inst = d.UsedDoorPrefabInstance;
            if (inst != null)
            {
                foreach (var lk in inst.GetComponentsInChildren<DoorLock>())
                    if (lk != null && lk.isLocked) return true;
                foreach (var t in inst.GetComponentsInChildren<TerminalAccessibleObject>())
                    if (t != null && t.isBigDoor && !t.isDoorOpen) return true;
            }
            return false;
        }

        private static int RoomAt(Vector3 p)
        {
            int best = -1;
            float bestSq = 9f; // an item farther than 3 m from every tile is skipped
            for (int i = 0; i < Tiles.Count; i++)
            {
                if (Tiles[i] == null) continue;
                float sq = Tiles[i].Bounds.SqrDistance(p);
                if (sq <= 0f) return i;
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            return best;
        }

        public static int StartRoom(Vector3 from) => RoomAt(from) is int r && r >= 0 ? r : NearestCentre(from);

        private static int NearestCentre(Vector3 p)
        {
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < _rooms.Length; i++)
            {
                var d = new Vector3(_rooms[i].X, _rooms[i].Y, _rooms[i].Z) - p;
                if (d.sqrMagnitude < bestSq) { bestSq = d.sqrMagnitude; best = i; }
            }
            return best;
        }

        /// <summary>The nearest room by walking distance that has untouched scrap, or -1.</summary>
        public static int Pick(Vector3 from, out float distance, out int scrap, out int blockedLinks)
        {
            distance = 0f; scrap = 0; blockedLinks = _blocked;
            int start = StartRoom(from);
            int room = ProspectorRooms.Pick(_rooms, Links, start, out distance);
            if (room >= 0) scrap = _rooms[room].UntouchedScrap;
            return room;
        }

        public static bool HasScrap(int room) => room >= 0 && room < _rooms.Length && _rooms[room].UntouchedScrap > 0;

        /// <summary>A spot on the nav mesh by the untouched scrap in the room that is nearest to "from".</summary>
        public static Vector3? GoalIn(int room, Vector3 from)
        {
            if (room < 0 || room >= ScrapPoints.Count || ScrapPoints[room].Count == 0) return null;
            Vector3 best = ScrapPoints[room][0];
            float bestSq = float.MaxValue;
            foreach (var p in ScrapPoints[room])
            {
                float sq = (p - from).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = p; }
            }
            return NavMesh.SamplePosition(best, out var hit, 4f, NavMesh.AllAreas) ? hit.position : best;
        }
    }
}
