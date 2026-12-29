using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public struct MedicPlayer
    {
        public int Health;
        /// <summary>Controlled by a person and not dead.</summary>
        public bool Alive;
        public bool Inside;
        /// <summary>Nav route length in metres, or the straight line when there is no nav path.</summary>
        public float Route;
        public float Straight;
        /// <summary>Another Medic goes to this player.</summary>
        public bool Claimed;
        /// <summary>A bite would be refused because the Medic is too small.</summary>
        public bool TooSmall;
    }

    public enum MedicStep { None, Go, Wait, Done }

    public struct MedicInput
    {
        public bool HasTarget;
        public bool Alive;
        public bool Inside;
        public int Health;
        public int Level;
        public bool TooSmall;
        public bool Beside;
        /// <summary>Seconds beside the player. 0 when not there yet.</summary>
        public float SecondsBeside;
        public float StayBesideSeconds;
    }

    /// <summary>The Medic Slime goes to a badly hurt player outside. Healing stays the player's bite. Pure logic.</summary>
    public static class MedicCall
    {
        public const int DefaultLevel = 50;

        /// <summary>The most hurt player the Medic goes to, then the nearest. -1 for none.</summary>
        public static int Pick(IReadOnlyList<MedicPlayer> players, int level, float range, float jumpReach)
        {
            int best = -1;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (!p.Alive || p.Inside || p.Claimed || p.TooSmall || p.Health >= level) continue;
                if (!HelperJump.InReach(p.Route, p.Straight, range, jumpReach)) continue;
                if (best < 0 || p.Health < players[best].Health || p.Health == players[best].Health && p.Straight < players[best].Straight) best = i;
            }
            return best;
        }

        public static MedicStep Decide(MedicInput i)
        {
            if (!i.HasTarget) return MedicStep.None;
            if (!i.Alive || i.Inside || i.Health >= i.Level || i.TooSmall) return MedicStep.Done;
            if (!i.Beside) return MedicStep.Go;
            return i.SecondsBeside >= i.StayBesideSeconds ? MedicStep.Done : MedicStep.Wait;
        }
    }
}
