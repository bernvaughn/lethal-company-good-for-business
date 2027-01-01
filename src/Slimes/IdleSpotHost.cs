using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host. Idle spots for awake wandering slimes, computed once instead of once per hop. The deck pool is built from the walk map
    /// once per map build (a slice of at most 1 ms per frame). The moon pool keeps the points the landing plan already accepted.
    /// An idle slime asks the pool first. Only when the pool is not ready or has no free spot does it run today's search.
    /// </summary>
    internal static class IdleSpotHost
    {
        public const int Deck = 0, Moon = 1;
        private static readonly float[] Classes = { 0.6f, 1.0f, 1.6f, 2.5f };
        private static readonly IdleSpotPool DeckPool = new IdleSpotPool();
        private static readonly IdleSpotPool MoonPool = new IdleSpotPool();
        private static readonly HashSet<(int, int)> MoonSeen = new HashSet<(int, int)>();
        private static int _cursor = -1, _deckBuild = -1;
        public static int Builds { get; private set; }
        public static int PoolPicks { get; private set; }
        public static int Fallbacks { get; private set; }

        public static void Tick(StartOfRound round)
        {
            if (!ShipWalkMap.Ready || round.elevatorTransform == null) return;
            int build = ShipWalkMap.BuildId, landing = SlimeLaunch.LandingId;
            if (DeckPool.IsFor(build, landing)) return;
            if (_cursor < 0 || _deckBuild != build)
            {
                DeckPool.Reset(build, landing);
                _deckBuild = build;
                _cursor = 0;
            }
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            int count = ShipWalkMap.IdleNodeCount;
            Vector3? door = ShipExit.TryThresholdWorld(round, out var thr) ? thr : (Vector3?)null;
            var ship = round.elevatorTransform;
            while (_cursor < count)
            {
                int i = _cursor++;
                if (ShipWalkMap.TryIdleNode(i, out var local))
                {
                    var w = ship.TransformPoint(local);
                    if (!ShipDoorGate.IsOuterSpot(w) && !(door.HasValue && Flat(w, door.Value) < 2f))
                    {
                        float max = 0f;
                        foreach (float c in Classes) { if (ShipWalkMap.OverlapsOpening(w, c)) break; max = c; }
                        if (max > 0f) DeckPool.Add(local.x, local.y, local.z, Deck, max);
                    }
                }
                if ((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency > 1.0) return;
            }
            DeckPool.MarkReady();
            _cursor = -1;
            Builds++;
        }

        private static float Flat(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        /// <summary>The deck pool call of one slime. NotReady: run the old search. Full and NoneAccepted: the ship has no free spot for it. Wait: no try budget left.</summary>
        public enum DeckPick { Taken, NotReady, Full, Wait }

        private static readonly SpotTryBudget Budget = new SpotTryBudget();
        public static int AcceptCalls => DeckPool.AcceptCalls;
        public static int Waits { get; private set; }

        /// <summary>A deck spot on the slime's own floor, or on another floor when <paramref name="other"/> and the map has a walk to it. Bounded: a fixed number of costly tests per frame for the whole herd.</summary>
        public static DeckPick TryDeck(BusinessGooAI goo, StartOfRound round, Vector3 pos, float radius, bool other, System.Random rng, out Vector3 world)
        {
            world = default;
            if (!GoodForBusinessPlugin.ModConfig.JumpBetweenFloors.Value || round.elevatorTransform == null) return DeckPick.NotReady;
            if (!DeckPool.IsFor(ShipWalkMap.BuildId, SlimeLaunch.LandingId)) { Fallbacks++; return DeckPick.NotReady; }
            // A slime told "Full" asks again only after a claim was given back: a full ship costs one compare per pick.
            if (goo.DeckFullVersion == DeckPool.ClaimVersion) return DeckPick.Full;
            int grant = Budget.Grant(Time.frameCount);
            if (grant <= 0) { Waits++; return DeckPick.Wait; }
            var ship = round.elevatorTransform;
            var local = ship.InverseTransformPoint(pos);
            float localY = local.y;
            int before = DeckPool.AcceptCalls;
            var res = DeckPool.Take(goo.NetworkObjectId + 1UL, (local.x, local.z), Deck, radius, 1.5f, 1000f, rng, grant, out var s,
                sp =>
                {
                    bool otherFloor = Logic.FloorJump.OtherFloor(localY, sp.Y);
                    if (otherFloor != other) return false;
                    if (!otherFloor) return Mathf.Abs(sp.Y - localY) <= 0.7f && ShipWalkMap.InRegion(pos, ship.TransformPoint(new Vector3(sp.X, sp.Y, sp.Z)), radius);
                    return ShipWalkMap.Approach(pos, ship.TransformPoint(new Vector3(sp.X, sp.Y, sp.Z)), out var walk) && walk.Count > 0;
                });
            Budget.Spend(DeckPool.AcceptCalls - before);
            if (res == TakeResult.Taken)
            {
                PoolPicks++;
                world = ship.TransformPoint(new Vector3(s.X, s.Y, s.Z));
                return DeckPick.Taken;
            }
            Fallbacks++;
            if (res == TakeResult.OutOfTries) { Waits++; return DeckPick.Wait; }
            if (res == TakeResult.Full) goo.DeckFullVersion = DeckPool.ClaimVersion;
            return DeckPick.Full;
        }

        // ---- moon ----

        public static void NoteMoon(int landing, Vector3 ground, float radius)
        {
            if (_moonLanding != landing) { MoonPool.Reset(0, landing); MoonSeen.Clear(); _moonLanding = landing; }
            if (MoonPool.Count >= 400) return;
            if (!MoonSeen.Add((Mathf.RoundToInt(ground.x), Mathf.RoundToInt(ground.z)))) return;
            MoonPool.Add(ground.x, ground.y, ground.z, Moon, radius);
            MoonPool.MarkReady();
        }
        private static int _moonLanding = -1;

        public static bool TryMoon(BusinessGooAI goo, Vector3 center, float range, float radius, Vector3 from, System.Random rng, System.Func<Vector3, bool> ok, out Vector3 spot)
        {
            spot = default;
            if (_moonLanding != SlimeLaunch.LandingId || !MoonPool.Ready) { Fallbacks++; return false; }
            bool got = MoonPool.TryTake(goo.NetworkObjectId + 1UL, (from.x, from.z), Moon, radius, 3f, 1000f, rng, out var s,
                sp => { var w = new Vector3(sp.X, sp.Y, sp.Z); return Flat(w, center) <= range && ok(w); });
            if (!got) { Fallbacks++; return false; }
            PoolPicks++;
            spot = new Vector3(s.X, s.Y, s.Z);
            return true;
        }

        public static void Release(ulong id) { DeckPool.Release(id + 1UL); MoonPool.Release(id + 1UL); }
    }
}
