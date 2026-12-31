using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlowCallTests
    {
        [Fact]
        public void ALeafStep_IsNamedAsItself()
        {
            var parent = new SlowCall();
            parent.NoteChild("face", 30.0, default);
            Assert.Equal("face", parent.Step);
            Assert.Equal(30.0, parent.Longest, 6);
        }

        [Fact]
        public void TheFinestLabel_TravelsUpThroughThreeLevels()
        {
            var inner = new SlowCall();
            inner.Note("final step", 300.0);
            var middle = new SlowCall();
            middle.NoteChild("walk map", 305.0, inner);
            var top = new SlowCall();
            top.NoteChild("walk map refresh", 319.0, middle);
            Assert.Equal("walk map refresh > walk map > final step", top.Step);
            Assert.Equal(300.0, top.Longest, 6);
        }

        [Fact]
        public void TheLongerFinestStep_Wins()
        {
            var a = new SlowCall(); a.Note("x", 5.0);
            var top = new SlowCall();
            top.NoteChild("one", 50.0, a);
            var b = new SlowCall(); b.Note("y", 9.0);
            top.NoteChild("two", 20.0, b);
            Assert.Equal("two > y", top.Step);
        }
    }
}
