using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FeedTipRulesTests
    {
        [Fact]
        public void PickRules()
        {
            Assert.Equal(FeedTipRules.Baby, FeedTipRules.Pick(false, false, false));
            Assert.Equal(FeedTipRules.Lucky, FeedTipRules.Pick(false, true, false));
            Assert.Equal(FeedTipRules.Lucky, FeedTipRules.Pick(true, true, false));
            Assert.Equal(FeedTipRules.None, FeedTipRules.Pick(true, false, false));
            Assert.Equal(FeedTipRules.None, FeedTipRules.Pick(true, false, true));
            Assert.Equal(FeedTipRules.None, FeedTipRules.Pick(false, false, true));
            Assert.Equal(FeedTipRules.None, FeedTipRules.Pick(true, true, true));
        }

        [Fact]
        public void ToShowMapsCodes()
        {
            foreach (var code in new[] { -1, 0, 1, 2, 3, 99 })
                Assert.Null(FeedTipRules.ToShow(code, false));
            Assert.Null(FeedTipRules.ToShow(FeedTipRules.None, true));
            Assert.Null(FeedTipRules.ToShow(99, true));
            Assert.Equal(FirstTip.Feed, FeedTipRules.ToShow(FeedTipRules.Baby, true));
            Assert.Equal(FirstTip.Lucky, FeedTipRules.ToShow(FeedTipRules.Lucky, true));
        }

        [Fact]
        public void LuckyAndFeedAreMarkedApart()
        {
            var a = new FirstTipRecord();
            Assert.True(a.Decide(FirstTip.Lucky, true, out _));
            Assert.False(a.Has(FirstTip.Feed));
            Assert.True(a.Decide(FirstTip.Feed, true, out _));
            var b = new FirstTipRecord();
            Assert.True(b.Decide(FirstTip.Feed, true, out _));
            Assert.False(b.Has(FirstTip.Lucky));
        }

        [Fact]
        public void OnlyToShowReachesTheFeedTip()
        {
            var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "src", "Configuration", "PluginConfig.cs"))) dir = dir.Parent;
            Assert.NotNull(dir);
            foreach (var file in Directory.GetFiles(Path.Combine(dir!.FullName, "src"), "*.cs", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(file);
                Assert.DoesNotContain("FirstTips.Show(FirstTip.Feed", text);
                foreach (Match m in Regex.Matches(text, @"FedClientRpc\(-1[^;]*;"))
                    Assert.EndsWith("FeedTipRules.None);", m.Value);
            }
        }
    }
}
