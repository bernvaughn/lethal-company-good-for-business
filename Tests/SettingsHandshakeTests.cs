using System.Collections.Generic;
using System.IO;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SettingsHandshakeTests
    {
        private static Dictionary<string, string> Sample() => new Dictionary<string, string>
        {
            ["[Feeding] NeverEatNames"] = "a,b",
            ["[Slime Egg] StorePrice"] = "60",
        };

        [Fact]
        public void EncodeDecode_RoundTripsNewlineEqualsAndBackslash()
        {
            var v = Sample();
            v["[Food] FoodNames"] = "x=y\nz\\w\r";
            Assert.True(SettingsHandshake.TryDecode(SettingsHandshake.Encode("0.1.2", "Ann", v), out var ver, out var user, out var back));
            Assert.Equal("0.1.2", ver);
            Assert.Equal("Ann", user);
            Assert.Equal(v, back);
        }

        [Fact]
        public void TryDecode_RejectsGarbage()
        {
            Assert.False(SettingsHandshake.TryDecode(null, out _, out _, out _));
            Assert.False(SettingsHandshake.TryDecode("one line", out _, out _, out _));
            Assert.False(SettingsHandshake.TryDecode("1\nu\nno equals", out _, out _, out _));
        }

        [Fact]
        public void Hash_IsStableAndChangesWithAnyValue()
        {
            var a = Sample();
            Assert.Equal(SettingsHandshake.Hash(a), SettingsHandshake.Hash(Sample()));
            Assert.Equal(16, SettingsHandshake.Hash(a).Length);
            var b = Sample(); b["[Slime Egg] StorePrice"] = "61";
            Assert.NotEqual(SettingsHandshake.Hash(a), SettingsHandshake.Hash(b));
            var c = Sample(); c["[Feeding] NeverEatNames"] = "a, b";
            Assert.NotEqual(SettingsHandshake.Hash(a), SettingsHandshake.Hash(c));
        }

        [Fact]
        public void Compare_Equal_HasNoDifference()
        {
            var r = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.2", Sample());
            Assert.False(r.Any);
            Assert.Null(SettingsHandshake.Tip("0.1.2", "0.1.2", r));
        }

        [Fact]
        public void Compare_OneDifference_NamesKeyAndBothValues()
        {
            var host = Sample(); host["[Slime Egg] StorePrice"] = "99";
            var r = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.2", host);
            var d = Assert.Single(r.Differences);
            Assert.Equal("[Slime Egg] StorePrice", d.Key);
            Assert.Equal("60", d.Local);
            Assert.Equal("99", d.Host);
            Assert.Contains("[Slime Egg] StorePrice", SettingsHandshake.ClientLogLines("0.1.2", "0.1.2", r)[0]);
        }

        [Fact]
        public void Compare_ReadsValuesAsWritten_NoTrimNoCaseFold()
        {
            var host = Sample(); host["[Feeding] NeverEatNames"] = "A,b";
            Assert.Single(SettingsHandshake.Compare("1", Sample(), "1", host).Differences);
            host["[Feeding] NeverEatNames"] = "a,b ";
            Assert.Single(SettingsHandshake.Compare("1", Sample(), "1", host).Differences);
        }

        [Fact]
        public void Compare_MissingKey_IsADifference()
        {
            var host = Sample(); host.Remove("[Feeding] NeverEatNames");
            var d = Assert.Single(SettingsHandshake.Compare("1", Sample(), "1", host).Differences);
            Assert.Equal(SettingsHandshake.Missing, d.Host);
            var d2 = Assert.Single(SettingsHandshake.Compare("1", host, "1", Sample()).Differences);
            Assert.Equal(SettingsHandshake.Missing, d2.Local);
        }

        [Fact]
        public void Compare_VersionOnlyAndBoth()
        {
            var v = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.3", Sample());
            Assert.True(v.VersionDiffers);
            Assert.Empty(v.Differences);
            var host = Sample(); host["[Slime Egg] StorePrice"] = "1";
            var both = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.3", host);
            Assert.True(both.VersionDiffers);
            Assert.Single(both.Differences);
        }

        [Fact]
        public void Tip_VersionWinsAndTextIsExact()
        {
            var host = Sample(); host["[Slime Egg] StorePrice"] = "1";
            var both = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.3", host);
            Assert.Equal("GoodForBusiness: you have 0.1.2, the host has 0.1.3. Update to match.", SettingsHandshake.Tip("0.1.2", "0.1.3", both));
            var only = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.2", host);
            Assert.Equal("GoodForBusiness: 1 setting differs from the host; see the log.", SettingsHandshake.Tip("0.1.2", "0.1.2", only));
            Assert.Equal("GoodForBusiness: 3 settings differ from the host; see the log.", SettingsHandshake.SettingsTip(3));
        }

        [Fact]
        public void HostLog_NamesThePlayer()
        {
            var r = SettingsHandshake.Compare("0.1.2", Sample(), "0.1.3", Sample());
            Assert.Contains("Ann", SettingsHandshake.HostLogLines("Ann", "0.1.3", "0.1.2", r)[0]);
            Assert.Contains("Ann", SettingsHandshake.HostNoHelloLine("Ann"));
        }

        [Fact]
        public void ComparedKeys_CoverKindSwitchesAndNamedSettings()
        {
            var ids = SettingsHandshake.ComparedKeys.Select(k => k.Id).ToHashSet();
            foreach (var def in SlimeKindTable.All) Assert.Contains($"[Slime Kinds] {def.ConfigKey}", ids);
            foreach (var id in new[] { "[General] EnableMod", "[Slime Egg] StorePrice", "[Slime Egg] SoldInStore", "[Feeding] NeverEatNames", "[Feeding] AllowSlimedBeehive", "[Grown Slime] DoorLimitStage" })
                Assert.Contains(id, ids);
            Assert.Equal(ids.Count, SettingsHandshake.ComparedKeys.Count);
        }

        [Fact]
        public void SessionFiles_NeverWriteASetting()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            foreach (var rel in new[] { "src/Configuration/SessionSettings.cs", "src/Core/HostSettingsCheck.cs" })
            {
                var text = File.ReadAllText(Path.Combine(dir!.FullName, rel));
                foreach (var bad in new[] { ".Value =", ".BoxedValue =", "SetSerializedValue", ".Save(" })
                    Assert.DoesNotContain(bad, text);
            }
        }
    }
}
