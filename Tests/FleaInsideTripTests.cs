using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FleaInsideTripTests
    {
        private static FleaInsideTrip.Tripper T(float outside, float inside, bool rescue = true, bool big = false, bool isInside = false, bool free = true, bool gaveUp = false, int door = 0)
            => new FleaInsideTrip.Tripper { IsRescue = rescue, TooBig = big, Inside = isInside, Free = free, GaveUp = gaveUp, Entrance = door, Outside = outside, InsideRoute = inside };

        private static FleaInsideTrip.Entrance E(int id, float? o, float? i) => new FleaInsideTrip.Entrance { Id = id, OutsideMeters = o, InsideMeters = i };

        [Fact]
        public void Wanted_needs_setting_player_inside_and_no_inside_comer()
        {
            Assert.True(FleaInsideTrip.Wanted(true, true, false));
            Assert.False(FleaInsideTrip.Wanted(true, true, true));
            Assert.False(FleaInsideTrip.Wanted(false, true, false));
            Assert.False(FleaInsideTrip.Wanted(true, false, false));
        }

        [Fact]
        public void Nearest_total_goes_and_inside_slime_is_excluded()
        {
            var l = new List<FleaInsideTrip.Tripper> { T(100, 50), T(40, 50), T(5, 5, isInside: true) };
            Assert.Equal(1, FleaInsideTrip.PickTripper(l, 350, out _));
        }

        [Fact]
        public void Non_rescue_never_goes()
        {
            var l = new List<FleaInsideTrip.Tripper> { T(10, 10, rescue: false) };
            Assert.Equal(-1, FleaInsideTrip.PickTripper(l, 350, out var why));
            Assert.Equal(NoTripWhy.NoRescueSlime, why);
        }

        [Fact]
        public void Too_big_never_goes()
        {
            var l = new List<FleaInsideTrip.Tripper> { T(10, 10, big: true) };
            Assert.Equal(-1, FleaInsideTrip.PickTripper(l, 350, out var why));
            Assert.Equal(NoTripWhy.AllTooBig, why);
            l.Add(T(300, 10));
            Assert.Equal(1, FleaInsideTrip.PickTripper(l, 350, out _));
        }

        [Fact]
        public void Gave_up_is_skipped_and_next_goes()
        {
            var l = new List<FleaInsideTrip.Tripper> { T(10, 10, gaveUp: true), T(90, 10) };
            Assert.Equal(1, FleaInsideTrip.PickTripper(l, 350, out _));
            l.RemoveAt(1);
            Assert.Equal(-1, FleaInsideTrip.PickTripper(l, 350, out var why));
            Assert.Equal(NoTripWhy.AllGaveUp, why);
        }

        [Fact]
        public void Busy_door_range_and_route_reasons()
        {
            Assert.Equal(-1, FleaInsideTrip.PickTripper(new[] { T(10, 10, free: false) }, 350, out var why));
            Assert.Equal(NoTripWhy.AllBusy, why);
            Assert.Equal(-1, FleaInsideTrip.PickTripper(new[] { T(10, 10, door: -1) }, 350, out why));
            Assert.Equal(NoTripWhy.NoDoorInRange, why);
            Assert.Equal(-1, FleaInsideTrip.PickTripper(new[] { T(400, 10) }, 350, out why));
            Assert.Equal(NoTripWhy.NoDoorInRange, why);
            var noRoute = T(10, 10);
            noRoute.InsideRoute = null;
            Assert.Equal(-1, FleaInsideTrip.PickTripper(new[] { noRoute }, 350, out why));
            Assert.Equal(NoTripWhy.NoRouteInside, why);
            Assert.Equal(-1, FleaInsideTrip.PickTripper(new FleaInsideTrip.Tripper[0], 350, out why));
            Assert.Equal(NoTripWhy.NoRescueSlime, why);
        }

        [Fact]
        public void Door_shortest_inside_route_wins()
        {
            Assert.Equal(1, FleaInsideTrip.PickEntrance(new[] { E(0, 50, 80), E(1, 200, 20) }, 350));
        }

        [Fact]
        public void Door_outside_past_range_or_no_inside_route_is_excluded()
        {
            Assert.Equal(0, FleaInsideTrip.PickEntrance(new[] { E(0, 50, 80), E(1, 400, 20), E(2, 10, null) }, 350));
            Assert.Equal(-1, FleaInsideTrip.PickEntrance(new[] { E(0, 400, 80) }, 350));
            Assert.Equal(-1, FleaInsideTrip.PickEntrance(new[] { E(0, null, 80) }, 350));
        }

        [Fact]
        public void Door_tie_goes_to_shorter_outside_leg()
        {
            Assert.Equal(1, FleaInsideTrip.PickEntrance(new[] { E(0, 100, 50), E(1, 30, 50.5f) }, 350));
        }

        private static FleaInsideTrip.TripState Ok() => new FleaInsideTrip.TripState
        {
            SettingOn = true, FleaAlive = true, Clinging = true, SamePlayer = true, PlayerInside = true, SlimeEligible = true, NoProgressLimit = 15f,
        };

        [Fact]
        public void Check_goes_on_when_all_is_well()
        {
            Assert.Null(FleaInsideTrip.Check(Ok()));
        }

        [Fact]
        public void Check_reasons()
        {
            var s = Ok(); s.Ate = true;
            Assert.Equal(FleaTripEnd.Ate, FleaInsideTrip.Check(s));
            s = Ok(); s.SettingOn = false;
            Assert.Equal(FleaTripEnd.SettingOff, FleaInsideTrip.Check(s));
            s = Ok(); s.PlayerDead = true;
            Assert.Equal(FleaTripEnd.PlayerDied, FleaInsideTrip.Check(s));
            s = Ok(); s.PlayerInside = false;
            Assert.Equal(FleaTripEnd.PlayerLeftFacility, FleaInsideTrip.Check(s));
            s = Ok(); s.FleaAlive = false; s.Clinging = false;
            Assert.Equal(FleaTripEnd.FleaGone, FleaInsideTrip.Check(s));
            s = Ok(); s.Clinging = false;
            Assert.Equal(FleaTripEnd.FleaLetGo, FleaInsideTrip.Check(s));
            s = Ok(); s.SamePlayer = false;
            Assert.Equal(FleaTripEnd.FleaLetGo, FleaInsideTrip.Check(s));
            s = Ok(); s.SlimeEligible = false;
            Assert.Equal(FleaTripEnd.SlimeBusy, FleaInsideTrip.Check(s));
            s = Ok(); s.SecondsNoProgress = 16f;
            Assert.Equal(FleaTripEnd.NoProgress, FleaInsideTrip.Check(s));
            s = Ok(); s.NoDoor = true;
            Assert.Equal(FleaTripEnd.NoWayToDoor, FleaInsideTrip.Check(s));
        }

        [Fact]
        public void Log_lines_use_invariant_culture()
        {
            var c = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
            c.NumberFormat.NumberDecimalSeparator = ",";
            var old = System.Globalization.CultureInfo.CurrentCulture;
            System.Globalization.CultureInfo.CurrentCulture = c;
            try
            {
                Assert.Equal("Rescue Slime trip for the Snare Flea on Ann: Rescue sets off by the main entrance (120 m outside, 35 m inside), from outside",
                    FleaInsideTrip.SetsOffLine("Ann", "Rescue", "main entrance", 120.4f, 35.2f, "from outside"));
                Assert.Equal("Rescue Slime trip for the Snare Flea on Ann: inside, 35 m to the player", FleaInsideTrip.InsideLine("Ann", 35.2f));
                Assert.Equal("Rescue Slime trip for the Snare Flea on Ann: gave up: the flea let go", FleaInsideTrip.GaveUpLine("Ann", FleaTripEnd.FleaLetGo));
                Assert.Equal("Rescue Slime trip for the Snare Flea on Ann: no slime goes in: too big for the door", FleaInsideTrip.NoTripLine("Ann", NoTripWhy.AllTooBig));
                Assert.Contains("at the main entrance", FleaInsideTrip.AtDoorLine("Ann", "main entrance"));
                Assert.Contains("at the player", FleaInsideTrip.AtPlayerLine("Ann"));
                Assert.Contains("ate the flea", FleaInsideTrip.AteLine("Ann"));
            }
            finally { System.Globalization.CultureInfo.CurrentCulture = old; }
        }
    }
}
