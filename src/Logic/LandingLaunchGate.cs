using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What the landing launch knows about one too-big slime.</summary>
    public struct LandingLaunchFacts
    {
        public bool TooBig, Alive, Captured, Away, InFacility, OnShip;
        public bool AlreadyLaunched, Launching, OnRoof, Hopping, Recall;
        public bool PorterActive, JobBusy;
        public bool Floating, AtDeck;
    }

    public enum LaunchGateStep { Ready, Wait, NotPresent }

    /// <summary>
    /// Which too-big slimes join the landing launch. A job never keeps a slime out of the plan: the leftover job is ended instead.
    /// Only a short state (hopping, in flight, recall walk) makes it wait.
    /// </summary>
    public static class LandingLaunchGate
    {
        /// <summary>True when the slime counts as present: too big, alive, free and on the ship.</summary>
        public static bool Present(in LandingLaunchFacts f) =>
            f.TooBig && f.Alive && !f.Captured && !f.Away && !f.InFacility && f.OnShip;

        public static LaunchGateStep Decide(in LandingLaunchFacts f, out string reason, out string? endJob)
        {
            reason = "";
            endJob = null;
            if (!Present(f)) { reason = "not on the ship"; return LaunchGateStep.NotPresent; }
            if (f.AlreadyLaunched) { reason = "already launched"; return LaunchGateStep.NotPresent; }
            if (f.OnRoof) { reason = "waiting above the roof"; return LaunchGateStep.NotPresent; }
            if (f.Recall) { reason = "recall walk"; return LaunchGateStep.Wait; }
            if (f.Launching) { reason = "in flight"; return LaunchGateStep.Wait; }
            if (f.Hopping) { reason = "hopping"; return LaunchGateStep.Wait; }
            if (!f.Floating && !f.AtDeck) { reason = "not on the deck"; return LaunchGateStep.Wait; }
            endJob = f.PorterActive ? "Porter run" : f.JobBusy ? "job" : null;
            return LaunchGateStep.Ready;
        }
    }

    /// <summary>The counts and the wording of the landing launch lines.</summary>
    public static class LandingLaunchLines
    {
        public static string Reasons(IEnumerable<string> reasons)
        {
            var count = new SortedDictionary<string, int>();
            foreach (var r in reasons) count[r] = count.TryGetValue(r, out int n) ? n + 1 : 1;
            var parts = new List<string>();
            foreach (var kv in count) parts.Add($"{kv.Key}: {kv.Value}");
            return string.Join(", ", parts);
        }

        public static string Plan(int present, int launched, int roof, int waiting, string waitingWhy) =>
            $"Landing launch: {present} too-big slimes present, {launched} launched, {roof} above the roof, {waiting} not ready" +
            (waiting > 0 ? $" ({waitingWhy})" : "");

        public static string End(int present, int planned, int late, int roof, int missed, string missedWhy) =>
            $"Landing launch: end, {present} present, {planned} in the plan, {late} launched late, {roof} above the roof, {missed} not launched" +
            (missed > 0 ? $" ({missedWhy})" : "");

        /// <summary>The one line per landing on the Company moon. door is "found", "guessed" or "none".</summary>
        public static string Gordion(int probeGround, int walkGround, int placed, int tooBig, int looseSpots, int roofAtPlan, int roofNow, string door, float dx, float dy, float dz) =>
            $"Gordion landing: probe {probeGround} ground ({walkGround} walk-map ground), first plan {placed} of {tooBig} too-big ({looseSpots} probe-only), {roofAtPlan} above the roof at the first plan, {roofNow} still there, " +
            (door == "none" ? "casino entrance none" : FormattableString.Invariant($"casino entrance {door} at ({dx:0.0}, {dy:0.0}, {dz:0.0})"));

        public static string Late(string kind, string reason) => $"Landing launch: late, {kind}: {reason}";

        public static string Leftover(string kind, string size, IReadOnlyList<string> jobs, string reason) =>
            $"Leftover job ended ({kind}, {size}): {string.Join(", ", jobs)}; reason: {reason}.";
    }
}
