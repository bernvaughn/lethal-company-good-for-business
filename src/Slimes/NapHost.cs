using System.Collections.Generic;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host. The one shared ticker for every napping slime. A napper runs nothing of its own: this class checks each one twice a second
    /// (NapWheel), fills the world signals once per check period, watches the ship edges, and runs the herd ticks that a sleeping herd
    /// would otherwise stop (landing launch, chain, orbit float).
    /// </summary>
    internal static class NapHost
    {
        private static readonly List<BusinessGooAI> Nappers = new List<BusinessGooAI>();
        private static readonly List<Vector2> PlayerSpots = new List<Vector2>();
        private static readonly ShipPhaseWatch Watch = new ShipPhaseWatch();
        private static readonly int[] Wakes = new int[System.Enum.GetValues(typeof(WakeReason)).Length];
        private static float _prev = -1f, _signalsAt = -100f, _playersAt = -100f;
        private static NapSignals _signals;

        public static NapSignals Signals => _signals;
        public static int Count => Nappers.Count;
        public static int Checks { get; private set; }
        public static int Probes { get; private set; }
        private static readonly int[] Refusals = new int[System.Enum.GetValues(typeof(NapRefusal)).Length];
        public static int RefusalCount(NapRefusal r) => Refusals[(int)r];
        public static void CountRefusal(NapRefusal r) => Refusals[(int)r]++;
        public static void CountProbe() => Probes++;

        /// <summary>The refusal counts, most frequent first: "Moving 40, Job 12".</summary>
        public static string RefusalText()
        {
            var parts = new List<KeyValuePair<NapRefusal, int>>();
            for (int i = 1; i < Refusals.Length; i++) if (Refusals[i] > 0) parts.Add(new KeyValuePair<NapRefusal, int>((NapRefusal)i, Refusals[i]));
            if (parts.Count == 0) return "none";
            parts.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Count && i < 4; i++) { if (i > 0) sb.Append(", "); sb.Append(parts[i].Key).Append(' ').Append(parts[i].Value); }
            return sb.ToString();
        }
        public static int WakeCount(WakeReason r) => Wakes[(int)r];

        public static void Register(BusinessGooAI goo) { if (!Nappers.Contains(goo)) Nappers.Add(goo); }
        public static void Unregister(BusinessGooAI goo) => Nappers.Remove(goo);
        public static void CountWake(WakeReason r) => Wakes[(int)r]++;

        public static void Reset() { Nappers.Clear(); _prev = -1f; System.Array.Clear(Refusals, 0, Refusals.Length); Probes = 0; }

        public static void Wake(BusinessGooAI? goo, WakeReason reason) { if (goo != null) goo.WakeNap(reason); }

        public static void WakeAll(WakeReason reason)
        {
            for (int i = Nappers.Count - 1; i >= 0; i--) { var g = Nappers[i]; if (g != null) g.WakeNap(reason); else Nappers.RemoveAt(i); }
        }

        /// <summary>Wakes the nappers whose body touches a flat circle. Used for a slime that lands on a sleeper.</summary>
        public static void WakeNear(Vector3 pos, float radius, WakeReason reason, BusinessGooAI? except = null)
        {
            for (int i = Nappers.Count - 1; i >= 0; i--)
            {
                var g = Nappers[i];
                if (g == null) { Nappers.RemoveAt(i); continue; }
                if (g == except) continue;
                var p = g.transform.position;
                if (NapRules.LandedOn(p.x - pos.x, p.z - pos.z, g.BodyRadiusPublic, radius)) g.WakeNap(reason);
            }
        }

        public static void WakeKind(SlimeType kind, WakeReason reason)
        {
            for (int i = Nappers.Count - 1; i >= 0; i--) { var g = Nappers[i]; if (g != null && g.Kind == kind) g.WakeNap(reason); }
        }

        // ---- shared per-period facts ----

        private static void RefreshPlayers(float now)
        {
            if (now - _playersAt < 0.2f) return;
            _playersAt = now;
            PlayerSpots.Clear();
            var round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.isPlayerControlled && !p.isPlayerDead)
                    PlayerSpots.Add(new Vector2(p.transform.position.x, p.transform.position.z));
        }

        public static bool PlayerWakes(Vector3 pos, float radius)
        {
            foreach (var s in PlayerSpots) if (NapRules.PlayerWakes(s.x - pos.x, s.y - pos.z, radius)) return true;
            return false;
        }

        public static bool PlayerBlocks(Vector3 pos, float radius)
        {
            RefreshPlayers(Time.time);
            foreach (var s in PlayerSpots) if (NapRules.PlayerBlocksNap(s.x - pos.x, s.y - pos.z, radius)) return true;
            return false;
        }

        public static bool MonsterWithin(BusinessGooAI goo, float distance)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null || round.SpawnedEnemies.Count == 0) return false;
            return goo.NapMonsterDistance() <= distance;
        }

        /// <summary>Signals no older than one check period. Called when a slime dozes, so its stored version is current.</summary>
        public static NapSignals FreshSignals()
        {
            FillSignals(Time.time, true);
            return _signals;
        }

        /// <summary>Signals no older than one check period, for the far think rate. Filled on demand.</summary>
        public static NapSignals SharedSignals()
        {
            FillSignals(Time.time, false);
            return _signals;
        }

        private static void FillSignals(float now, bool force)
        {
            if (!force && now - _signalsAt < NapRules.CheckSeconds) return;
            _signalsAt = now;
            var round = StartOfRound.Instance;
            if (round == null) return;
            bool any(SlimeType k) { foreach (var g in Nappers) if (g != null && g.Kind == k) return true; return false; }
            var s = new NapSignals();
            s.ItemGeneration = ItemSnapshot.Fingerprint();
            s.DropshipIncoming = DropshipOpenPatch.EventCount;
            if (any(SlimeType.Scavenger)) ScavengerDeaths.Poll(round);
            s.ScavengerDeaths = ScavengerDeaths.Generation;
            s.TurretEaten = TurretRiskSlots.EatenGeneration;
            s.CasinoPresent = CasinoWatch.Present ? 1 : 0;
            s.LandingId = SlimeLaunch.LandingId;
            s.CasinoInside = s.CasinoPresent == 1 && any(SlimeType.Casino) ? CasinoWatch.PlayersInside().Count : 0;
            s.DoorState = round.hangarDoorsClosed ? 1 : 0;
            s.Landed = (round.shipHasLanded ? 1 : 0) + (round.inShipPhase ? 2 : 0);
            if (any(SlimeType.Rescue)) RescueWatch.Tick(round);
            s.AnyWrapped = RescueWatch.AnyWrapped ? 1 : 0;
            int level = GoodForBusinessPlugin.ModConfig.HurtPlayerHealth.Value;
            int hurt = 0, inside = 0;
            if (round.allPlayerScripts != null)
                foreach (var p in round.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                    if (p.health < level) hurt++;
                    if (p.isInsideFactory) inside++;
                }
            s.AnyHurtPlayer = hurt;
            s.AnyInFacility = inside;
            s.HeadHome = BusinessGooAI.HeadHomeSignal();
            s.WanderSwitch = GoodForBusinessPlugin.ModConfig.SlimesWander.Value ? 1 : 0;
            var enemies = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
            int monsters = 0;
            if (enemies != null) foreach (var e in enemies) if (e != null && !e.isEnemyDead && !(e is BusinessGooAI)) monsters++;
            s.MonsterBand = monsters;
            _signals = s;
        }

        /// <summary>Called every frame by the ticker on the host.</summary>
        public static void Tick()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            if (Nappers.Count == 0) { _prev = Time.time; return; }
            using (FrameWatch.Time("nap check"))
            {
                float now = Time.time;
                var round = StartOfRound.Instance;
                if (round == null) return;
                // The herd ticks run once per frame by whoever gets here first. With every slime asleep this is the only caller.
                BusinessGooAI.HerdTick(round);
                var edge = Watch.Update(round.inShipPhase, round.shipHasLanded, round.hangarDoorsClosed, round.shipIsLeaving);
                if ((edge & ShipEdge.LandingStart) != 0) WakeAll(WakeReason.Landing);
                else if ((edge & ShipEdge.TakeOff) != 0) { WakeAll(WakeReason.TakeOff); ParadeHost.EndAll(ParadeLeave.TakeOff); }
                if (ShipRecall.Active) { WakeAll(WakeReason.Recall); ParadeHost.EndAll(ParadeLeave.Recall); }
                if (Nappers.Count == 0) { _prev = now; return; }
                float prev = _prev < 0f ? now - Time.deltaTime : _prev;
                _prev = now;
                FillSignals(now, false);
                RefreshPlayers(now);
                for (int i = Nappers.Count - 1; i >= 0; i--)
                {
                    var g = Nappers[i];
                    if (g == null) { Nappers.RemoveAt(i); continue; }
                    if (!NapWheel.Due(g.NetworkObjectId, prev, now, NapRules.CheckSeconds)) continue;
                    Checks++;
                    if (g.NapShouldWake(now, round, out var why)) g.WakeNap(why);
                }
            }
        }

        /// <summary>Slimes that show the nap: nappers plus riders of a napping base.</summary>
        public static int NappingTotal => Nappers.Count + StackHost.NappingRiders;

        public static string SummaryText() => $"napping {NappingTotal} (riders {StackHost.NappingRiders}), probes {Probes}, refused {RefusalText()}";
    }

    /// <summary>Runs the nap ticker. Added next to the CrumbsDriver.</summary>
    internal sealed class NapTicker : MonoBehaviour
    {
        private void Update()
        {
            try { NapHost.Tick(); }
            catch (System.Exception faultEx) { ModFault.Report("NapTicker.Update", faultEx); }
        }
    }
}
