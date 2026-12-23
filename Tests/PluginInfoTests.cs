using Xunit;

namespace GoodForBusiness.Tests
{
    public class PluginInfoTests
    {
        [Fact]
        public void Guid_IsNotEmpty() => Assert.False(string.IsNullOrEmpty(PluginInfo.GUID));

        [Fact]
        public void Name_IsNotEmpty() => Assert.False(string.IsNullOrEmpty(PluginInfo.Name));

        [Fact]
        public void Version_IsNotEmpty() => Assert.False(string.IsNullOrEmpty(PluginInfo.Version));
    }
}
