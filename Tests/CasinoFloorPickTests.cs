using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoFloorPickTests
    {
        [Fact]
        public void CarpetOverCubeIsTheFloor()
        {
            var r = CasinoFloorPick.Pick(new List<(float y, float normalY, string name)> { (-1.6f, 1f, "Cube") }, -1.6f);
            Assert.Equal(CasinoFloorKind.Floor, r.Kind);
            Assert.Equal(-1.6f, r.Y);
        }

        [Fact]
        public void ATableTopOverTheCarpetIsOnAProp()
        {
            var r = CasinoFloorPick.Pick(new List<(float y, float normalY, string name)> { (-0.7f, 1f, "Table_01"), (-1.6f, 1f, "Cube") }, -1.6f);
            Assert.Equal(CasinoFloorKind.OnProp, r.Kind);
            Assert.Equal("Table_01", r.Name);
        }

        [Fact]
        public void TheLoweredPitIsAnotherLevelForTheUpperFloor()
        {
            var r = CasinoFloorPick.Pick(new List<(float y, float normalY, string name)> { (-2.52f, 1f, "Cube") }, -1.6f);
            Assert.Equal(CasinoFloorKind.OtherLevel, r.Kind);
        }

        [Fact]
        public void SlopesAndNoHitsGiveNoFloor()
        {
            Assert.Equal(CasinoFloorKind.NoFloor, CasinoFloorPick.Pick(new List<(float y, float normalY, string name)> { (-1.6f, 0.2f, "Wall") }, -1.6f).Kind);
            Assert.Equal(CasinoFloorKind.NoFloor, CasinoFloorPick.Pick(new List<(float y, float normalY, string name)>(), -1.6f).Kind);
        }

        [Fact]
        public void ThePitAndTheUpperFloorGiveTwoLevelsAndTablesNone()
        {
            var ys = new List<float>();
            for (int i = 0; i < 60; i++) ys.Add(-2.52f);
            for (int i = 0; i < 30; i++) ys.Add(-1.60f);
            for (int i = 0; i < 4; i++) ys.Add(-0.7f); // table tops
            var levels = CasinoFloorCells.Levels(ys);
            Assert.Equal(2, levels.Count);
            Assert.True(CasinoFloorCells.OnLevel(levels, -2.52f));
            Assert.True(CasinoFloorCells.OnLevel(levels, -1.6f));
            Assert.False(CasinoFloorCells.OnLevel(levels, -0.7f));
        }
    }
}
