using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class RemovedKindsTests
    {
        [Fact]
        public void BananaIsRemoved()
        {
            Assert.True(RemovedKinds.IsRemoved(6));
            Assert.True(RemovedKinds.IsRemoved("Banana"));
            Assert.Equal("Banana", RemovedKinds.NameOf(6));
            Assert.Equal("Removed kind in save: Banana, dropped", RemovedKinds.LogLine("Banana"));
        }

        [Fact]
        public void OtherKindsAreNotRemoved()
        {
            foreach (var i in Enumerable.Range(0, 16).Where(i => i != 6 && i != 7 && i != 8)) Assert.False(RemovedKinds.IsRemoved(i));
            Assert.False(RemovedKinds.IsRemoved("Scout"));
            Assert.False(RemovedKinds.IsRemoved((string?)null));
        }

        [Fact]
        public void GrownRecordOfRemovedKindIsDroppedWithoutWarning()
        {
            var json = "{\"v\":1,\"slimes\":[{\"kind\":\"Banana\",\"fed\":1},{\"kind\":\"Scout\",\"fed\":2}]}";
            var read = GrownSlimeSave.Read(json);
            Assert.Single(read.Records);
            Assert.Equal("Scout", read.Records[0].Kind);
            Assert.Equal(new[] { "Banana" }, read.Removed.ToArray());
            Assert.Null(read.Warning);
        }

        [Fact]
        public void BabyDataWithKindSixIsRemoved()
        {
            Assert.True(BabySlimeSave.IsRemovedKind(6));
            Assert.True(BabySlimeSave.IsRemovedKind(6 | (1 << 4) | (50 << 5)));
            Assert.False(BabySlimeSave.IsRemovedKind(BabySlimeSave.Pack(SlimeType.Scout, 5, false)));
            Assert.False(BabySlimeSave.IsRemovedKind(-1));
        }

        [Fact]
        public void KindIdsAreStable()
        {
            Assert.Equal(9, (int)SlimeType.Rescue);
            Assert.Equal(10, (int)SlimeType.Porter);
            Assert.Equal(11, (int)SlimeType.Scavenger);
            Assert.Equal(12, (int)SlimeType.Casino);
            Assert.Equal(13, (int)SlimeType.Distraction);
            Assert.Equal(14, (int)SlimeType.Cooking);
            Assert.Equal(14, (int)GoodForBusinessAPI.SlimeKind.Cooking);
            Assert.DoesNotContain(6, System.Enum.GetValues(typeof(SlimeType)).Cast<int>());
            Assert.DoesNotContain(6, System.Enum.GetValues(typeof(GoodForBusinessAPI.SlimeKind)).Cast<int>());
            Assert.DoesNotContain(7, System.Enum.GetValues(typeof(SlimeType)).Cast<int>());
            Assert.DoesNotContain(7, System.Enum.GetValues(typeof(GoodForBusinessAPI.SlimeKind)).Cast<int>());
            Assert.DoesNotContain(8, System.Enum.GetValues(typeof(SlimeType)).Cast<int>());
            Assert.DoesNotContain(8, System.Enum.GetValues(typeof(GoodForBusinessAPI.SlimeKind)).Cast<int>());
        }

        [Fact]
        public void ProspectorIsRemoved()
        {
            Assert.True(RemovedKinds.IsRemoved(7));
            Assert.True(RemovedKinds.IsRemoved("Prospector"));
            Assert.Equal("Prospector", RemovedKinds.NameOf(7));
            Assert.Equal("Removed kind in save: Prospector, dropped", RemovedKinds.LogLine("Prospector"));
            Assert.True(BabySlimeSave.IsRemovedKind(7));
            Assert.True(BabySlimeSave.IsRemovedKind(7 | (1 << 4) | (50 << 5)));
        }

        [Fact]
        public void EachGrownProspectorIsDroppedWithoutWarning()
        {
            var json = """
                {"v":1,"slimes":[
                    {"kind":"Prospector"},
                    {"kind":"Scout"},
                    {"kind":"Prospector","sizeStage":3}
                ]}
                """;
            var read = GrownSlimeSave.Read(json);
            Assert.Null(read.Warning);
            Assert.Equal("Scout", Assert.Single(read.Records).Kind);
            Assert.Equal(new[] { "Prospector", "Prospector" }, read.Removed.ToArray());
        }

        [Fact]
        public void BatteryIsRemoved()
        {
            Assert.True(RemovedKinds.IsRemoved(8));
            Assert.True(RemovedKinds.IsRemoved("Battery"));
            Assert.Equal("Battery", RemovedKinds.NameOf(8));
            Assert.Equal("Removed kind in save: Battery, dropped", RemovedKinds.LogLine("Battery"));
            Assert.False(RemovedKinds.IsRemoved(9));
        }

        [Fact]
        public void BatteryGrownRecordWithChargeIsDropped()
        {
            var json = "{\"v\":1,\"slimes\":[{\"kind\":\"Battery\",\"fed\":1,\"charge\":50},{\"kind\":\"Scout\",\"fed\":2}]}";
            var read = GrownSlimeSave.Read(json);
            Assert.Single(read.Records);
            Assert.Equal("Scout", read.Records[0].Kind);
            Assert.Equal(new[] { "Battery" }, read.Removed.ToArray());
        }

        [Fact]
        public void BatteryBabyDataKindIsRemoved()
        {
            Assert.True(BabySlimeSave.IsRemovedKind(8));
            Assert.True(BabySlimeSave.IsRemovedKind(8 | (1 << 4) | (50 << 5)));
        }
    }
}
