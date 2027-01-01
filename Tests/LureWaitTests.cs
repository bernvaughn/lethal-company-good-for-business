using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LureWaitTests
    {
        private static readonly ISet<string> NoNever = SlimeCombat.ParseNames("");
        private static readonly (float x, float z)[] Crew = { (0f, 0f) };

        private static int Pick(float wait, (float x, float z) slime, List<(int, DistractSkip)>? skips = null)
        {
            var m = new DistractMonster { Name = "Blob", Alive = true, Outside = true, Pos = (30f, 0f), Speed = 3f, Chasing = true, WaitSeconds = wait };
            return DistractRoute.PickTarget(new[] { m }, Crew, null, slime, 0f, true, 40f, NoNever, skips);
        }

        [Fact]
        public void WaitIs120SecondsThenEndsAndPickSkipsWhileItRuns()
        {
            var w = new LureWaits();
            w.Note(1, 100f, 1, false, 0);
            Assert.Equal(120f, w.SecondsLeft(1, 100f, 1, false, 0));
            Assert.Equal(0f, w.SecondsLeft(1, 220f, 1, false, 0));
            var skips = new List<(int, DistractSkip)>();
            Assert.Equal(-1, Pick(60f, (40f, 0f), skips));
            Assert.Equal(DistractSkip.Waiting, skips[0].Item2);
            Assert.Equal(0, Pick(0f, (40f, 0f)));
        }

        [Fact]
        public void WaitDoublesAndNewLandingResets()
        {
            Assert.Equal(120f, LureWaits.WaitSeconds(1));
            Assert.Equal(240f, LureWaits.WaitSeconds(2));
            Assert.Equal(480f, LureWaits.WaitSeconds(3));
            var w = new LureWaits();
            w.Note(1, 0f, 1, false, 0);
            w.Note(1, 10f, 1, false, 0);
            Assert.Equal(2, w.Failures(1));
            Assert.Equal(240f, w.SecondsLeft(1, 10f, 1, false, 0));
            Assert.Equal(0f, w.SecondsLeft(1, 11f, 2, false, 0));
            Assert.Equal(0, w.Failures(1));
        }

        [Fact]
        public void OtherSlimesShareTheWait()
        {
            var w = new LureWaits();
            w.Note(7, 0f, 1, false, 0);
            float left = w.SecondsLeft(7, 5f, 1, false, 0);
            Assert.Equal(-1, Pick(left, (40f, 0f)));
            Assert.Equal(-1, Pick(left, (35f, 10f)));
        }

        [Fact]
        public void EarlyEndOnNearOrNewVictim()
        {
            var w = new LureWaits();
            w.Note(1, 0f, 1, false, 0);
            Assert.Equal(0f, w.SecondsLeft(1, 1f, 1, true, 0));
            Assert.Equal(1, w.Failures(1));
            w.Note(2, 0f, 1, true, 0);
            Assert.True(w.SecondsLeft(2, 1f, 1, true, 0) > 0f);
            Assert.True(w.SecondsLeft(2, 2f, 1, false, 0) > 0f);
            Assert.Equal(0f, w.SecondsLeft(2, 3f, 1, true, 0));
            w.Note(3, 0f, 1, false, 4);
            Assert.True(w.SecondsLeft(3, 1f, 1, false, 4) > 0f);
            Assert.True(w.SecondsLeft(3, 1f, 1, false, -1) > 0f);
            Assert.Equal(0f, w.SecondsLeft(3, 1f, 1, false, 5));
        }

        [Fact]
        public void LinesHoldNameAndSeconds()
        {
            var line = LureWaits.SkipLine("Blob", 184f, 2);
            Assert.Contains("Blob", line);
            Assert.Contains("184 s", line);
        }

        [Fact]
        public void FarChaseOnlyMonsterIsRefusedBeforeTheJump()
        {
            var skips = new List<(int, DistractSkip)>();
            var blob = new DistractMonster { Name = "Blob", Alive = true, Outside = true, Pos = (139f, 0f), Speed = 3f, Chasing = true };
            Assert.Equal(-1, DistractRoute.PickTarget(new[] { blob }, Crew, null, (400f, 0f), 0f, true, 40f, NoNever, skips, 350f));
            Assert.Equal(DistractSkip.FarFromCrew, skips[0].Item2);
            blob.Pos = (20f, 0f);
            Assert.Equal(0, DistractRoute.PickTarget(new[] { blob }, Crew, null, (300f, 0f), 0f, true, 40f, NoNever, null, 350f));
            blob.Pos = (139f, 0f); blob.Menaces = true;
            Assert.Equal(0, DistractRoute.PickTarget(new[] { blob }, Crew, null, (400f, 0f), 0f, true, 40f, NoNever, null, 350f));
            blob.Menaces = false; blob.Speed = 15f;
            Assert.Equal(0, DistractRoute.PickTarget(new[] { blob }, Crew, null, (400f, 0f), 0f, true, 40f, NoNever, null, 350f));
        }

        [Fact]
        public void HopTargetIsNeverNearerTheCrewThanTheMonster()
        {
            var ship = ((float x, float z)?)(0f, 0f);
            var monster = ((float x, float z)?)(60f, 0f);
            Assert.False(DistractRoute.IsSafeHop((100f, 0f), monster, Crew, ship, (50f, 0f), 12f));
            Assert.True(DistractRoute.IsSafeHop((100f, 0f), monster, Crew, ship, (110f, 0f), 12f));
        }

        [Fact]
        public void LeastBadHopIsNeverNearerTheCrewThanTheMonster()
        {
            var door = ((float x, float z)?)(0f, 0f);
            var cands = new List<(float x, float z)> { (30f, 0f), (20f, 5f) };
            // Monster 60 m out, every candidate is nearer the crew: no least-bad hop.
            Assert.False(DistractRoute.PickLeastBad((40f, 40f), (60f, 0f), Crew, door, cands, out _));
            Assert.Equal(DistractMove.HoldQuiet, DistractRoute.ChooseMove((40f, 40f), (60f, 0f), new[] { (55f, 0f) }, door, cands, 12f, false, out _));
            cands.Add((90f, 40f));
            Assert.True(DistractRoute.PickLeastBad((40f, 40f), (60f, 0f), Crew, door, cands, out var spot));
            Assert.Equal((90f, 40f), spot);
        }
    }
}
