namespace GoodForBusiness.Logic
{
    public enum PorterStartStep { Idle, Blocked, Launch, Begin, OpenDropship }

    public struct PorterStartInput
    {
        public bool Open, WanderOn, Recall, GaveUp, Home, Brave, Targeted, MonsterNear;
        public int PileCount, NotedCount;
        public bool Aboard, TooBig, CanWalkOut, LaunchOn;
        /// <summary>The dropship is ready to open and this Porter may take the job (it owns the claim or it is free).</summary>
        public bool OpenDropship;
        /// <summary>Why the launch cannot happen now. Empty when it is free.</summary>
        public string LaunchBusy;
    }

    public struct PorterStartResult
    {
        public PorterStartStep Step;
        /// <summary>Never empty for Blocked.</summary>
        public string Reason;
        /// <summary>The give-up mark from an earlier turn-back goes: the slime is home.</summary>
        public bool ClearGaveUp;
    }

    /// <summary>Pure rule: may an idle Porter start a run, and how. A block always has a reason.</summary>
    public static class PorterStart
    {
        public static PorterStartResult Decide(PorterStartInput i)
        {
            var r = new PorterStartResult { Step = PorterStartStep.Idle, Reason = "", ClearGaveUp = i.GaveUp && i.Home };
            if (!i.WanderOn || i.Recall || !i.Open) return r;
            bool gaveUp = i.GaveUp && !i.Home;
            if (gaveUp) return Block(r, "gave up a trip, it waits until it is home");
            bool near = i.Brave ? i.Targeted : i.MonsterNear;
            if (near) return Block(r, i.Brave ? "a monster is after it" : "a monster is near");
            if (i.OpenDropship)
            {
                if (i.Aboard && !i.TooBig && !i.CanWalkOut)
                {
                    if (!i.LaunchOn) return Block(r, "aboard with no way out and launch is off");
                    if (!string.IsNullOrEmpty(i.LaunchBusy)) return Block(r, "launch busy: " + i.LaunchBusy);
                    r.Step = PorterStartStep.Launch;
                    return r;
                }
                r.Step = PorterStartStep.OpenDropship;
                return r;
            }
            if (i.PileCount <= 0) return Block(r, "no item in the pile (" + i.NotedCount + " noted)");
            if (i.Aboard && !i.TooBig && !i.CanWalkOut)
            {
                if (!i.LaunchOn) return Block(r, "aboard with no way out and launch is off");
                if (!string.IsNullOrEmpty(i.LaunchBusy)) return Block(r, "launch busy: " + i.LaunchBusy);
                r.Step = PorterStartStep.Launch;
                return r;
            }
            r.Step = PorterStartStep.Begin;
            return r;
        }

        private static PorterStartResult Block(PorterStartResult r, string why)
        {
            r.Step = PorterStartStep.Blocked;
            r.Reason = why;
            return r;
        }
    }
}
