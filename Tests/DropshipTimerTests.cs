using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DropshipTimerTests
    {
        private static List<(string, object?)> Il(params (string, object?)[] x) => new List<(string, object?)>(x);

        [Fact]
        public void TheSmallestComparedNumberIsTheStay()
        {
            var il = Il(("ldarg.0", null), ("ldfld", "Single shipTimer"), ("ldc.r4", 40f), ("blt", null), ("ldarg.0", null), ("ldfld", "Single shipTimer"), ("ldc.r4", 30f));
            Assert.Equal(30f, DropshipTimer.LeaveSeconds(il));
        }

        [Fact]
        public void NoPatternGivesNull()
        {
            Assert.Null(DropshipTimer.LeaveSeconds(Il(("ldc.r4", 30f))));
        }

        [Fact]
        public void ShorterObservedStayWins()
        {
            Assert.Equal(20f, DropshipTimer.Effective(30f, 20f));
            Assert.Equal(30f, DropshipTimer.Effective(30f, 45f));
            Assert.Equal(30f, DropshipTimer.Effective(null, null));
        }
    }
}
