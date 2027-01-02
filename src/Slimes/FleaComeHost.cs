using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A Snare Flea blinds its player. The nearest free grown slime within <c>SnareFleaComeMeters</c> sets off
    /// for the player (<see cref="BusinessGooAI.FleaTarget"/>). The range is a straight line; a NavMesh route check follows.
    /// A slime gives up after a stall window (15 to 60 s, scaled with the route) with no 0.5 m move; the auto rescue timer then eats the flea once it is in reach.
    /// </summary>
    internal static class FleaComeHost
    {
        private sealed class Come
        {
            public BusinessGooAI Slime = null!;
            public Vector3 LastPos;
            public float LastMove;
            public bool Trip;
            public CentipedeAI? Flea;
            public PlayerControllerB? Player;
            public float StuckSeconds;
        }

        private static readonly Dictionary<ulong, Come> Active = new Dictionary<ulong, Come>();
        private static readonly HashSet<ulong> NoneLogged = new HashSet<ulong>();
        private static readonly HashSet<(ulong, ulong)> GaveUp = new HashSet<(ulong, ulong)>();
        private static readonly Dictionary<ulong, float> NextTry = new Dictionary<ulong, float>();
        private static readonly List<ulong> Drop = new List<ulong>();

        public static void Reset()
        {
            foreach (var c in Active.Values)
            {
                if (c.Slime == null) continue;
                if (c.Trip) c.Slime.EndFleaTrip(); else c.Slime.FleaTarget = null;
            }
            Active.Clear();
            NextTry.Clear();
            NoneLogged.Clear();
            GaveUp.Clear();
        }

        public static void Tick()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            float range = cfg != null ? cfg.SnareFleaComeMeters.Value : 0f;
            bool insideOn = cfg != null && cfg.RescueComesInsideForSnareFlea.Value;
            var seen = new HashSet<ulong>();
            if (range > 0f || insideOn)
            {
                foreach (var flea in new List<CentipedeAI>(ClingerMeal.OrEmpty(CentipedeAI.allCentipedes)))
                {
                    if (flea == null || flea.isEnemyDead || flea.NetworkObject == null || !flea.NetworkObject.IsSpawned) continue;
                    var player = flea.clingingToPlayer;
                    if (player == null || player.isPlayerDead) continue;
                    ulong id = flea.NetworkObjectId;
                    seen.Add(id);
                    Handle(id, flea, player, range, insideOn);
                }
            }
            Drop.Clear();
            foreach (var k in Active.Keys) if (!seen.Contains(k)) Drop.Add(k);
            foreach (var k in Drop) Release(k, null);
            Drop.Clear();
            foreach (var k in NoneLogged) if (!seen.Contains(k)) Drop.Add(k);
            foreach (var k in Drop) NoneLogged.Remove(k);
            if (seen.Count == 0) GaveUp.Clear();
        }

        /// <summary>Ends a walk. A trip logs why. <paramref name="why"/> null reads the reason from the flea and the player.</summary>
        private static void Release(ulong fleaId, FleaTripEnd? why)
        {
            if (Active.TryGetValue(fleaId, out var c) && c.Slime != null)
            {
                if (c.Trip)
                {
                    var end = why ?? FleaInsideTrip.Check(State(c, false, GoodForBusinessPlugin.ModConfig != null && GoodForBusinessPlugin.ModConfig.RescueComesInsideForSnareFlea.Value, 0f, false)) ?? FleaTripEnd.FleaGone;
                    if (end != FleaTripEnd.Ate) ModLog.Debug(FleaInsideTrip.GaveUpLine(c.Player != null ? c.Player.playerUsername ?? "?" : "?", end));
                    c.Slime.EndFleaTrip();
                }
                else c.Slime.FleaTarget = null;
            }
            Active.Remove(fleaId);
        }

        private static FleaInsideTrip.TripState State(Come c, bool eligible, bool setting, float noProgress, bool noDoor)
        {
            var flea = c.Flea;
            var p = c.Player;
            bool alive = flea != null && !flea.isEnemyDead && flea.NetworkObject != null && flea.NetworkObject.IsSpawned;
            return new FleaInsideTrip.TripState
            {
                SettingOn = setting,
                FleaAlive = alive,
                Clinging = alive && flea!.clingingToPlayer != null,
                SamePlayer = alive && p != null && flea!.clingingToPlayer == p,
                PlayerDead = p == null || p.isPlayerDead,
                PlayerInside = p != null && p.isInsideFactory,
                SlimeEligible = eligible,
                SecondsNoProgress = noProgress,
                NoProgressLimit = c.StuckSeconds,
                NoDoor = noDoor,
            };
        }

        /// <summary>The auto rescue ate the flea. When the trip slime ate it, the trip ends here.</summary>
        public static void NoteEaten(ulong fleaId, SlimeNetworkSync eater)
        {
            if (!Active.TryGetValue(fleaId, out var c) || !c.Trip || c.Slime == null || c.Slime.Sync != eater) return;
            ModLog.Debug(FleaInsideTrip.AteLine(c.Player != null ? c.Player.playerUsername ?? "?" : "?"));
            Release(fleaId, FleaTripEnd.Ate);
        }

        private static void Handle(ulong fleaId, CentipedeAI flea, PlayerControllerB player, float range, bool insideOn)
        {
            if (Active.TryGetValue(fleaId, out var cur))
            {
                var g = cur.Slime;
                if (cur.Trip)
                {
                    bool moved = g != null && (g.Hopping || Vector3.Distance(g.transform.position, cur.LastPos) > 0.5f);
                    if (moved) { cur.LastPos = g!.transform.position; cur.LastMove = Time.time; }
                    bool elig = g != null && TripEligible(g, player, true);
                    var end = FleaInsideTrip.Check(State(cur, elig, insideOn, g != null && g.FleaTripArrivedInside ? Time.time - cur.LastMove : 0f, false));
                    if (end == null) return;
                    if (g != null && (end == FleaTripEnd.NoProgress || end == FleaTripEnd.NoWayToDoor || end == FleaTripEnd.SlimeBusy)) GaveUp.Add((fleaId, g.NetworkObjectId));
                    Release(fleaId, end);
                    return;
                }
                else
                {
                bool ok = g != null && g.FleaTarget == player && Eligible(g, fleaId, player, true);
                if (ok && Vector3.Distance(g!.transform.position, cur.LastPos) > 0.5f) { cur.LastPos = g.transform.position; cur.LastMove = Time.time; }
                if (ok && Time.time - cur.LastMove > cur.StuckSeconds)
                {
                    GaveUp.Add((fleaId, g!.NetworkObjectId));
                    ModLog.Debug("Slime gave up the way to a Snare Flea: no progress");
                    ok = false;
                }
                if (ok) return;
                Release(fleaId, null);
                }
            }

            var cands = new List<ClingerMeal.ComeCandidate>();
            var slimes = new List<BusinessGooAI>();
            var routes = new List<float>();
            foreach (var g in GooSpawner.Live.ToArray())
            {
                if (g == null || !Eligible(g, fleaId, player, false)) continue;
                var c = new ClingerMeal.ComeCandidate
                {
                    Distance = Vector3.Distance(g.transform.position, player.transform.position),
                    Grown = g.Sync != null && g.Sync.Grown.Value,
                    IsRescue = g.Kind == SlimeType.Rescue,
                    CanWalk = true,
                    SameSide = g.InFacility == player.isInsideFactory,
                    RouteOk = true,
                    TooBig = g.IsTooBig,
                    PlayerInside = player.isInsideFactory,
                };
                float len = c.Distance;
                if (c.Distance <= range && c.SameSide) c.RouteOk = BusinessGooAI.NavLength(g.transform.position, player.transform.position, out len);
                cands.Add(c);
                routes.Add(len);
                slimes.Add(g);
            }
            int pick = ClingerMeal.PickComer(cands, range);
            string name = player.playerUsername ?? "?";
            if (pick < 0)
            {
                if (FleaInsideTrip.Wanted(insideOn, player.isInsideFactory, false) && TryStartInside(fleaId, flea, player, name)) { NoneLogged.Remove(fleaId); return; }
                if (NoneLogged.Add(fleaId)) ModLog.Debug(ClingerMeal.NoComerLogLine(name, range));
                return;
            }
            var slime = slimes[pick];
            NoneLogged.Remove(fleaId);
            Active[fleaId] = new Come { Slime = slime, LastPos = slime.transform.position, LastMove = Time.time, StuckSeconds = ClingerMeal.ComeStuckSeconds(routes[pick]) };
            slime.WakeNap(WakeReason.Job);
            slime.FleaTarget = player;
            ModLog.Debug(ClingerMeal.ComeLogLine(name, slime.Kind.ToString(), cands[pick].Distance));
            slime.Sync?.FleaCall();
        }

        private const float TryEverySeconds = 2f;

        /// <summary>No slime inside can come: the nearest free door-size Rescue Slime outside goes in by the best door. True when one set off.</summary>
        private static bool TryStartInside(ulong fleaId, CentipedeAI flea, PlayerControllerB player, string name)
        {
            if (NextTry.TryGetValue(fleaId, out float at) && Time.time < at) return false;
            NextTry[fleaId] = Time.time + TryEverySeconds;
            var cfg = GoodForBusinessPlugin.ModConfig;
            var round = StartOfRound.Instance;
            if (cfg == null || round == null || round.elevatorTransform == null) return false;
            float range = cfg.RescueRangeMeters.Value;
            var live = GooSpawner.Live.ToArray();
            BusinessGooAI? anyGoo = null;
            foreach (var g in live) if (g != null) { anyGoo = g; break; }
            var list = new List<FleaInsideTrip.Tripper>();
            var slimes = new List<BusinessGooAI>();
            var doors = new List<FleaInsideTrip.Entrance>();
            var ents = new List<(int id, Vector3 inside, Vector3 outside)>();
            var insideLegs = new List<float?>();
            if (anyGoo != null)
            {
                foreach (var e in anyGoo.ScavEntrances(round))
                {
                    ents.Add(e);
                    insideLegs.Add(BusinessGooAI.NavLength(e.inside, player.transform.position, out float l) ? l : (float?)null);
                }
            }
            foreach (var g in live)
            {
                if (g == null || g.Kind != SlimeType.Rescue) continue;
                var t = new FleaInsideTrip.Tripper
                {
                    IsRescue = true,
                    TooBig = g.IsTooBig,
                    Inside = g.InFacility,
                    Free = TripEligible(g, player, false),
                    GaveUp = GaveUp.Contains((fleaId, g.NetworkObjectId)),
                    Entrance = -1,
                };
                if (t.Free && !t.GaveUp && !t.TooBig && !t.Inside)
                {
                    var from = g.ScavAboard(round) ? g.ScavRamp() ?? g.transform.position : g.transform.position;
                    doors.Clear();
                    for (int i = 0; i < ents.Count; i++)
                    {
                        float flat = Vector2.Distance(new Vector2(from.x, from.z), new Vector2(ents[i].outside.x, ents[i].outside.z));
                        float? outLeg = BusinessGooAI.NavLength(from, ents[i].outside, out float l) ? l : flat;
                        doors.Add(new FleaInsideTrip.Entrance { Id = i, OutsideMeters = outLeg, InsideMeters = insideLegs[i] });
                    }
                    int d = FleaInsideTrip.PickEntrance(doors, range);
                    if (d >= 0) { t.Entrance = d; t.Outside = doors[d].OutsideMeters; t.InsideRoute = doors[d].InsideMeters; }
                }
                list.Add(t);
                slimes.Add(g);
            }
            int pick = FleaInsideTrip.PickTripper(list, range, out var why);
            if (pick < 0)
            {
                if (NoneLogged.Add(fleaId)) ModLog.Debug(FleaInsideTrip.NoTripLine(name, why));
                return false;
            }
            var slime = slimes[pick];
            var tr = list[pick];
            var door = ents[tr.Entrance];
            slime.FleaTarget = null;
            Active[fleaId] = new Come { Slime = slime, LastPos = slime.transform.position, LastMove = Time.time, Trip = true, Flea = flea, Player = player, StuckSeconds = ClingerMeal.ComeStuckSeconds(tr.InsideRoute!.Value) };
            slime.BeginFleaTrip(player, door.id, door.inside, door.outside);
            ModLog.Debug(FleaInsideTrip.SetsOffLine(name, slime.Kind.ToString(), DoorLanding.Label(door.id), tr.Outside!.Value, tr.InsideRoute!.Value,
                slime.ScavAboard(round) ? "from the ship" : "from outside"));
            slime.Sync?.FleaCall();
            return true;
        }

        /// <summary>A Rescue Slime that can go in for the flea: grown, free, door size, not busy, not on another job.</summary>
        private static bool TripEligible(BusinessGooAI g, PlayerControllerB player, bool current)
        {
            var sync = g.Sync;
            if (sync == null || !g.IsSpawned || g.isEnemyDead || !sync.Grown.Value || g.Kind != SlimeType.Rescue || g.IsTooBig) return false;
            if (!player.isInsideFactory || !(current ? true : ClingerFeed.SlimeFree(sync))) return false;
            if (g.IsAway || g.Captured || g.IsFloating || g.InChain || ShipChainHost.Holds(g)) return false;
            if (SlimeEjection.IsEjecting(sync) || g.Fleeing || GoodForBusiness.Patches.ShipRecall.Active) return false;
            if (g.FleaTripBusyElsewhere) return false;
            if (!current && (g.FleaTarget != null || g.FleaTripActive)) return false;
            return true;
        }

        /// <summary>The slime is free to walk to the player now. A slime that already walks to this player stays eligible.</summary>
        private static bool Eligible(BusinessGooAI g, ulong fleaId, PlayerControllerB player, bool current)
        {
            var sync = g.Sync;
            if (sync == null || !g.IsSpawned || g.isEnemyDead || !sync.Grown.Value || !ClingerFeed.SlimeFree(sync)) return false;
            if (g.IsAway || g.Captured || g.IsFloating || g.InChain || ShipChainHost.Holds(g)) return false;
            if (SlimeEjection.IsEjecting(sync) || SlimeLaunch.IsLaunching(sync)) return false;
            if (g.Fleeing || GoodForBusiness.Patches.ShipRecall.Active) return false;
            if (GaveUp.Contains((fleaId, g.NetworkObjectId))) return false;
            if (g.FleaTarget != null && !(current && g.FleaTarget == player)) return false;
            if (g.InFacility != player.isInsideFactory) return false;
            if (g.IsTooBig && player.isInsideFactory) return false;
            return true;
        }
    }
}
