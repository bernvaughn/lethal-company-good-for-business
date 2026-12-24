using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GooNamesTests
    {
        [Fact] public void ExactNames()
        {
            Assert.Equal("Business Goo", GooNames.EnemyName);
            Assert.Equal("GoodForBusiness_Goo", GooNames.PrefabName);
        }
        [Theory]
        [InlineData("slime")]
        [InlineData("blob")]
        public void NamesAvoidWord(string word)
        {
            Assert.DoesNotContain(word, GooNames.EnemyName.ToLowerInvariant());
            Assert.DoesNotContain(word, GooNames.PrefabName.ToLowerInvariant());
        }
        [Fact] public void DeathMessage_UsesKindName()
        {
            Assert.Equal("Your Equipment Slime died.", GoodForBusiness.Logic.Growth.DeathMessage(GoodForBusiness.Core.SlimeType.Equipment));
        }
    }
}
