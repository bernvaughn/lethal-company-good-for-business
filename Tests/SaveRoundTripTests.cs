using System.Reflection;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Newtonsoft.Json;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>Round trips for everything the mod saves, and a check that no reader throws on bad data.</summary>
    public class SaveRoundTripTests
    {
        private static IEnumerable<SlimeType> Kinds() => Enum.GetValues<SlimeType>().Where(k => k != SlimeType.None);

        public static IEnumerable<object[]> KindData() => Kinds().Select(k => new object[] { k });

        // Positions: aboard, on the deck, far away. A slime on the chain or away on a trip saves only its position.
        private static readonly (float X, float Y, float Z)[] Spots =
        {
            (1.5f, 0.25f, -2f), (0f, 3.5f, 7.75f), (-420.5f, 88.125f, 1300f),
        };

        private static IEnumerable<GrownSlimeRecord> Records(SlimeType kind)
        {
            for (var stage = 0; stage <= 4; stage++)
                foreach (var hurt in new[] { false, true })
                    foreach (var spot in Spots)
                        foreach (var used in new[] { false, true })
                        {
                            var rec = new GrownSlimeRecord
                            {
                                Kind = SlimeKinds.Name(kind), X = spot.X, Y = spot.Y, Z = spot.Z,
                                Fed = 17 * (stage + 1), LifetimeFed = 300 + stage, Health = hurt ? 3 : 0,
                                SizeStage = stage, SizeFactor = 0.5f + 0.25f * stage, AbilityUsedToday = used,
                            };
                            if (kind == SlimeType.Cooking)
                                rec.CookHeld = new List<HeldIngredientRecord>
                                {
                                    new HeldIngredientRecord { Name = "Carrot", Value = 12 },
                                    new HeldIngredientRecord { Name = "Beet", Value = 9 },
                                };
                            yield return rec;
                        }
        }

        private static void AssertSame(GrownSlimeRecord a, GrownSlimeRecord b)
        {
            // Reflection over the saved members, so a new field cannot be missed.
            var props = typeof(GrownSlimeRecord).GetProperties().Where(p => p.GetCustomAttribute<JsonPropertyAttribute>() != null);
            Assert.NotEmpty(props);
            foreach (var p in props)
            {
                var x = p.GetValue(a);
                var y = p.GetValue(b);
                if (x is List<HeldIngredientRecord> lx)
                {
                    var ly = Assert.IsType<List<HeldIngredientRecord>>(y);
                    Assert.Equal(lx.Count, ly.Count);
                    for (var i = 0; i < lx.Count; i++)
                    {
                        Assert.Equal(lx[i].Name, ly[i].Name);
                        Assert.Equal(lx[i].Value, ly[i].Value);
                    }
                }
                else Assert.True(Equals(x, y), $"{p.Name}: {x} != {y}");
            }
        }

        [Theory]
        [MemberData(nameof(KindData))]
        public void GrownRecord_RoundTrips(SlimeType kind)
        {
            var all = Records(kind).ToArray();
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(all));
            Assert.Null(load.Warning);
            Assert.Equal(GrownLoadStatus.Ok, load.Status);
            Assert.Equal(all.Length, load.Records.Length);
            for (var i = 0; i < all.Length; i++) AssertSame(all[i], load.Records[i]);
        }

        [Fact]
        public void GrownRecord_EveryKindInOneSave()
        {
            var all = Kinds().SelectMany(Records).ToArray();
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(all));
            Assert.Equal(all.Length, load.Records.Length);
            for (var i = 0; i < all.Length; i++) AssertSame(all[i], load.Records[i]);
        }

        [Fact]
        public void BabyInt_FitsKindBits()
        {
            foreach (var k in Kinds())
                Assert.True((int)k <= 15,
                    $"{k} = {(int)k} does not fit the 4 kind bits of the baby save int. A 16th kind needs a new baby save format.");
        }

        [Theory]
        [MemberData(nameof(KindData))]
        public void BabyInt_RoundTrips(SlimeType kind)
        {
            foreach (var fed in new[] { 0, 1234, BabySlimeSave.MaxFed })
                foreach (var grown in new[] { false, true })
                    foreach (var size in new[] { SlimeSize.FactorMin, 1f, SlimeSize.FactorMax })
                    {
                        var data = BabySlimeSave.Pack(kind, fed, grown, size);
                        Assert.True(BabySlimeSave.TryUnpack(data, out var k, out var f, out var g, out var s));
                        Assert.Equal(kind, k);
                        Assert.Equal(fed, f);
                        Assert.Equal(grown, g);
                        Assert.Equal(size, s, 1);
                    }
        }

        [Theory]
        [MemberData(nameof(KindData))]
        public void EggAndDeadInt_RoundTrip(SlimeType kind)
        {
            Assert.Equal(kind, EggKinds.FromSave((int)kind));
        }

        [Theory]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(0)]
        [InlineData(99)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        [InlineData(int.MaxValue)]
        public void EggInt_RemovedOrUnknown_DoesNotThrow(int data)
        {
            var kind = EggKinds.FromSave(data);
            Assert.True(kind == SlimeType.None || Enum.IsDefined(kind));
            _ = RemovedKinds.IsRemoved(data);
        }

        [Fact]
        public void LoreScans_RoundTripEveryKind()
        {
            var back = SlimeLore.ReadScans(SlimeLore.WriteScans(Kinds()));
            Assert.Equal(Kinds().ToList(), back);
        }

        [Theory]
        [InlineData("None")]
        [InlineData("0")]
        [InlineData("1")]
        [InlineData("-1")]
        [InlineData("Dragon,,  ,")]
        public void LoreScans_RejectBadParts(string text) => Assert.Empty(SlimeLore.ReadScans(text));

        [Theory]
        [InlineData("{\"v\":1,\"slimes\":{}}")]
        [InlineData("{\"v\":\"1\",\"slimes\":[]}")]
        [InlineData("{\"v\":1.5,\"slimes\":[]}")]
        [InlineData("{\"v\":null,\"slimes\":[]}")]
        [InlineData("{\"v\":1,\"slimes\":null}")]
        [InlineData("{\"v\":1,\"slimes\":[null,1,\"x\",[],{}]}")]
        [InlineData("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"fed\":\"many\"}]}")]
        [InlineData("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"fed\":99999999999999999999}]}")]
        [InlineData("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"x\":\"NaN\",\"sizeFactor\":\"NaN\"}]}")]
        [InlineData("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"cookHeld\":5}]}")]
        [InlineData("{\"v\":1,\"slimes\":[{\"kind\":{\"a\":1}}]}")]
        [InlineData("{\"v\":1,\"slimes\":[{\"kind\":7}]}")]
        [InlineData("{\"v\":99999999999999999999,\"slimes\":[]}")]
        [InlineData("\0\0\0")]
        [InlineData("[[[[[[[[[[")]
        public void Read_NeverThrows_AtMostOneWarning(string json)
        {
            var load = GrownSlimeSave.Read(json);
            Assert.NotNull(load);
            Assert.NotNull(load.Records);
        }

        [Fact]
        public void Read_DeepNesting_DoesNotThrow()
        {
            var deep = "{\"v\":1,\"slimes\":[" + new string('[', 5000) + new string(']', 5000) + "]}";
            var load = GrownSlimeSave.Read(deep);
            Assert.Empty(load.Records);
        }

        [Fact]
        public void Read_NanSize_GivesSaneFactor()
        {
            var load = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"sizeFactor\":\"NaN\"}]}");
            foreach (var r in load.Records) Assert.InRange(r.SizeFactor, SlimeSize.FactorMin, SlimeSize.FactorMax);
        }

        [Fact]
        public void BabyUnpack_EdgeInts_NeverThrow()
        {
            foreach (var data in new[] { 0, 1, -1, 15, 16, int.MinValue, int.MaxValue, 0x7FFFFFFF >> 1, unchecked((int)0xFFFFFFF0) })
            {
                BabySlimeSave.TryUnpack(data, out var kind, out var fed, out _, out var size);
                Assert.NotEqual(SlimeType.None, kind);
                Assert.InRange(fed, 0, BabySlimeSave.MaxFed);
                Assert.InRange(size, SlimeSize.FactorMin, SlimeSize.FactorMax);
                _ = BabySlimeSave.IsRemovedKind(data);
            }
        }

        [Fact]
        public void UnknownKindEntry_SurvivesReadAndWriteUntouched()
        {
            var raw = "{\"kind\":\"Dragon\",\"x\":1.5,\"mood\":{\"a\":[1,2]},\"fed\":4}";
            var json = "{\"v\":1,\"slimes\":[" + raw + ",{\"kind\":\"Equipment\",\"fed\":2}]}";
            var load = GrownSlimeSave.Read(json);
            Assert.Single(load.Records);
            Assert.Single(load.Kept);
            Assert.NotNull(load.Warning);
            var back = GrownSlimeSave.Read(GrownSlimeSave.Write(load.Records, load.Kept));
            Assert.Single(back.Kept);
            Assert.Equal(load.Kept[0], back.Kept[0]);
            Assert.Equal(Newtonsoft.Json.Linq.JToken.Parse(raw).ToString(Formatting.None), back.Kept[0]);
        }

        [Fact]
        public void NewerRoot_GivesNewerAndNoRecords()
        {
            var load = GrownSlimeSave.Read("{\"v\":2,\"slimes\":[{\"kind\":\"Equipment\"}]}");
            Assert.Equal(GrownLoadStatus.Newer, load.Status);
            Assert.Empty(load.Records);
            Assert.Contains("2", load.Warning);
        }

        [Fact]
        public void Unreadable_GivesUnreadableStatus()
        {
            Assert.Equal(GrownLoadStatus.Unreadable, GrownSlimeSave.Read("not json").Status);
            Assert.Equal(GrownLoadStatus.Unreadable, GrownSlimeSave.Read("{\"v\":1}").Status);
        }

        [Fact]
        public void CorruptEntries_AreDroppedNotKept()
        {
            var load = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[1,{\"kind\":\"None\"},{\"kind\":\"2\"},{\"x\":1},{\"kind\":\"Equipment\"}]}");
            Assert.Single(load.Records);
            Assert.Empty(load.Kept);
            Assert.NotNull(load.Warning);
        }

        [Theory]
        [InlineData(null, false)]
        [InlineData(0, false)]
        [InlineData(1, false)]
        [InlineData(2, true)]
        [InlineData(int.MaxValue, true)]
        public void SaveFormat_IsNewer(int? stored, bool newer) => Assert.Equal(newer, SaveFormat.IsNewer(stored));

        [Fact]
        public void SaveFormat_NeverLowersAStoredNumber()
        {
            Assert.Equal(SaveFormat.Current, SaveFormat.ToWrite(null));
            Assert.Equal(SaveFormat.Current, SaveFormat.ToWrite(0));
            Assert.Equal(5, SaveFormat.ToWrite(5));
        }

        [Fact]
        public void FormatVersions_Agree() => Assert.Equal(SaveFormat.Current, GrownSlimeSave.Version);
    }
}
