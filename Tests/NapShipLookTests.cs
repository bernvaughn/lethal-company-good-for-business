using System.IO;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class NapShipLookTests
    {
        private static string Root()
        {
            string? root = Directory.GetCurrentDirectory();
            while (root != null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
            Assert.NotNull(root);
            return root!;
        }

        [Fact]
        public void LookRuleTruthTable()
        {
            Assert.False(NapRules.LookWakesNapper(true, true));
            Assert.True(NapRules.LookWakesNapper(true, false));
            Assert.False(NapRules.LookWakesNapper(false, false));
            Assert.False(NapRules.LookWakesNapper(false, true));
            Assert.Equal(8f, NapRules.LookWakeMeters);
            Assert.Equal(2f, NapRules.LookHoldSeconds);
        }

        [Fact]
        public void GlanceShorterThanTheHoldDoesNotWake()
        {
            var h = new NapRules.LookHold();
            bool woke = false;
            for (float t = 0f; t < NapRules.LookHoldSeconds - 0.25f; t += 0.25f) woke |= h.Step(true, 0.25f);
            Assert.False(woke);
        }

        [Fact]
        public void HeldLookOfTheFullTimeWakes()
        {
            var h = new NapRules.LookHold();
            bool woke = false;
            for (int i = 0; i < 8; i++) woke = h.Step(true, NapRules.LookHoldSeconds / 8f);
            Assert.True(woke);
        }

        [Fact]
        public void LookingAwayOrAtAnotherSlimeRestartsTheCount()
        {
            var a = new NapRules.LookHold();
            a.Step(true, NapRules.LookHoldSeconds * 0.9f);
            Assert.False(a.Step(false, 0.1f)); // looked away, or the crosshair moved to another slime
            Assert.Equal(0f, a.Held);
            Assert.False(a.Step(true, NapRules.LookHoldSeconds * 0.5f)); // restarted: half the hold is not enough
            Assert.True(a.Step(true, NapRules.LookHoldSeconds * 0.5f));
        }

        [Fact]
        public void ClientCountsTheHoldBeforeSendingTheRequest()
        {
            var t = File.ReadAllText(Path.Combine(Root(), "src", "Slimes", "BabySlime.cs"));
            int step = t.IndexOf("_lookHold.Step(", System.StringComparison.Ordinal);
            int call = t.IndexOf("NapWakeServerRpc()", System.StringComparison.Ordinal);
            Assert.True(step > 0 && step < call);
        }

        [Fact]
        public void HostRefusesLookOnTheShipBeforeWaking()
        {
            var t = File.ReadAllText(Path.Combine(Root(), "src", "Slimes", "SlimeNetworkSync.cs"));
            int rpc = t.IndexOf("public void NapWakeServerRpc", System.StringComparison.Ordinal);
            int wake = t.IndexOf("WakeNap(WakeReason.Look)", rpc, System.StringComparison.Ordinal);
            int rule = t.IndexOf("LookWakesNapper", rpc, System.StringComparison.Ordinal);
            int ship = t.IndexOf("NapOnShip", rpc, System.StringComparison.Ordinal);
            Assert.True(rpc > 0 && rule > rpc && ship > rpc && rule < wake && ship < wake);
        }

        [Fact]
        public void ClientSendsNoLookRequestOnTheShipAndRpcHasOneCaller()
        {
            var src = Path.Combine(Root(), "src");
            var callers = Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)
                .Where(f => File.ReadAllText(f).Contains("NapWakeServerRpc()")).Select(Path.GetFileName).ToArray();
            Assert.Equal(new[] { "BabySlime.cs" }, callers);
            var t = File.ReadAllText(Path.Combine(src, "Slimes", "BabySlime.cs"));
            int call = t.IndexOf("NapWakeServerRpc()", System.StringComparison.Ordinal);
            int gate = t.LastIndexOf("NapOnShip", call, System.StringComparison.Ordinal);
            Assert.True(gate > 0 && t.LastIndexOf("return;", call, System.StringComparison.Ordinal) > gate);
        }

        [Fact]
        public void OtherWakesCarryNoShipGate()
        {
            var src = Path.Combine(Root(), "src");
            foreach (var f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
                foreach (var l in File.ReadAllLines(f).Where(l => l.Contains("WakeNap(WakeReason.") && !l.Contains("WakeReason.Look")))
                    Assert.DoesNotContain("OnShip", l);
        }
    }
}
