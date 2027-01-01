using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShipStackSpotTests
    {
        [Fact]
        public void Station_blocks_inside_its_radius_and_passes_a_centimetre_outside()
        {
            var s = new ShipStackSpot();
            s.AddStation(0f, 0f);
            float edge = ShipStackSpot.StationRadius + 0.5f;
            Assert.True(s.Blocked(edge - 0.01f, 0f, 0.5f));
            Assert.False(s.Blocked(edge + 0.01f, 0f, 0.5f));
        }

        [Fact]
        public void BlockedBy_names_the_station_or_the_lane()
        {
            var s = new ShipStackSpot();
            s.AddStation(0f, 0f);
            s.AddStation(5f, 0f);
            s.SetLane(0f, 3f, 0f, 9f);
            Assert.Equal(KeepClearKind.Station, s.BlockedBy(5.5f, 0f, 0.4f, out int at));
            Assert.Equal(1, at);
            Assert.Equal(KeepClearKind.Lane, s.BlockedBy(0.5f, 6f, 0.4f, out at));
            Assert.Equal(-1, at);
            Assert.Equal(KeepClearKind.None, s.BlockedBy(4f, 6f, 0.4f, out _));
            Assert.Equal(s.Blocked(0.5f, 6f, 0.4f), s.BlockedBy(0.5f, 6f, 0.4f, out _) != KeepClearKind.None);
        }

        [Fact]
        public void Lane_blocks_along_the_door_path_and_not_beside_it()
        {
            var s = new ShipStackSpot();
            s.SetLane(0f, 0f, 0f, 5f);
            Assert.True(s.Blocked(0.5f, 2f, 0.5f));
            Assert.True(s.Blocked(0f, -0.5f, 0.5f));
            Assert.False(s.Blocked(ShipStackSpot.PlayerWidth + 0.5f + 0.01f, 2f, 0.5f));
        }

        [Fact]
        public void Empty_list_blocks_nothing() => Assert.False(new ShipStackSpot().Blocked(3f, 3f, 1f));

        [Fact]
        public void Headroom_takes_the_lowest_of_cast_and_lamp_and_ignores_low_furniture()
        {
            var boxes = new List<float[]> { new[] { -1f, 1f, 2.4f, 2.6f, -1f, 1f }, new[] { -1f, 1f, 0.3f, 0.9f, -1f, 1f } };
            Assert.Equal(2.4f, ShipStackSpot.Headroom(3.1f, 0f, 0f, 0f, 0.5f, boxes), 3);
            Assert.Equal(3.1f, ShipStackSpot.Headroom(3.1f, 0f, 4f, 0f, 0.5f, boxes), 3); // lamp is off to the side
            Assert.Equal(2.0f, ShipStackSpot.Headroom(2.0f, 0f, 0f, 0f, 0.5f, boxes), 3);
        }
    }
}
