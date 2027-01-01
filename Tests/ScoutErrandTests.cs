using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class ScoutErrandTests
{
    private static ErrandCandidate At(float path, float flat = -1f, float dy = 0f) =>
        new ErrandCandidate { Exists = true, PathMeters = path, FlatMeters = flat < 0f ? path : flat, Dy = dy };

    private static ErrandInput Base() => new ErrandInput { UnlocksDoors = true, CollectsKeys = true, FreeToRun = true };

    [Fact]
    public void ConstantsMatchTheDesign()
    {
        Assert.Equal(10f, ScoutErrand.DoorSideTripMeters);
        Assert.Equal(8f, ScoutErrand.KeySideTripMeters);
    }

    [Fact]
    public void NearDoorStartsAnErrandAndFarDoorDoesNot()
    {
        var i = Base(); i.Door = At(9.9f);
        Assert.Equal(ErrandKind.Door, ScoutErrand.Choose(i));
        i.Door = At(10.5f);
        Assert.Equal(ErrandKind.None, ScoutErrand.Choose(i));
    }

    [Fact]
    public void NearKeyStartsAnErrandAndFarKeyDoesNot()
    {
        var i = Base(); i.Key = At(7.5f);
        Assert.Equal(ErrandKind.Key, ScoutErrand.Choose(i));
        i.Key = At(8.5f);
        Assert.Equal(ErrandKind.None, ScoutErrand.Choose(i));
    }

    [Fact]
    public void AThingOnAnotherLevelIsNotNear()
    {
        var i = Base(); i.Door = At(5f, 5f, 6f);
        Assert.Equal(ErrandKind.None, ScoutErrand.Choose(i));
    }

    [Fact]
    public void SettingsOffStartNothing()
    {
        var i = Base(); i.Door = At(2f); i.Key = At(2f);
        i.UnlocksDoors = false; i.CollectsKeys = false;
        Assert.Equal(ErrandKind.None, ScoutErrand.Choose(i));
        i.UnlocksDoors = true;
        Assert.Equal(ErrandKind.Door, ScoutErrand.Choose(i));
        i.UnlocksDoors = false; i.CollectsKeys = true;
        Assert.Equal(ErrandKind.Key, ScoutErrand.Choose(i));
    }

    [Fact]
    public void NoErrandWhileNotFreeToRun()
    {
        var i = Base(); i.Door = At(2f); i.FreeToRun = false;
        Assert.Equal(ErrandKind.None, ScoutErrand.Choose(i));
    }

    [Fact]
    public void WalksThenUnlocksAtTheDoor()
    {
        var i = Base(); i.Current = ErrandKind.Door; i.Door = At(6f);
        Assert.Equal(ErrandAction.Walk, ScoutErrand.Step(i));
        i.Door = At(1f);
        Assert.Equal(ErrandAction.Unlock, ScoutErrand.Step(i));
    }

    [Fact]
    public void WalksThenTakesTheKey()
    {
        var i = Base(); i.Current = ErrandKind.Key; i.Key = At(5f);
        Assert.Equal(ErrandAction.Walk, ScoutErrand.Step(i));
        i.Key = At(0.5f);
        Assert.Equal(ErrandAction.TakeKey, ScoutErrand.Step(i));
    }

    [Fact]
    public void ADoorThatStaysLockedIsGivenUp()
    {
        var i = Base(); i.Current = ErrandKind.Door; i.Door = At(1f);
        i.UnlockCalled = true; i.DoorStillLocked = true; i.SecondsSinceUnlockCall = 0.5f;
        Assert.Equal(ErrandAction.Walk, ScoutErrand.Step(i));
        i.SecondsSinceUnlockCall = ScoutErrand.UnlockCheckSeconds;
        Assert.Equal(ErrandAction.GiveUp, ScoutErrand.Step(i));
    }

    [Fact]
    public void AnUnlockThatWorkedEndsTheErrandWithoutGivingUp()
    {
        var i = Base(); i.Current = ErrandKind.Door; i.Door = At(1f);
        i.UnlockCalled = true; i.DoorStillLocked = false;
        Assert.Equal(ErrandAction.None, ScoutErrand.Step(i));
    }

    [Fact]
    public void ErrandTimeoutNeverTrapsTheScout()
    {
        foreach (var kind in new[] { ErrandKind.Door, ErrandKind.Key })
        {
            var i = Base(); i.Current = kind; i.Door = At(8f); i.Key = At(8f);
            i.SecondsInErrand = ScoutErrand.ErrandTimeoutSeconds;
            Assert.Equal(ErrandAction.GiveUp, ScoutErrand.Step(i));
        }
    }

    [Fact]
    public void AnUnreachableDoorIsGivenUpAtTheTimeout()
    {
        var i = Base(); i.Current = ErrandKind.Door; i.Door = At(8f);
        for (float t = 0f; t < 100f; t += 1f)
        {
            i.SecondsInErrand = t;
            if (ScoutErrand.Step(i) == ErrandAction.GiveUp) { Assert.True(t <= ScoutErrand.ErrandTimeoutSeconds); return; }
        }
        Assert.Fail("The errand never ended.");
    }

    [Fact]
    public void AVanishedTargetOrASettingTurnedOffEndsTheErrand()
    {
        var i = Base(); i.Current = ErrandKind.Key;
        Assert.Equal(ErrandAction.GiveUp, ScoutErrand.Step(i));
        i.Key = At(1f); i.CollectsKeys = false;
        Assert.Equal(ErrandAction.GiveUp, ScoutErrand.Step(i));
    }

    [Fact]
    public void LeavingTheRunningLegEndsTheErrand()
    {
        var i = Base(); i.Current = ErrandKind.Door; i.Door = At(3f); i.FreeToRun = false;
        Assert.Equal(ErrandAction.GiveUp, ScoutErrand.Step(i));
    }

    [Fact]
    public void AtMostOnePathSearchPerCheck()
    {
        int searches = 0, checks = 0;
        foreach (bool door in new[] { false, true })
            foreach (bool key in new[] { false, true })
                for (int turn = 0; turn < 4; turn++)
                {
                    checks++;
                    var which = ScoutErrand.WhichToMeasure(door, key, turn % 2 == 1);
                    if (which != ErrandKind.None) searches++;
                }
        Assert.Equal(16, checks);
        Assert.Equal(12, searches);
        Assert.True(searches <= checks);
    }

    [Fact]
    public void BothInRangeTakeTurns()
    {
        Assert.Equal(ErrandKind.Door, ScoutErrand.WhichToMeasure(true, true, false));
        Assert.Equal(ErrandKind.Key, ScoutErrand.WhichToMeasure(true, true, true));
    }
}
