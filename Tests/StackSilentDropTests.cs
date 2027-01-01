using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace GoodForBusiness.Tests
{
    /// <summary>Source scan: a stack rider never leaves a stack without the leave line, and round end keeps ship riders.</summary>
    public class StackSilentDropTests
    {
        private static string Read(string rel)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "GoodForBusiness.csproj"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return File.ReadAllText(Path.Combine(dir!.FullName, rel));
        }

        [Fact]
        public void ByRiderRemoveOccursOnceAndInTheMethodThatWritesTheLine()
        {
            var src = Read("src/Slimes/StackHost.cs");
            Assert.Single(Regex.Matches(src, @"ByRider\.Remove\("));
            var m = Regex.Match(src, @"private static void RemoveRider\(.*?\n        \}", RegexOptions.Singleline);
            Assert.True(m.Success);
            Assert.Contains("ByRider.Remove(rider)", m.Value);
            Assert.Contains("Slime stack left", m.Value);
        }

        [Fact]
        public void NoSurfaceJoinPassesOpenRoomAndInviteMeasuresTheRoof()
        {
            var src = Read("src/Slimes/StackHost.cs");
            Assert.DoesNotContain("StackRules.OpenRoom)", Regex.Replace(src, @"[^\n]*(HopRoom|Headroom =)[^\n]*", ""));
            var m = Regex.Match(src, @"private static void InviteFrom\(.*?\n        \}", RegexOptions.Singleline);
            Assert.True(m.Success);
            Assert.Contains("SurfaceHeadroomFor(", m.Value);
            Assert.Contains("TopWith(", m.Value);
            Assert.DoesNotContain("float headroom = StackRules.OpenRoom", m.Value);
        }

        [Fact]
        public void DropAllLeavesFromTheTopDown()
        {
            var src = Read("src/Slimes/StackHost.cs");
            var m = Regex.Match(src, @"public static void DropAll\(.*?\n        \}", RegexOptions.Singleline);
            Assert.True(m.Success);
            Assert.Contains("StackRules.LeaveOrder(", m.Value);
        }

        [Fact]
        public void ForceReleaseTellsStackHostFirst()
        {
            var src = Read("src/Slimes/SlimeNetworkSync.cs");
            int fr = src.IndexOf("internal void ForceRelease(", StringComparison.Ordinal);
            int leave = src.IndexOf("StackHost.Leave(rideGoo", fr, StringComparison.Ordinal);
            int clear = src.IndexOf("ClearHoldValues();", fr, StringComparison.Ordinal);
            Assert.True(fr > 0 && leave > fr && leave < clear);
        }

        [Fact]
        public void RoundEndKeepsShipRiders()
        {
            var src = Read("src/Patches/GooRoundEndPatch.cs");
            Assert.Equal(2, Regex.Matches(src, @"KeepsAtRoundEnd").Count);
            Assert.Contains("StackLeave.RoundEnd", src);
        }
    }
}
