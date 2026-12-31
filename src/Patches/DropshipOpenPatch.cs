using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Host only. Records the items that the dropship spawns when its doors open, so a Porter Slime can carry them.
    /// This is the same child-count trick RandomDelivery uses, on vanilla code, so it needs no other mod.
    /// </summary>
    [HarmonyPatch(typeof(ItemDropship), nameof(ItemDropship.OpenShipDoorsOnServer))]
    internal static class DropshipOpenPatch
    {
        /// <summary>Items that came from the dropship this round.</summary>
        public static readonly HashSet<GrabbableObject> Delivered = new HashSet<GrabbableObject>();
        private static int _before;

        /// <summary>One Porter at a time owns the job of opening the landed dropship.</summary>
        internal static readonly GoodForBusiness.Logic.DropshipClaim Claim = new GoodForBusiness.Logic.DropshipClaim();
        /// <summary>Set round the Porter's own call, so the open postfix can tell it from a player's.</summary>
        internal static bool OpenedByPorter;
        private static float _landedAt = -1f;

        /// <summary>Counts the announce and the landing of a dropship. A napping Porter or Forager wakes on a change.</summary>
        internal static int EventCount { get; private set; }

        /// <summary>The dropships of this landing: seen, who opened them, which left shut.</summary>
        internal static readonly GoodForBusiness.Logic.DropshipTally Tally = new GoodForBusiness.Logic.DropshipTally();
        private static float? _read, _observed;
        private static bool _readDone;
        private static float _announcedAt = -1f;

        private static void Say(string line)
        {
            ModLog.Debug(line);
        }

        /// <summary>How long a landed dropship stays: read from the game's Update code once, cut by a shorter observed stay.</summary>
        internal static float StaySeconds
        {
            get
            {
                if (!_readDone)
                {
                    _readDone = true;
                    try
                    {
                        var il = new List<(string, object?)>();
                        foreach (var ins in PatchProcessor.GetCurrentInstructions(AccessTools.Method(typeof(ItemDropship), "Update"))) il.Add((ins.opcode.Name, ins.operand));
                        _read = GoodForBusiness.Logic.DropshipTimer.LeaveSeconds(il);
                    }
                    catch (Exception e) { ModLog.Warn("Could not read the dropship timer: " + e.Message); }
                    Say("dropship stays " + GoodForBusiness.Logic.DropshipTimer.Effective(_read, null) + " s " + (_read.HasValue ? "(read from the game)" : "(not found, 30 s assumed)"));
                }
                return GoodForBusiness.Logic.DropshipTimer.Effective(_read, _observed);
            }
        }

        /// <summary>The dropship that is coming down or lying shut. Host only. landed is false during the descent. False when none.</summary>
        internal static bool TryGetIncoming(out ItemDropship ship, out bool landed, out float timeLeft)
        {
            ship = null!;
            landed = false;
            timeLeft = StaySeconds;
            var d = UnityEngine.Object.FindObjectOfType<ItemDropship>();
            if (d == null || d.shipDoorsOpened || d.deliveringVehicle || !(d.shipLanded || d.deliveringOrder)) return false;
            ship = d;
            landed = d.shipLanded;
            if (landed && _landedAt >= 0f) timeLeft = Math.Max(0f, StaySeconds - (Time.time - _landedAt));
            return true;
        }

        /// <summary>Host only. The dropship is announced: start the Porters now, not after it has landed.</summary>
        [HarmonyPatch(typeof(ItemDropship), nameof(ItemDropship.LandShipOnServer))]
        internal static class AnnouncePatch
        {
            [HarmonyPostfix]
            private static void Postfix(ItemDropship __instance)
            {
                try
                {
                    try
                    {
                        if (__instance == null || __instance.deliveringVehicle) return;
                        Claim.Reset();
                        _landedAt = -1f;
                        _announcedAt = Time.time;
                        EventCount++;
                        Tally.NoteSeen();
                        Say("dropship announced (stays " + StaySeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s)");
                        GoodForBusiness.Slimes.PorterRun.DispatchDropship(__instance);
                    }
                    catch (Exception e) { ModLog.WarnEvery("Dropship announce failed: " + e.Message); }
                }
                catch (System.Exception faultEx)
                {
                    ModFault.Report("AnnouncePatch.Postfix", faultEx);
                }
            }
        }

        /// <summary>Host only. A dropship that leaves shut is counted, and its real stay time is kept.</summary>
        [HarmonyPatch(typeof(ItemDropship), nameof(ItemDropship.ShipLeave))]
        internal static class LeavePatch
        {
            [HarmonyPrefix]
            private static void Prefix(ItemDropship __instance)
            {
                try
                {
                    try
                    {
                        if (__instance == null || !__instance.shipLanded || __instance.shipDoorsOpened || __instance.deliveringVehicle || _landedAt < 0f) return;
                        float stayed = Time.time - _landedAt;
                        if (_observed == null || stayed < _observed) _observed = stayed;
                        var owner = Claim.Owner.HasValue ? "owner " + Claim.Owner + (Claim.Backup.HasValue ? ", backup " + Claim.Backup : "") : "no Porter went";
                        string why = owner + ", stayed " + stayed.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
                        Tally.NoteUnopened(why);
                        Say("dropship left unopened: " + why);
                        Claim.Reset();
                        _landedAt = -1f;
                    }
                    catch (Exception e) { ModLog.WarnEvery("Dropship leave watch failed: " + e.Message); }
                }
                catch (System.Exception faultEx)
                {
                    ModFault.Report("LeavePatch.Prefix", faultEx);
                }
            }
        }

        /// <summary>The landed, shut dropship and how long it has lain there. Host only. False when none waits.</summary>
        internal static bool TryGetLanded(out ItemDropship ship, out float landedFor)
        {
            ship = null!;
            landedFor = 0f;
            var d = UnityEngine.Object.FindObjectOfType<ItemDropship>();
            if (d == null || !d.shipLanded || d.shipDoorsOpened || d.deliveringVehicle) { if (d == null || !d.shipLanded) _landedAt = -1f; return false; }
            if (_landedAt < 0f) _landedAt = Time.time;
            ship = d;
            landedFor = Time.time - _landedAt;
            return true;
        }

        [HarmonyPatch(typeof(ItemDropship), nameof(ItemDropship.ShipLandedAnimationEvent))]
        internal static class LandedPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                try
                {
                    _landedAt = Time.time;
                    EventCount++;
                    Say("dropship landed (" + (_announcedAt >= 0f ? (Time.time - _announcedAt).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after it was announced" : "not announced") + ")");
                    if (!Claim.Owner.HasValue) Claim.Reset();
                }
                catch (System.Exception faultEx)
                {
                    ModFault.Report("LandedPatch.Postfix", faultEx);
                }
            }
        }

        [HarmonyPrefix]
        private static void Prefix()
        {
            try
            {
                try
                {
                    Tally.NoteOpened(OpenedByPorter);
                    if (!OpenedByPorter && Claim.Owner.HasValue && ModLog.DebugOn)
                        ModLog.Debug("Porter Slime: a player opened the dropship first.");
                    Claim.Reset();
                    _landedAt = -1f;
                    var props = StartOfRound.Instance != null ? StartOfRound.Instance.propsContainer : null;
                    _before = props != null ? props.childCount : 0;
                }
                catch (Exception e) { ModLog.WarnEvery("Dropship watch failed: " + e.Message); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LandedPatch.Prefix", faultEx);
            }
        }

        /// <summary>A new delivery clears an old give-up on every live Porter and shows the Porter in the jobs line.</summary>
        private static void NoteDelivery()
        {
            foreach (var goo in GoodForBusiness.Slimes.GooSpawner.Live)
            {
                if (goo == null || goo.Kind != GoodForBusiness.Core.SlimeType.Porter) continue;
                goo.PorterClearGaveUp();
                GoodForBusiness.Logic.JobCourage.Tally.Seen("Porter");
            }
        }

        /// <summary>
        /// Host only. The dropship never rolls a scrap value, so a bought egg would sell for 0. Give it the value a found egg gets,
        /// through the game's own value sync, so the host and every client agree and the scan text shows it.
        /// </summary>
        private static void ValueBoughtEggs(List<GrabbableObject> fresh)
        {
            try
            {
                var round = RoundManager.Instance;
                if (round == null || !GoodForBusinessPlugin.ModConfig.EggSoldInStore.Value) return;
                var refs = new List<Unity.Netcode.NetworkObjectReference>();
                var values = new List<int>();
                int raw = GoodForBusiness.Logic.EggKinds.RawScrapValue(GoodForBusinessPlugin.ModConfig.EggValue.Value);
                foreach (var g in fresh)
                {
                    if (!(g is GoodForBusiness.Egg.SlimeEggItem) || g.scrapValue != 0 || g.NetworkObject == null || !g.NetworkObject.IsSpawned) continue;
                    refs.Add(g.NetworkObject);
                    values.Add(GoodForBusiness.Logic.SlimeEggStore.BoughtValue(raw, round.scrapValueMultiplier));
                }
                if (refs.Count > 0) round.SyncScrapValuesClientRpc(refs.ToArray(), values.ToArray());
            }
            catch (Exception e) { ModLog.Warn("Could not set the value of a bought egg: " + e.Message); }
        }

        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                try
                {
                    var props = StartOfRound.Instance != null ? StartOfRound.Instance.propsContainer : null;
                    if (props == null) return;
                    int added = 0;
                    var fresh = new List<GrabbableObject>();
                    for (int i = _before; i < props.childCount; i++)
                    {
                        var g = props.GetChild(i).GetComponent<GrabbableObject>();
                        if (g != null && Delivered.Add(g)) { added++; fresh.Add(g); }
                    }
                    if (added > 0) NoteDelivery();
                    if (added > 0) ValueBoughtEggs(fresh);
                    if (added > 0)
                    {
                        ModLog.Debug($"Dropship opened: {added} delivered item(s) noted for Porter Slimes.");
                        foreach (var g in fresh)
                        {
                            string name = g.itemProperties != null ? g.itemProperties.itemName : g.name;
                            string? why = g.NetworkObject == null || !g.NetworkObject.IsSpawned ? "not spawned" : GoodForBusiness.Logic.PorterRules.LeftOutWhy(GoodForBusiness.Slimes.PorterRun.Facts(g, true));
                            ModLog.Debug(GoodForBusiness.Logic.PorterRules.PileLine(name, why));
                        }
                    }
                }
                catch (Exception e) { ModLog.WarnEvery("Dropship watch failed: " + e.Message); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LandedPatch.Postfix", faultEx);
            }
        }
    }
}
