namespace GoodForBusiness.Logic
{
    /// <summary>The visual states a slime can show on the moon.</summary>
    public enum VisualState { DistractDance, EmoteDance, HappyDance, Hurt, Scared, Bounce, EatSquash, Neutral }

    /// <summary>Pure rule: a slime in the ship chain or in orbit shows only the orbit pose and tumble.</summary>
    public static class FloatPose
    {
        public static bool Allows(VisualState s, bool floating) => !floating || s == VisualState.Neutral;
    }

    /// <summary>Pure model of the host-side dance and face state of one slime, for the take-off and orbit test.</summary>
    public class SlimeVisualStates
    {
        public bool DistractDance, EmoteDance, HappyHold, Scared, Hurt;
        public bool Any => DistractDance || EmoteDance || HappyHold || Scared || Hurt;

        public void Clear() { DistractDance = EmoteDance = HappyHold = Scared = Hurt = false; }
    }
}
