namespace GoodForBusiness.Logic
{
    public enum FaceTarget { Monster, Hop, Casino, Player, Seat }

    public static class SlimeFacing
    {
        public const float SettleSeconds = 0.5f;

        public static FaceTarget Choose(bool hopping, bool onTrip, float secondsSinceLanding,
            bool lungeAtMonster, bool casinoFacing, bool seated = false)
        {
            if (seated) return FaceTarget.Seat; // a stack rider turns with its base, nothing else
            if (lungeAtMonster) return FaceTarget.Monster;
            if (hopping) return FaceTarget.Hop;
            if (casinoFacing) return FaceTarget.Casino;
            if (onTrip || secondsSinceLanding < SettleSeconds) return FaceTarget.Hop;
            return FaceTarget.Player;
        }
    }
}
