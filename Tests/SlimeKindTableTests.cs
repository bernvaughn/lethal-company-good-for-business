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
        public void TableHasSixUniqueKindsAndKeys()
        {
            var all = SlimeKindTable.All;
            Assert.Equal(6, all.Count);
            Assert.Equal(6, all.Select(d => d.Kind).Distinct().Count());
            Assert.Equal(new[] { "EnableEquipment", "EnableBeeLover", "EnableLantern", "EnableScout", "EnableMedic", "EnableProspector" }, all.Select(d => d.ConfigKey).ToArray());
            Assert.All(all, d => Assert.Null(d.RequiredModGuid));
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
    }
}
