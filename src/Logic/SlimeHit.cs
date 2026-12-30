using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum SlimeNoise { None, HopLanding, Spit, Dance, Hurt }

    public static class SlimeHit
    {
        public const float SlimeGraceSeconds = 2f;
        public const float DogBiteReach = 2.2f;

        /// <summary>How far a slime noise carries.</summary>
        public static float HearingRange(SlimeNoise kind)
        {
            switch (kind)
            {
                case SlimeNoise.HopLanding: return 8f;
                case SlimeNoise.Spit: return 10f;
                case SlimeNoise.Dance: return 12f;
                case SlimeNoise.Hurt: return 14f;
                default: return 0f;
            }
        }

        public static bool InGrace(float now, float lastHitAt) => lastHitAt >= 0f && now - lastHitAt < SlimeGraceSeconds;

        // A kill request costs health just like a bite. A zero-force contact does nothing.
        public static int Damage(bool allowed, bool inGrace, bool kill, int force, int biteDamage)
            => !allowed || inGrace ? 0 : kill ? biteDamage : System.Math.Max(0, force);

        public static string LogLine(string enemy, string call, int damage, int health)
            => string.Format(CultureInfo.InvariantCulture, "Monster hit: {0} via {1}, {2} damage, {3} health left.", enemy, call, damage, health);
    }
}
