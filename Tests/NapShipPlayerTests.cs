using System.IO;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using System.Linq;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class NapShipPlayerTests
    {
        private static NapInput Calm() => new NapInput { GrownOrTooBig = true, Alive = true, PlanResting = true };

        [Fact]
        public void OnShipTruthTable()
        {
            Assert.True(NapRules.OnShip(true, false, false, false));
            Assert.True(NapRules.OnShip(false, false, false, true));
            Assert.False(NapRules.OnShip(false, true, false, true));
            Assert.False(NapRules.OnShip(false, false, true, true));
            Assert.False(NapRules.OnShip(false, false, false, false));
        }

        [Fact]
        public void PlayerNearDoesNotRefuseANapOnTheShip()
        {
            var i = Calm();
            i.PlayerInside = true;
            Assert.Equal(NapRefusal.Player, NapRules.Refusal(i));
            i.OnShip = true;
            Assert.Equal(NapRefusal.None, NapRules.Refusal(i));
        }

        [Fact]
        public void PlayerNearWakesOnlyOffTheShip()
        {
            Assert.False(NapRules.PlayerWakesNapper(true, true));
            Assert.True(NapRules.PlayerWakesNapper(true, false));
            Assert.False(NapRules.PlayerWakesNapper(false, false));
        }

        [Fact]
        public void OffShipDistancesAreUnchanged()
        {
            Assert.True(NapRules.PlayerWakes(4f, 0f, 0f));
            Assert.False(NapRules.PlayerWakes(4.5f, 0f, 0f));
            Assert.True(NapRules.PlayerBlocksNap(6f, 0f, 0f));
            Assert.False(NapRules.PlayerBlocksNap(6.5f, 0f, 0f));
        }

        [Fact]
        public void EveryOtherBlockerStillRefusesOnTheShip()
        {
            var sets = new (System.Func<NapInput, NapInput> set, NapRefusal want)[]
            {
                (i => { i.GrownOrTooBig = false; return i; }, NapRefusal.NotGrown), (i => { i.Captured = true; return i; }, NapRefusal.Held),
                (i => { i.SeatRider = true; return i; }, NapRefusal.Rider), (i => { i.FedRecently = true; return i; }, NapRefusal.Fed),
                (i => { i.HopInFlight = true; return i; }, NapRefusal.Moving), (i => { i.HasJobOrTrip = true; return i; }, NapRefusal.Job),
                (i => { i.Fleeing = true; return i; }, NapRefusal.Fleeing), (i => { i.Launching = true; return i; }, NapRefusal.Launching),
                (i => { i.InShaft = true; return i; }, NapRefusal.Shaft), (i => { i.Recall = true; return i; }, NapRefusal.Recall),
                (i => { i.ShipInTransit = true; return i; }, NapRefusal.ShipTransit), (i => { i.Dancing = true; return i; }, NapRefusal.Dancing),
                (i => { i.CasinoOrCookingBusy = true; return i; }, NapRefusal.Busy), (i => { i.MonsterInside = true; return i; }, NapRefusal.Monster),
                (i => { i.BadPlace = true; return i; }, NapRefusal.BadPlace),
            };
            foreach (var c in sets)
            {
                var i = c.set(Calm());
                i.OnShip = true;
                i.PlayerInside = true;
                Assert.Equal(c.want, NapRules.Refusal(i));
            }
        }

        [Fact]
        public void OnlyTheNapCodeUsesTheShipFact()
        {
            string? root = Directory.GetCurrentDirectory();
            while (root != null && !Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root);
            Assert.NotNull(root);
            var users = Directory.GetFiles(Path.Combine(root!, "src"), "*.cs", SearchOption.AllDirectories)
                .Where(f => { var t = File.ReadAllText(f); return t.Contains("NapOnShip") || t.Contains("PlayerWakesNapper") || t.Contains("LookWakesNapper") || t.Contains("NapRules.OnShip") || t.Contains("input.OnShip"); })
                .Select(Path.GetFileName).OrderBy(x => x).ToArray();
            Assert.Equal(new[] { "BabySlime.cs", "BusinessGooAI.Nap.cs", "NapRules.cs", "SlimeNetworkSync.cs" }, users);
            var lines = File.ReadAllLines(Path.Combine(root!, "src", "Slimes", "BusinessGooAI.Nap.cs"));
            foreach (var l in lines.Where(l => l.Contains("WakeReason.Danger") || l.Contains("WakeReason.Rested") || l.Contains("WakeReason.Overlap")))
                Assert.DoesNotContain("OnShip", l);
        }
    }
}
