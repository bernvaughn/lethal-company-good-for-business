using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Four times a second, switches off every active turret in range of a Distraction Slime of the right size and side,
    /// through the game's own <c>Turret.ToggleTurretEnabled(false)</c>, and switches it back on with <c>ToggleTurretEnabled(true)</c>
    /// after the last slime left and TurretReenableSeconds passed. It does not depend on what the slime is doing.
    /// </summary>
    public class TurretAuraDriver : MonoBehaviour
    {
        private const float ScanSeconds = 0.25f;
        private const float ListSeconds = 2f;
        private static readonly HoldBook Book = new HoldBook();
        private static readonly Dictionary<ulong, Turret> Held = new Dictionary<ulong, Turret>();
        private static readonly Dictionary<ulong, float> RefreshAt = new Dictionary<ulong, float>();
        private static readonly List<Turret> Known = new List<Turret>();
        private static float _nextScan, _nextList;

        /// <summary>When each turret fired and last hit a slime. Host only.</summary>
        internal static readonly TurretFireBook Fire = new TurretFireBook();

        internal static bool IsHeld(ulong id) => Book.IsHeld(id);

        /// <summary>The turrets seen in the last two seconds, active or held. Host only.</summary>
        internal static IReadOnlyList<Turret> Turrets => Known;

        /// <summary>Host only. The turrets the aura holds off that are within this slime's own aura range. For its beams.</summary>
        internal static void HeldInRange(BusinessGooAI goo, List<Turret> into)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (cfg == null || Held.Count == 0) return;
            float range = TurretAura.RangeFor(true, goo.IsTooBig, goo.InFacility, cfg.TurretDisableRangeTooBig.Value, cfg.TurretDisableRange.Value);
            if (range <= 0f) return;
            foreach (var kv in Held)
            {
                var t = kv.Value;
                if (t != null && t.IsSpawned && TurretAura.InReach(Vector3.Distance(goo.transform.position, t.transform.position), range, true)) into.Add(t);
            }
        }

        public static ulong IdOf(Turret t) => t.NetworkObjectId;

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("turret aura");
            try
            {
                var nm = NetworkManager.Singleton;
                var cfg = GoodForBusinessPlugin.ModConfig;
                if (nm == null || !nm.IsServer || cfg == null) return;
                if (Time.time < _nextScan) return;
                _nextScan = Time.time + ScanSeconds;
                try { Tick(cfg); }
                catch (System.Exception e) { ModLog.WarnEvery($"Turret aura problem: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TurretAuraDriver.Update", faultEx);
            }
        }

        private static void Tick(Configuration.PluginConfig cfg)
        {
            var round = StartOfRound.Instance;
            bool over = round == null || round.inShipPhase || round.shipIsLeaving;
            if (over)
            {
                TurretHoldWatch.ResetWaiters();
                TurretRiskSlots.ClearEaten();
                Fire.Clear();
                if (Book.Count > 0) ReleaseAll("round over");
                return;
            }
            if (!cfg.DisablesTurrets.Value)
            {
                if (Book.Count > 0) ReleaseAll("aura disabled");
                return;
            }
            if (Time.time >= _nextList)
            {
                _nextList = Time.time + ListSeconds;
                Known.Clear();
                foreach (var t in FindObjectsOfType<Turret>()) if (t != null && t.NetworkObject != null) Known.Add(t);
            }
            foreach (var t in Known)
            {
                if (t == null || !t.IsSpawned) continue;
                ulong id = IdOf(t);
                var mode = (TurretState)Mathf.Clamp((int)t.turretMode, 0, 3);
                Fire.Update(id, Time.time, t.turretActive && (mode == TurretState.Firing || mode == TurretState.Berserk), Book.IsHeld(id));
                if (DangerScan.FairAiTargetOf(t) is BusinessGooAI) Fire.NoteSlimeShot(id, Time.time);
            }
            var contacts = new List<AuraContact>();
            foreach (var goo in GooSpawner.Live)
            {
                if (goo == null || !goo.IsSpawned || goo.isEnemyDead || goo.Kind != SlimeType.Distraction || goo.Captured || goo.IsAway) continue;
                float range = TurretAura.RangeFor(true, goo.IsTooBig, goo.InFacility, cfg.TurretDisableRangeTooBig.Value, cfg.TurretDisableRange.Value);
                if (range <= 0f) continue;
                var at = goo.transform.position;
                foreach (var t in Known)
                {
                    if (t == null || !t.IsSpawned) continue;
                    ulong id = IdOf(t);
                    if (!t.turretActive && !Book.IsHeld(id)) continue;
                    float d = Vector3.Distance(at, t.transform.position);
                    if (d > range + TurretAura.HoldMarginMeters) continue;
                    contacts.Add(new AuraContact { Turret = id, Slime = goo.NetworkObjectId, Distance = d, Range = range });
                }
            }
            var pinned = new List<ulong>();
            var pinWho = new Dictionary<ulong, (string who, float m)>();
            foreach (var kv in Held)
                if (kv.Value != null && kv.Value.IsSpawned && BusinessGooAI.TurretPinned(kv.Value, out var who, out var m)) { pinned.Add(kv.Key); pinWho[kv.Key] = (who, m); }
            foreach (var ev in Book.Update(Time.time, contacts, cfg.TurretReenableSeconds.Value, pinned))
            {
                if (ev.Kind == HoldEventKind.Pin) { var w = pinWho.TryGetValue(ev.Turret, out var pw) ? pw : ("a slime", 0f); ModLog.Debug(TurretAura.PinLine(ev.Turret, w.Item1, w.Item2)); }
                else if (ev.Kind == HoldEventKind.Hold) Hold(ev);
                else Release(ev.Turret, ev.ReenableSeconds);
            }
            foreach (var id in new List<ulong>(Held.Keys))
            {
                if (Held[id] == null || !Held[id].IsSpawned) { Held.Remove(id); Book.Forget(id); RefreshAt.Remove(id); TurretAuraHold.Set(id, false, true); continue; }
                if (Time.time >= RefreshAt[id]) { RefreshAt[id] = Time.time + TurretAuraHold.RefreshSeconds; Send(Held[id], true); }
            }
        }

        private static Turret? Find(ulong id)
        {
            foreach (var t in Known) if (t != null && t.IsSpawned && IdOf(t) == id) return t;
            return null;
        }

        private static void Hold(HoldEvent ev)
        {
            var t = Find(ev.Turret);
            if (t == null) { Book.Forget(ev.Turret); return; }
            Held[ev.Turret] = t;
            RefreshAt[ev.Turret] = Time.time + TurretAuraHold.RefreshSeconds;
            TurretAuraHold.Set(ev.Turret, true, true);
            Send(t, true);
            t.ToggleTurretEnabled(false); // the vanilla switch-off: local state plus the server and client RPCs
            ModLog.Debug(TurretAura.HoldLine(ev.Turret, ev.Distance, ev.Range));
        }

        private static void Release(ulong id, float seconds)
        {
            Held.TryGetValue(id, out var t);
            Held.Remove(id);
            RefreshAt.Remove(id);
            TurretAuraHold.Set(id, false, true);
            TurretAuraHold.TakeSwallowed(id);
            if (t == null || !t.IsSpawned) return;
            Send(t, false);
            // A terminal code cooldown that is still running switches the turret on by itself.
            var term = t.GetComponentInChildren<TerminalAccessibleObject>();
            if (!t.turretActive && !(term != null && term.inCooldown)) t.ToggleTurretEnabled(true);
            DangerScan.Reset();
            ModLog.Debug(TurretAura.ReleaseLine(id, seconds));
        }

        private static void ReleaseAll(string why)
        {
            foreach (var id in Book.ReleaseAll()) Release(id, 0f);
            Held.Clear();
            RefreshAt.Clear();
            TurretAuraHold.Clear();
            ModLog.Debug("Distraction Slime turret holds end: " + why + ".");
        }

        private static void Send(Turret t, bool held)
        {
            var no = t.NetworkObject;
            if (no == null || !no.IsSpawned) return;
            foreach (var goo in GooSpawner.Live)
                if (goo != null && goo.IsSpawned) { goo.TurretHeldClientRpc(new NetworkObjectReference(no), held); return; }
        }
    }
}
