namespace GoodForBusiness.Logic
{
    /// <summary>The host's one session fact: has the ship landed since this lobby opened. Pure logic, no Unity types.</summary>
    public sealed class SessionGateState
    {
        public bool Landed { get; private set; }

        /// <summary>Host or load a save. The gate closes again.</summary>
        public void StartSession() => Landed = false;

        /// <summary>The first landing opens the gate. Take-off never closes it.</summary>
        public void NoteLanded() => Landed = true;
    }

    public enum HatchStep { Hatch, Wait }

    /// <summary>No feeding, growing or hatching before the first landing of a session.</summary>
    public static class SessionGate
    {
        public const string Tip = "Slimes eat after the first landing.";
        public const string RefusalReason = "waiting for the first landing";

        public static bool Closed(bool waitSetting, bool landedThisSession) => waitSetting && !landedThisSession;

        public static bool Blocks(bool closed, bool testHotkey) => closed && !testHotkey;

        public static HatchStep HatchNow(bool closed, bool testHotkey) => Blocks(closed, testHotkey) ? HatchStep.Wait : HatchStep.Hatch;

        /// <summary>A hatch that waited runs at the next take-off once the gate is open.</summary>
        public static bool PendingHatchDue(bool pending, bool closed) => pending && !closed;

        public static string OpenedLine() => "First landing of this session: slimes can now eat, grow and hatch.";

        public static string HotkeyLine(string action) => $"Test hotkey: {action} ignores the first-landing wait.";

        public static string HatchWaitsLine(int eggs) => $"Eggs wait for the first landing before they hatch ({eggs} in the ship).";
    }
}
