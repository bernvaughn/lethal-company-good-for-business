namespace GoodForBusiness.Logic
{
    public enum TakeOffTeleportDecision { Teleport, Skip, HandToChain }

    /// <summary>
    /// The rule at the one place where a slime is teleported to the ship at take-off. A too-big slime never goes aboard or to the
    /// deck while the chain is on: its safe place is its chain place. Pure.
    /// </summary>
    public static class TakeOffTeleport
    {
        public static TakeOffTeleportDecision Decide(bool isTooBig, bool inFacility, bool heldByChain, bool onShell, bool chainEnabled, bool takeOffActive)
        {
            if (!isTooBig) return TakeOffTeleportDecision.Teleport;
            if (heldByChain || onShell) return TakeOffTeleportDecision.Skip;
            if (!chainEnabled) return TakeOffTeleportDecision.Teleport; // no chain: the old deck rule
            if (inFacility) return TakeOffTeleportDecision.Teleport;   // cannot fly to the chain from inside: deck, outside the hull
            return takeOffActive ? TakeOffTeleportDecision.HandToChain : TakeOffTeleportDecision.Teleport;
        }
    }
}
