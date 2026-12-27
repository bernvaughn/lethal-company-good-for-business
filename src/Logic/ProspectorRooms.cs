using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One room (a dungeon tile) for the Prospector. X, Y, Z is its centre.</summary>
    public struct RoomInfo
    {
        public float X, Y, Z;
        public int UntouchedScrap;
        public RoomInfo(float x, float y, float z, int untouchedScrap) { X = x; Y = y; Z = z; UntouchedScrap = untouchedScrap; }
    }

    /// <summary>A doorway between room A and room B. Weight is the walking distance. A locked door is Blocked.</summary>
    public struct RoomLink
    {
        public int A, B;
        public float Weight;
        public bool Blocked;
        public RoomLink(int a, int b, float weight, bool blocked = false) { A = a; B = b; Weight = weight; Blocked = blocked; }
    }

    /// <summary>Pure room choice for a grown Prospector Slime. No game types.</summary>
    public static class ProspectorRooms
    {
        /// <summary>The nearest room by walking distance that still holds untouched scrap. -1 when there is none.</summary>
        public static int Pick(IReadOnlyList<RoomInfo> rooms, IReadOnlyList<RoomLink> links, int start)
            => Pick(rooms, links, start, out _);

        public static int Pick(IReadOnlyList<RoomInfo> rooms, IReadOnlyList<RoomLink> links, int start, out float distance)
        {
            distance = 0f;
            int n = rooms == null ? 0 : rooms.Count;
            if (start < 0 || start >= n) return -1;
            var dist = new float[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) dist[i] = float.PositiveInfinity;
            dist[start] = 0f;
            for (int step = 0; step < n; step++)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                    if (!done[i] && !float.IsPositiveInfinity(dist[i]) && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0) break;
                done[u] = true;
                if (links == null) continue;
                foreach (var l in links)
                {
                    if (l.Blocked) continue;
                    int v = l.A == u ? l.B : l.B == u ? l.A : -1;
                    if (v < 0 || v >= n || done[v]) continue;
                    float d = dist[u] + Math.Max(0f, l.Weight);
                    if (d < dist[v]) dist[v] = d;
                }
            }
            int best = -1;
            for (int i = 0; i < n; i++)
            {
                if (rooms![i].UntouchedScrap <= 0 || float.IsPositiveInfinity(dist[i])) continue;
                if (best < 0 || dist[i] < dist[best]) best = i;
            }
            if (best >= 0) distance = dist[best];
            return best;
        }

        /// <summary>Walking distance through a doorway: room centre to doorway, then doorway to the other centre.</summary>
        public static float LinkWeight((float X, float Y, float Z) centreA, (float X, float Y, float Z) doorway, (float X, float Y, float Z) centreB)
            => Dist(centreA, doorway) + Dist(doorway, centreB);

        private static float Dist((float X, float Y, float Z) a, (float X, float Y, float Z) b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>Scrap that no player has held, still in the facility, and not on the ship.</summary>
        public static bool IsUntouched(bool isScrap, bool hasBeenHeld, bool isHeld, bool deactivated, bool isInShipRoom)
            => isScrap && !hasBeenHeld && !isHeld && !deactivated && !isInShipRoom;
    }

    public enum ProspectorAction { None, GoToDoor, TeleportToDoor, Enter, FleeInside, TeleportHome, GoToRoom, Wait, TeleportToGoal, GoToExit, Exit, Done, HoldBack }

    public struct ProspectorInput
    {
        /// <summary>The outside and door rules. They are the Lantern rules, so the door crossing exists once.</summary>
        public LanternInput Trip;
        public bool IsProspector;
        /// <summary>The ability was used today, so the slime stays out.</summary>
        public bool DoneToday;
        /// <summary>A room with untouched scrap was picked and the slime is on its way or waiting there.</summary>
        public bool HasTarget;
        /// <summary>The picker found no room with untouched scrap.</summary>
        public bool NothingLeft;
        public float DistanceToGoal;
        public float SecondsInLeg;
        public bool PlayerNearby;
        /// <summary>Distance to the main entrance, for the walk out.</summary>
        public float DistanceToExit;
        public bool LeavingNow;
    }

    /// <summary>Route rules for a grown Prospector Slime. The game code only reads the answer.</summary>
    public static class ProspectorRoute
    {
        public const float ArriveRadius = 3f;

        public static ProspectorAction Decide(ProspectorInput i)
        {
            if (!i.IsProspector || i.DoneToday) return ProspectorAction.None;
            var trip = i.Trip;
            trip.IsLantern = true;
            trip.InsideRoute = true;
            trip.LeavingFacility = i.LeavingNow;
            switch (LanternTrip.Decide(trip))
            {
                case LanternAction.GoToDoor: return ProspectorAction.GoToDoor;
                case LanternAction.TeleportToDoor: return ProspectorAction.TeleportToDoor;
                case LanternAction.Enter: return ProspectorAction.Enter;
                case LanternAction.FleeInside: return ProspectorAction.FleeInside;
                case LanternAction.HoldBack: return ProspectorAction.HoldBack;
                case LanternAction.TeleportHome: return ProspectorAction.TeleportHome;
                case LanternAction.Wander: return Inside(i);
                default: return ProspectorAction.None;
            }
        }

        private static ProspectorAction Inside(ProspectorInput i)
        {
            if (i.NothingLeft)
            {
                if (!i.LeavingNow) return ProspectorAction.Done;
                if (i.DistanceToExit <= ArriveRadius) return ProspectorAction.Exit;
                return i.SecondsInLeg >= ScoutRoute.StuckSeconds && !i.PlayerNearby ? ProspectorAction.TeleportToGoal : ProspectorAction.GoToExit;
            }
            if (!i.HasTarget) return ProspectorAction.GoToRoom;
            if (i.DistanceToGoal <= ArriveRadius) return ProspectorAction.Wait;
            return i.SecondsInLeg >= ScoutRoute.StuckSeconds && !i.PlayerNearby ? ProspectorAction.TeleportToGoal : ProspectorAction.GoToRoom;
        }
    }
}
