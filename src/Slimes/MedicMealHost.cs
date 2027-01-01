using System.Collections.Generic;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A hurt slime with nothing to do eats from a too-big Medic. On a moon the slime walks to the Medic
    /// (<see cref="BusinessGooAI.MedicTarget"/>); on the chain and in orbit it bites from where it is.
    /// </summary>
    internal static class MedicMealHost
    {
        private const float ReachMargin = 0.8f;
        private const float Interval = 0.25f;

        private static readonly MedicQueue Queue = new MedicQueue();
        private static readonly Dictionary<ulong, float> NextBite = new Dictionary<ulong, float>();
        private static readonly HashSet<ulong> Refused = new HashSet<ulong>(); // Medics already logged as too small this landing
        private static readonly Dictionary<ulong, float> MedicNext = new Dictionary<ulong, float>();
        private static readonly List<BusinessGooAI> Medics = new List<BusinessGooAI>();
        private static readonly List<(float, int, bool)> Near = new List<(float, int, bool)>();
        private static int _frame = -1;
        private static float _next;
        private static int _landing = -1;

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        public static void Reset()
        {
            Queue.Clear();
            NextBite.Clear();
            MedicNext.Clear();
            Refused.Clear();
            _landing = -1;
        }

        public static void Tick(StartOfRound round)
        {
            if (!IsHost || _frame == Time.frameCount) return;
            _frame = Time.frameCount;
            if (Time.time < _next) return;
            _next = Time.time + Interval;
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (_landing != SlimeLaunch.LandingId) { _landing = SlimeLaunch.LandingId; Refused.Clear(); MedicNext.Clear(); }

            int step = MedicBites.HealthStep(SlimeHealth.ForStage(SlimeHealth.Parse(Configuration.SessionSettings.Get(cfg.GrownSlimeHealthPerSizeStage)), 0), Configuration.SessionSettings.Get(cfg.MedicBiteSteps));
            Medics.Clear();
            bool on = cfg.SlimesEatGiantMedic.Value;
            foreach (var g in GooSpawner.Live)
            {
                if (g == null || !g.IsSpawned) continue;
                bool grown = g.Sync != null && g.Sync.Grown.Value;
                if (MedicMeal.IsEdible(g.Kind, grown, g.IsTooBig, g.isEnemyDead, on) && MedicMeal.CanGiveBite(g.enemyHP, step)) Medics.Add(g);
            }
            var alive = new HashSet<ulong>();
            foreach (var g in GooSpawner.Live) if (g != null && g.IsSpawned && !g.isEnemyDead) alive.Add(g.NetworkObjectId);
            Queue.Prune(alive);

            var all = GooSpawner.Live.ToArray();
            var fractions = new List<(int hp, int full)>();
            foreach (var g in all) fractions.Add(g == null ? (1, 0) : (g.enemyHP, g.FullHealthNow));
            foreach (int ei in MedicMeal.EatOrder(fractions))
            {
                var eater = all[ei];
                if (eater == null || !eater.IsSpawned) continue;
                ulong id = eater.NetworkObjectId;
                var place = PlaceOf(round, eater);
                var info = new EaterInfo
                {
                    Kind = eater.Kind,
                    Grown = eater.Sync != null && eater.Sync.Grown.Value,
                    Dead = eater.isEnemyDead,
                    Captured = eater.Sync != null && eater.Sync.IsCaptured && !StackHost.IsOwnHold(eater.Sync),
                    OnJob = !eater.HurtIdle(),
                    Fleeing = false,
                    Recall = false,
                    Health = eater.enemyHP,
                    Full = eater.FullHealthNow,
                    BiteHeal = cfg.MedicSlimeBiteHeal.Value,
                    Place = place
                };
                if (Medics.Count == 0 || !MedicMeal.WantsToEat(info) ) { Drop(eater); continue; }

                BusinessGooAI? medic = null;
                float best = float.MaxValue;
                foreach (var m in Medics)
                {
                    if (!MedicMeal.CanEatFrom(id, m.NetworkObjectId)) continue;
                    float d = (m.transform.position - eater.transform.position).sqrMagnitude;
                    if (d < best) { best = d; medic = m; }
                }
                if (medic == null) { Drop(eater); continue; }

                bool ranged = place != MealPlace.Outdoors || medic.IsOrbiting;
                if (ranged)
                {
                    eater.MedicTarget = null;
                    if (place == MealPlace.Outdoors) { Release(eater); continue; } // the Medic is in the air, the eater on the ground
                    float dist = (medic.transform.position - eater.transform.position).magnitude;
                    if (!MedicMeal.InOrbitRange(dist, cfg.SlimeBiteOrbitMeters.Value)) { Release(eater); continue; }
                    if (!Queue.TryClaim(medic.NetworkObjectId, id)) continue;
                    TryBite(round, eater, medic, true);
                    continue;
                }

                // On a moon: walk to the Medic. The nearest to arrive holds the Medic; the others wait at the ring.
                eater.WakeNap(WakeReason.Job);
                eater.MedicTarget = medic;
                float flat = Flat(medic.transform.position, eater.transform.position);
                float ring = MedicMeal.WaitRing(medic.BodyRadiusPublic);
                var holder = Queue.HolderOf(medic.NetworkObjectId);
                if (holder == null && flat <= ring + 0.7f) Queue.TryClaim(medic.NetworkObjectId, id);
                holder = Queue.HolderOf(medic.NetworkObjectId);
                eater.MedicWait = holder.HasValue && holder.Value != id;
                if (holder == id && !eater.Hopping
                    && MedicMeal.InReach(flat, medic.BodyRadiusPublic, eater.BodyRadiusPublic, ReachMargin))
                    TryBite(round, eater, medic, false);
            }
        }

        private static float Flat(Vector3 a, Vector3 b) { var d = a - b; d.y = 0f; return d.magnitude; }

        private static void Drop(BusinessGooAI eater)
        {
            eater.MedicTarget = null;
            eater.MedicWait = false;
            Release(eater);
        }

        private static void Release(BusinessGooAI eater) => Queue.Release(eater.NetworkObjectId);

        private static MealPlace PlaceOf(StartOfRound round, BusinessGooAI g)
        {
            if (g.isEnemyDead || g.IsAway || g.InFacility) return MealPlace.Other;
            if (g.InChain) return MealPlace.Chain;
            if (g.IsOrbiting) return MealPlace.Orbit;
            bool aboard = g.AboardNow(round);
            if (round.inShipPhase) return aboard ? MealPlace.Orbit : MealPlace.Other;
            return aboard ? MealPlace.Other : MealPlace.Outdoors;
        }

        private static bool PlayerNear(StartOfRound round, Vector3 at)
        {
            Near.Clear();
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled) continue;
                Near.Add(((p.transform.position - at).magnitude, p.health, p.isPlayerDead));
            }
            return MedicMeal.PlayerBlocks(Near);
        }

        private static void TryBite(StartOfRound round, BusinessGooAI eater, BusinessGooAI medic, bool ranged)
        {
            ulong id = eater.NetworkObjectId;
            if (NextBite.TryGetValue(id, out var due) && Time.time < due) return;
            if (MedicNext.TryGetValue(medic.NetworkObjectId, out var mdue) && Time.time < mdue) return;
            if (PlayerNear(round, medic.transform.position)) return; // players first
            var cfg = GoodForBusinessPlugin.ModConfig;
            int step = MedicBites.HealthStep(SlimeHealth.ForStage(SlimeHealth.Parse(Configuration.SessionSettings.Get(cfg.GrownSlimeHealthPerSizeStage)), 0), Configuration.SessionSettings.Get(cfg.MedicBiteSteps));
            int medicBefore = medic.enemyHP;
            var verdict = MedicMeal.Check(medicBefore, step, eater.enemyHP, eater.FullHealthNow);
            if (verdict == SlimeBiteVerdict.Whole) { Drop(eater); return; }
            string kind = Growth.KindName(eater.Kind);
            if (verdict == SlimeBiteVerdict.TooSmall)
            {
                if (Refused.Add(medic.NetworkObjectId))
                    ModLog.Debug(MedicMeal.RefusalLine(kind, medicBefore, medic.FullHealthNow));
                Drop(eater);
                return;
            }
            NextBite[id] = Time.time + cfg.SlimeBiteGapSeconds.Value;
            MedicNext[medic.NetworkObjectId] = Time.time + cfg.SlimeBiteGapSeconds.Value;
            int eaterBefore = eater.enemyHP;
            medic.SetHealth(medicBefore - step);
            eater.SetHealth(MedicBites.HealedHealth(eaterBefore, cfg.MedicSlimeBiteHeal.Value, eater.FullHealthNow));
            if (!ranged) medic.HoldStill(cfg.SlimeBiteGapSeconds.Value + 1f);
            eater.Celebrate(DanceReason.AteFromMedic);
            eater.Sync?.MedicMealClientRpc(medic.NetworkObject, ranged);
            Release(eater); // the next tick hands the Medic to the most hurt slime
            ModLog.Debug(MedicMeal.LogLine(kind, eater.enemyHP - eaterBefore, eater.enemyHP, eater.FullHealthNow, medic.enemyHP, medic.FullHealthNow));
        }
    }
}
