namespace GoodForBusiness.Compat
{
    /// <summary>Holds what the plain terminal page needs to know about Interactive Terminal API. No type of that mod appears here.</summary>
    internal static class InteractiveTerminalBridge
    {
        public const string Guid = "WhiteSpike.InteractiveTerminalAPI";

        /// <summary>True once the interactive slime list is registered. The plain page then stays out of its way.</summary>
        public static bool AppRegistered { get; set; }
    }
}
