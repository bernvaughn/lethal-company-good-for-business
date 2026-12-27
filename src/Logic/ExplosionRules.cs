namespace GoodForBusiness.Logic
{
    /// <summary>Where an explosion came from. Used only for the debug line and the death notice.</summary>
    public enum ExplosionSource { Unknown, OldBirdMissile, Landmine, Lightning }

    /// <summary>Pure rules for explosions that hurt slimes. No game types.</summary>
    public static class ExplosionRules
    {
        /// <summary>
        /// True when an explosion hurts a slime. A baby is never hurt. A lightning strike that a Battery Slime
        /// rod takes does no damage. Damage 0 turns the rule off. The edge of the damage range still hurts.
        /// </summary>
        public static bool Hurts(bool isGrownSlime, bool rodStrike, float distance, float damageRange, int damage)
        {
            if (!isGrownSlime || rodStrike || damage <= 0) return false;
            return distance <= damageRange;
        }

        public static string Cause(ExplosionSource source)
        {
            switch (source)
            {
                case ExplosionSource.OldBirdMissile: return "Old Bird missile";
                case ExplosionSource.Landmine: return "landmine";
                case ExplosionSource.Lightning: return "lightning";
                default: return "explosion";
            }
        }
    }
}
