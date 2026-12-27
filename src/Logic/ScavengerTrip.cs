using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum ScavPhase { Idle, ToTarget, Reach, Carry }

    public enum ScavAction
    {
        Stay,
        /// <summary>Idle with something to fetch, but no route. The game side logs this once and stays on the deck.</summary>
        NoRoute,
        /// <summary>Hop to the target (a body outside, or the main door for a death inside).</summary>
        GoToTarget,
        /// <summary>At the main door. Start the tendril.</summary>
        StartReach,
        /// <summary>Keep the tendril out and wait.</summary>
        KeepReaching,
        /// <summary>Take what is there and start carrying.</summary>
        Take,
        /// <summary>Hop toward the ship floor by the door.</summary>
        CarryOn,
        /// <summary>Put the load down on the deck.</summary>
        Deliver,
        /// <summary>Put the load down where the slime stands.</summary>
        Drop,
        /// <summary>End the trip with nothing carried.</summary>
        Abort,
        /// <summary>A monster is near on the way to the target. Back off, wait and try again.</summary>
        HoldBack
    }

    public struct ScavengerInput
    {
        public ScavPhase Phase;
        public bool ShipLanded;
        /// <summary>The ship is leaving or the slime is being pulled back.</summary>
        public bool RecallActive;
        public bool SlimeDead;
        public bool Fleeing;
        /// <summary>A live monster is closer than the turn-back distance.</summary>
        public bool MonsterNear;
        /// <summary>The slime gave up its retries, so the trip ends.</summary>
        public bool GaveUp;
        /// <summary>Something is queued to fetch (a body, or a death).</summary>
        public bool HasCandidate;
        /// <summary>The target still exists and is free to take.</summary>
        public bool TargetAvailable;
        /// <summary>The death was inside the facility.</summary>
        public bool TargetInside;
        public bool RouteOk;
        /// <summary>Outside: within reach of the body. Inside: at the main door.</summary>
        public bool AtTarget;
        public bool AtDeliver;
        public float ReachElapsed;
        public float ReachSeconds;
    }

    /// <summary>Pure rules for the Scavenger Slime trip. The game code only reads the answer.</summary>
    public static class ScavengerTrip
    {
        public static ScavAction Decide(ScavengerInput i)
        {
            if (i.Phase == ScavPhase.Carry)
            {
                if (i.SlimeDead || i.Fleeing) return ScavAction.Drop;
                // A recall pulls the slime to the deck with its load, so it is delivered there.
                if (i.RecallActive || i.AtDeliver) return ScavAction.Deliver;
                return ScavAction.CarryOn;
            }
            if (i.SlimeDead) return i.Phase == ScavPhase.Idle ? ScavAction.Stay : ScavAction.Abort;
            if (i.Phase == ScavPhase.Idle)
            {
                if (!i.HasCandidate || !i.ShipLanded || i.RecallActive || i.Fleeing || i.MonsterNear || i.GaveUp) return ScavAction.Stay;
                return i.RouteOk ? ScavAction.GoToTarget : ScavAction.NoRoute;
            }
            if (!i.ShipLanded || i.RecallActive || i.Fleeing || i.GaveUp || !i.TargetAvailable) return ScavAction.Abort;
            if (i.MonsterNear) return ScavAction.HoldBack;
            if (i.Phase == ScavPhase.ToTarget)
            {
                if (!i.AtTarget) return ScavAction.GoToTarget;
                return i.TargetInside ? ScavAction.StartReach : ScavAction.Take;
            }
            // Reach
            return i.ReachElapsed >= i.ReachSeconds ? ScavAction.Take : ScavAction.KeepReaching;
        }

        public struct Body
        {
            public int Id;
            public float X, Y, Z;
            public bool Held;
            public bool InShip;
        }

        /// <summary>The nearest free body that lies outside the ship and within range of the ship. Returns its Id, or -1.</summary>
        public static int PickBody(IReadOnlyList<Body> bodies, float shipX, float shipY, float shipZ, float range, float fromX, float fromY, float fromZ)
        {
            int best = -1;
            float bestD = float.MaxValue;
            float r2 = range * range;
            foreach (var b in bodies)
            {
                if (b.Held || b.InShip) continue;
                if (Sq(b.X - shipX, b.Y - shipY, b.Z - shipZ) > r2) continue;
                float d = Sq(b.X - fromX, b.Y - fromY, b.Z - fromZ);
                if (d < bestD) { bestD = d; best = b.Id; }
            }
            return best;
        }

        private static float Sq(float x, float y, float z) => x * x + y * y + z * z;
    }

    /// <summary>The crewmates who died, oldest death first. One is worked at a time.</summary>
    public sealed class DeathQueue
    {
        private readonly List<(int Player, float Time)> _entries = new List<(int, float)>();

        public int Count => _entries.Count;

        /// <summary>Adds a death. A player already in the queue is not added twice.</summary>
        public void Add(int player, float time)
        {
            foreach (var e in _entries) if (e.Player == player) return;
            _entries.Add((player, time));
        }

        /// <summary>The oldest death, or -1.</summary>
        public int Next()
        {
            if (_entries.Count == 0) return -1;
            int best = 0;
            for (int k = 1; k < _entries.Count; k++) if (_entries[k].Time < _entries[best].Time) best = k;
            return _entries[best].Player;
        }

        public void Remove(int player) => _entries.RemoveAll(e => e.Player == player);

        /// <summary>Drops every entry for which <paramref name="alive"/> is true. A revived crewmate needs no trip.</summary>
        public void DropAlive(Func<int, bool> alive) => _entries.RemoveAll(e => alive(e.Player));

        public void Clear() => _entries.Clear();
    }

    /// <summary>What a too-big Scavenger Slime brings back for one death.</summary>
    public static class ScavengerLoad
    {
        /// <summary>The body is fetched only when the game has one. Without it the trip still runs and brings only the items.</summary>
        public static bool FetchBody(bool bodyExists, bool bodyDeactivated) => bodyExists && !bodyDeactivated;

        /// <summary>What a load holds, by name. A monster body is never called "no body".</summary>
        public static string Describe(bool playerBody, bool monsterBody, int items)
        {
            string body = playerBody ? "1 crewmate body" : monsterBody ? "1 monster body" : "no body";
            return body + ", " + items + " item" + (items == 1 ? "" : "s");
        }
    }
}
