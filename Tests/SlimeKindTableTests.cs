using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeKindTableTests
    {
        private static readonly SlimeKindDef Modded = new SlimeKindDef(SlimeType.Scout, "Casino", "EnableCasino", "x.casino", "Lethal Casino");

        [Fact]
        public void TableHasFourteenUniqueKindsAndKeys()
        {
            var all = SlimeKindTable.All;
            Assert.Equal(14, all.Count);
            Assert.Equal(14, all.Select(d => d.Kind).Distinct().Count());
            Assert.Equal(new[] { "EnableEquipment", "EnableBeeLover", "EnableLantern", "EnableScout", "EnableMedic", "EnableBanana", "EnableProspector", "EnableBattery", "EnableRescue", "EnablePorter", "EnableScavenger", "EnableCasino", "EnableDistraction", "EnableCooking" }, all.Select(d => d.ConfigKey).ToArray());
            Assert.All(all.Where(d => d.Kind != SlimeType.Banana && d.Kind != SlimeType.Rescue && d.Kind != SlimeType.Scavenger && d.Kind != SlimeType.Casino && d.Kind != SlimeType.Cooking), d => Assert.Null(d.RequiredModGuid));
        }

        [Fact]
        public void RescueNeedsHungToDryAndIsOffWithoutIt()
        {
            var rescue = SlimeKindTable.All.Single(d => d.Kind == SlimeType.Rescue);
            Assert.Equal("Militus.HungToDry", rescue.RequiredModGuid);
            Assert.Equal(KindState.OffMissingMod, SlimeKindTable.State(rescue, true, _ => false));
            Assert.Equal(KindState.On, SlimeKindTable.State(rescue, true, g => g == "Militus.HungToDry"));
        }

        [Fact]
        public void BananaNeedsLethalGorillaAndIsOffWithoutIt()
        {
            var banana = SlimeKindTable.All.Single(d => d.Kind == SlimeType.Banana);
            Assert.Equal("bcs4313_Gorilla", banana.RequiredModGuid);
            Assert.Equal(KindState.OffMissingMod, SlimeKindTable.State(banana, true, _ => false));
            Assert.Equal(KindState.On, SlimeKindTable.State(banana, true, g => g == "bcs4313_Gorilla"));
        }

        [Fact]
        public void ConfigOffIsOffByConfig()
            => Assert.Equal(KindState.OffByConfig, SlimeKindTable.State(SlimeKindTable.All[0], false, _ => true));

        [Fact]
        public void MissingModWinsOverConfig()
        {
            Assert.Equal(KindState.OffMissingMod, SlimeKindTable.State(Modded, true, _ => false));
            Assert.Equal(KindState.OffMissingMod, SlimeKindTable.State(Modded, false, _ => false));
        }

        [Fact]
        public void PresentModFollowsConfig()
        {
            Assert.Equal(KindState.On, SlimeKindTable.State(Modded, true, g => g == "x.casino"));
            Assert.Equal(KindState.OffByConfig, SlimeKindTable.State(Modded, false, g => g == "x.casino"));
        }

        [Fact]
        public void StatusLineListsOnAndOffWithReasons()
        {
            var rows = new List<(SlimeKindDef, KindState)>
            {
                (SlimeKindTable.All[0], KindState.On),
                (SlimeKindTable.All[1], KindState.OffByConfig),
                (Modded, KindState.OffMissingMod),
            };
            Assert.Equal("Slime kinds on: Equipment. Off: BeeLover (config), Casino (needs Lethal Casino, not installed).", SlimeKindTable.StatusLine(rows));
        }

        [Fact]
        public void StatusLineAllOff()
        {
            var rows = new List<(SlimeKindDef, KindState)> { (SlimeKindTable.All[0], KindState.OffByConfig) };
            Assert.Equal("Slime kinds on: none. Off: Equipment (config).", SlimeKindTable.StatusLine(rows));
        }

        [Fact]
        public void Cooking_NeedsTheFarmingAndCookingMod()
        {
            var cooking = SlimeKindTable.All.Single(d => d.Kind == SlimeType.Cooking);
            Assert.Equal("MelanieMelicious.FarmAndCook", cooking.RequiredModGuid);
            Assert.Equal(KindState.OffMissingMod, SlimeKindTable.State(cooking, true, _ => false));
            Assert.Equal(KindState.On, SlimeKindTable.State(cooking, true, g => g == "MelanieMelicious.FarmAndCook"));
        }

    }
}
