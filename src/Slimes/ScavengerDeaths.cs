using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>One crewmate death a Scavenger Slime may fetch.</summary>
    internal sealed class DeathRecord
    {
        public int Player;
        public float Time;
        public bool Inside;
        public Vector3 Place;
        public string Source = "";
        public bool Reported;
        public bool Wrapped;
        public bool Hung;
        public Vector3? Cocoon;
        public bool GameFlag;
        public string? BodyProblem;
        public bool CanFetchItems => Items.Exists(it =>
            it != null && !it.deactivated && !it.isHeld && !it.isHeldByEnemy && !it.isInShipRoom && !it.isInElevator &&
            it.NetworkObject != null && it.NetworkObject.IsSpawned && !FinishedCargo.Contains(it) &&
            (Inside ? it.isInFactory : Vector3.Distance(it.transform.position, Place) <= 10f));
        public string? LastReason;
        public float RetryReachAt;
        public float RetryEntryAt;
        public float ReportedAt;
        public int Tries;
        public DeathTrip LastTrip;
        public List<GrabbableObject> Items = new List<GrabbableObject>();
    }

    /// <summary>
    /// Host only. Watches the crew. While a player lives, it keeps the list of items in their slots.
    /// When the player dies, that list becomes the items to bring back. No game RPC is patched.
    /// </summary>
    internal static class ScavengerDeaths
    {
        /// <summary>A body needs a moment to spawn before it can be fetched.</summary>
        public const float SettleSeconds = 2.5f;

        private static readonly DeathQueue Queue = new DeathQueue();
        private static readonly Dictionary<int, DeathRecord> Records = new Dictionary<int, DeathRecord>();
        private static readonly Dictionary<int, DeathRecord> Snapshots = new Dictionary<int, DeathRecord>();
        private static readonly HashSet<int> Known = new HashSet<int>();
        private static float _next;

        /// <summary>Changes when a death record is added or removed. A napping Scavenger wakes on it.</summary>
        public static int Generation => Records.Count * 31 + Known.Count;

        public static void Clear()
        {
            Queue.Clear();
            Records.Clear();
            Snapshots.Clear();
            Known.Clear();
        }

        /// <summary>Call from any Scavenger tick. It runs at most twice a second.</summary>
        public static void Poll(StartOfRound round)
        {
            if (Time.time < _next) return;
            _next = Time.time + 0.5f;
            if (round.inShipPhase) { Clear(); return; }
            var players = round.allPlayerScripts;
            for (int i = 0; i < players.Length; i++)
            {
                var p = players[i];
                if (p == null) continue;
                if (!p.isPlayerDead)
                {
                    if (!p.isPlayerControlled) continue;
                    if (Known.Remove(i)) { Queue.Remove(i); Records.Remove(i); }
                    if (!Snapshots.TryGetValue(i, out var snap)) Snapshots[i] = snap = new DeathRecord { Player = i };
                    snap.Items.Clear();
                    if (p.ItemSlots != null)
                        foreach (var it in p.ItemSlots) if (it != null) snap.Items.Add(it);
                    // Hung to Dry forgets dead players. Keep the last live report.
                    snap.Wrapped = HungToDryApi.Available && HungToDryApi.IsWrapped(p);
                    snap.Hung = snap.Wrapped && HungToDryApi.IsHung(p);
                    snap.Cocoon = snap.Wrapped ? HungToDryApi.CocoonPosition(p) : null;
                    continue;
                }
                // A dead player who left the lobby leaves a slot nobody can fetch from. Drop its record.
                if (p.disconnectedMidGame)
                {
                    if (Known.Remove(i)) { Queue.Remove(i); Records.Remove(i); }
                    Snapshots.Remove(i);
                    continue;
                }
                if (Known.Add(i))
                {
                    if (!Snapshots.TryGetValue(i, out var rec)) rec = new DeathRecord { Player = i };
                    Snapshots.Remove(i);
                    rec.Time = Time.time;
                    rec.GameFlag = p.isInsideFactory;
                    rec.Place = rec.Cocoon ?? p.transform.position;
                    Recheck(rec);
                    Records[i] = rec;
                    Queue.Add(i, rec.Time);
                }
                var death = Records[i];
                if (death.Reported)
                {
                    Retry(round, i, death);
                    continue;
                }
                if (Time.time - death.Time < SettleSeconds) continue;
                // Give the ragdoll time to spawn before reporting that nothing can be taken.
                bool originalSide = death.Inside;
                string originalSource = death.Source;
                bool moved = Recheck(death);
                var pick = Assign(round, death, true);
                string result = pick.reason;
                if (moved) result = $"The body is now {(death.Inside ? "inside" : "outside")} by {death.Source}. {result}";
                ModLog.Debug(ScavengerDeathRules.Line(i, moved ? originalSide : death.Inside,
                    moved ? originalSource : death.Source, death.GameFlag, death.Wrapped, death.Hung, death.Items.Count,
                    result));
                death.Reported = true;
                death.ReportedAt = Time.time;
                death.LastReason = pick.reason;
                death.LastTrip = pick.trip;
                if (death.BodyProblem != null && !death.CanFetchItems) Queue.Remove(i);
            }
        }

        /// <summary>No trip could start at the death. Look again every few seconds for a while: a Scavenger may come free or land.</summary>
        private static void Retry(StartOfRound round, int player, DeathRecord death)
        {
            if (death.LastTrip != DeathTrip.None || !ScavengerDeathRetry.Due(death.ReportedAt, death.Tries, Time.time)) return;
            if (Queue.Next(p => p == player) < 0) return; // a trip took it, or the body cannot be fetched
            death.Tries++;
            Recheck(death);
            var pick = Assign(round, death, true);
            death.LastTrip = pick.trip;
            death.LastReason = pick.reason;
            ModLog.Debug($"Scavenger: crewmate {player} retry {death.Tries}/{ScavengerDeathRetry.MaxRetries}: " +
                (pick.trip == DeathTrip.None ? "no trip. " : "a trip can start. ") + pick.reason + ".");
        }

        public static Vector3 BodyPos(DeadBodyInfo body)
        {
            if (body.bodyParts != null && body.bodyParts.Length > 0 && body.bodyParts[0] != null) return body.bodyParts[0].transform.position;
            return body.transform.position;
        }

        public static bool Recheck(DeathRecord rec)
        {
            var body = SlimeCarry.BodyOf(rec.Player);
            var grab = body != null ? body.grabBodyObject : null;
            rec.BodyProblem = ScavengerDeathRules.BodyProblem(body != null, body != null && body.deactivated,
                grab != null && (grab.isHeld || grab.isHeldByEnemy));
            bool wasInside = rec.Inside;
            if (body != null && !body.deactivated)
            {
                rec.Place = BodyPos(body);
                (rec.Inside, rec.Source) = ScavengerDeathRules.Decide(GooSpawner.InFacilityAt(rec.Place), null, false);
            }
            else if (rec.Source.Length == 0)
            {
                bool inside = GooSpawner.InFacilityAt(rec.Place);
                (rec.Inside, rec.Source) = ScavengerDeathRules.Decide(null, rec.Cocoon.HasValue ? inside : (bool?)null, inside);
            }
            return wasInside != rec.Inside;
        }

        private static (DeathTrip trip, string reason) Assign(StartOfRound round, DeathRecord rec, bool log = false)
        {
            var inp = new ScavengerDeathRules.DeathInputs
            {
                Inside = rec.Inside,
                Problem = rec.BodyProblem,
                Items = rec.BodyProblem == null || rec.CanFetchItems ? rec.Items.Count : 0,
                EntersFacility = GoodForBusinessPlugin.ModConfig.ScavengerEntersFacility.Value,
            };
            bool access = false;
            foreach (var goo in GooSpawner.Live)
            {
                if (goo == null || goo.Kind != SlimeType.Scavenger || goo.isEnemyDead || goo.Captured ||
                    goo.ScavInFacility || goo.JobFleeActive || goo.JobBusy) continue;
                bool waiting = goo.IsOnRoof || LandingLaunchHost.WaitsForSpot(goo) || goo.IsFloating;
                if (goo.IsTooBig)
                {
                    if (waiting) { inp.BigWaiting = true; continue; }
                    inp.FreeBig = true;
                    inp.MainDoorReachable |= rec.Inside && Time.time >= rec.RetryReachAt && goo.ScavMainDoor(round).HasValue;
                }
                else if (rec.Inside && !waiting)
                {
                    inp.FreeGrown = true;
                    if (!access)
                    {
                        access = true;
                        (inp.EntranceCount, inp.ReachableEntrances, inp.NearestEntrance, inp.NearestWhy) = goo.ScavEntranceAccess(round);
                    }
                }
            }
            if (!access && rec.Inside)
                foreach (var goo in GooSpawner.Live)
                    if (goo != null && goo.Kind == SlimeType.Scavenger && !goo.isEnemyDead && !goo.ScavInFacility)
                    {
                        (inp.EntranceCount, inp.ReachableEntrances, inp.NearestEntrance, inp.NearestWhy) = goo.ScavEntranceAccess(round);
                        break;
                    }
            if (log) ModLog.Debug(ScavengerDeathRules.InputsLine(rec.Player, inp));
            return ScavengerDeathRules.Pick(inp);
        }

        public static void Explain(DeathRecord rec, string reason)
        {
            if (rec.LastReason == reason) return;
            rec.LastReason = reason;
            ModLog.Debug($"Scavenger: crewmate {rec.Player}, {reason}.");
        }

        /// <summary>Keep outside deaths queued when a grown slime looks for an inside body.</summary>
        public static DeathRecord? Claim(StartOfRound round, bool tooBig)
        {
            int id = Queue.Next(player =>
            {
                var rec = Records[player];
                if (!rec.Reported || (!tooBig && Time.time < rec.RetryEntryAt)) return false;
                if (Recheck(rec)) Explain(rec, $"the body is now {(rec.Inside ? "inside" : "outside")} by {rec.Source}");
                var pick = Assign(round, rec);
                if (pick.trip == DeathTrip.None)
                {
                    if (rec.BodyProblem != null) Explain(rec, pick.reason);
                    return false;
                }
                return tooBig ? pick.trip != DeathTrip.Enter : pick.trip == DeathTrip.Enter;
            });
            if (id < 0) return null;
            Queue.Remove(id);
            return Records[id];
        }

        /// <summary>A trip ended without the load. The death goes back in the queue, with its first time.</summary>
        public static void Release(DeathRecord rec)
        {
            if (!Records.TryGetValue(rec.Player, out var current) || current != rec) return;
            Queue.Add(rec.Player, rec.Time);
        }
    }
}
