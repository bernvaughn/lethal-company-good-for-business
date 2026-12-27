using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrownHomeTests
    {
        private static GrownHomeInput Far() => new GrownHomeInput
        {
            DistanceToDoor = 40f, NearestInsideDoorMeters = 40f, OtherDoorAvailable = true,
        };

        // ---- grown inside with a clear route ----

        [Fact] public void Nearest_UsesNavLengthOverFlat()
        {
            var list = new List<EntranceOption>
            {
                new EntranceOption(0, 80f, 10f), // near by air, far by the mesh
                new EntranceOption(1, 30f, 25f),
            };
            Assert.Equal(1, GrownHome.PickNearest(list));
        }

        [Fact] public void Nearest_PrefersAReachableDoor_ElseFlat()
        {
            Assert.Equal(1, GrownHome.PickNearest(new List<EntranceOption> { new EntranceOption(0, null, 5f), new EntranceOption(1, 90f, 50f) }));
            Assert.Equal(0, GrownHome.PickNearest(new List<EntranceOption> { new EntranceOption(0, null, 5f), new EntranceOption(1, null, 50f) }));
        }

        [Fact] public void Nearest_HonoursExcludeAndEmpty()
        {
            var list = new List<EntranceOption> { new EntranceOption(0, 10f, 10f), new EntranceOption(1, 20f, 20f) };
            Assert.Equal(1, GrownHome.PickNearest(list, 0));
            Assert.Equal(-1, GrownHome.PickNearest(new List<EntranceOption>()));
        }

        [Fact] public void Labels()
        {
            Assert.Equal("main entrance", GrownHome.Label(0));
            Assert.Equal("fire exit 2", GrownHome.Label(2));
            Assert.Equal("Slime grown inside, going home (Scavenger): via main entrance", GrownHome.GoingHomeLine("Scavenger", GrownHome.Label(0)));
        }

        [Fact] public void ClearRoute_WalksThenExitsAtThreeMetres()
        {
            var i = Far();
            Assert.Equal(GrownHomeStep.Walk, GrownHome.Decide(i));
            i.DistanceToDoor = 3f;
            Assert.Equal(GrownHomeStep.Exit, GrownHome.Decide(i));
        }

        // ---- stalled indoors ----

        [Fact] public void Stall_NoClimb_TriesTwoWaypointsThenOtherDoor_NeverTeleportsEarly()
        {
            var i = Far();
            i.StallDue = true;
            i.NoProgressSeconds = 20f;
            Assert.Equal(GrownHomeStep.Waypoint, GrownHome.Decide(i));
            i.WaypointsTried = 1;
            Assert.Equal(GrownHomeStep.Waypoint, GrownHome.Decide(i));
            i.WaypointsTried = 2;
            Assert.Equal(GrownHomeStep.OtherDoor, GrownHome.Decide(i));
            i.OnOtherDoor = true;
            Assert.NotEqual(GrownHomeStep.Teleport, GrownHome.Decide(i));
        }

        [Fact] public void Stall_RealClimb_Climbs()
        {
            var i = Far();
            i.StallDue = true;
            i.RealClimb = true;
            Assert.Equal(GrownHomeStep.Climb, GrownHome.Decide(i));
        }

        [Fact] public void NoProgressForSixtySeconds_Teleports_AndLineGivesWhy()
        {
            var i = Far();
            i.NoProgressSeconds = 60f;
            Assert.Equal(GrownHomeStep.Teleport, GrownHome.Decide(i));
            i.NoProgressSeconds = 59f;
            Assert.Equal(GrownHomeStep.Walk, GrownHome.Decide(i));
            var line = GrownHome.TeleportLine("Scavenger", 60f, "no way past a refused hop", 34.5f, "main entrance");
            Assert.Equal("Slime grown inside, teleport home (Scavenger): no progress for 60 s, no way past a refused hop, 34.5 m from the main entrance", line);
        }

        [Fact] public void ProgressWatch_ResetsOnGain_NotOnDoorSwitchOrSmallGain()
        {
            var w = new ProgressWatch();
            w.Seed(0f, 50f);
            w.Note(10f, 49.5f); // under 1 m
            Assert.Equal(20f, w.NoProgressSeconds(20f), 3);
            w.Note(30f, 48f); // a real gain
            Assert.Equal(10f, w.NoProgressSeconds(40f), 3);
            w.Seed(45f, 90f); // a door switch restarts the clock from the switch
            Assert.Equal(5f, w.NoProgressSeconds(50f), 3);
        }

        // ---- beside the door ----

        [Fact] public void BesideDoor_StallUsesTheDoor_NotTheTeleport()
        {
            var i = Far();
            i.NearestInsideDoorMeters = 4.9f;
            i.StallDue = true;
            Assert.Equal(GrownHomeStep.Exit, GrownHome.Decide(i));
        }

        [Fact] public void BesideDoor_SixtySeconds_UsesTheDoor()
        {
            var i = Far();
            i.NearestInsideDoorMeters = 5f;
            i.NoProgressSeconds = 61f;
            Assert.Equal(GrownHomeStep.Exit, GrownHome.Decide(i));
            i.NearestInsideDoorMeters = 5.5f;
            Assert.Equal(GrownHomeStep.Teleport, GrownHome.Decide(i));
        }
    }
}
