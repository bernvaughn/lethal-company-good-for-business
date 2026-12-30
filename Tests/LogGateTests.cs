using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LogGateTests
    {
        [Fact]
        public void DebugFollowsTheSetting()
        {
            Assert.False(LogGate.Writes(LogLevelKind.Debug, false));
            Assert.True(LogGate.Writes(LogLevelKind.Debug, true));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void PlayerEventsAndFaultsAlwaysPass(bool debugOn)
        {
            Assert.True(LogGate.Writes(LogLevelKind.Info, debugOn));
            Assert.True(LogGate.Writes(LogLevelKind.Warn, debugOn));
            Assert.True(LogGate.Writes(LogLevelKind.Error, debugOn));
        }
    }
}
