using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests;

public class SessionGateTests
{
    private static bool Closed(SessionGateState s, bool setting = true) => SessionGate.Closed(setting, s.Landed);

    [Fact]
    public void NewGameIsClosed()
    {
        var s = new SessionGateState();
        s.StartSession();
        Assert.True(Closed(s));
    }

    [Fact]
    public void LoadedSaveIsClosedLikeANewGame()
    {
        var s = new SessionGateState();
        s.NoteLanded();
        s.StartSession(); // leave and load another save
        Assert.True(Closed(s));
    }

    [Fact]
    public void LandedOnceOpens()
    {
        var s = new SessionGateState();
        s.StartSession();
        s.NoteLanded();
        Assert.False(Closed(s));
    }

    [Fact]
    public void BackInOrbitStaysOpen()
    {
        var s = new SessionGateState();
        s.StartSession();
        s.NoteLanded();
        // Take-off and a later orbit call nothing on the state.
        Assert.False(Closed(s));
    }

    [Fact]
    public void SettingOffIsAlwaysOpen()
    {
        var s = new SessionGateState();
        s.StartSession();
        Assert.False(Closed(s, false));
    }

    [Fact]
    public void ClientJoiningBeforeLandingReadsTrueAfterReadsFalse()
    {
        var s = new SessionGateState();
        s.StartSession();
        bool published = Closed(s); // the host's published bool
        Assert.True(published);
        s.NoteLanded();
        published = Closed(s);
        Assert.False(published);
    }

    [Fact]
    public void HotkeyBypassesTheGate()
    {
        Assert.True(SessionGate.Blocks(true, false));
        Assert.False(SessionGate.Blocks(true, true));
        Assert.False(SessionGate.Blocks(false, false));
        Assert.Equal(HatchStep.Wait, SessionGate.HatchNow(true, false));
        Assert.Equal(HatchStep.Hatch, SessionGate.HatchNow(true, true));
        Assert.Equal(HatchStep.Hatch, SessionGate.HatchNow(false, false));
    }

    [Fact]
    public void HeldHatchIsDueOnlyAfterLanding()
    {
        Assert.False(SessionGate.PendingHatchDue(true, true));
        Assert.True(SessionGate.PendingHatchDue(true, false));
        Assert.False(SessionGate.PendingHatchDue(false, false));
    }

    [Fact]
    public void TextsAreFixed()
    {
        Assert.Equal("Slimes eat after the first landing.", SessionGate.Tip);
        Assert.Contains("ignores the first-landing wait", SessionGate.HotkeyLine("hatch"));
    }
}
