namespace GoodForBusiness.Logic
{
    /// <summary>Allowed ranges for config values, and clamping.</summary>
    public static class ConfigRules
    {
        public const int RarityMin = 0;
        public const int EggValueMin = 1;
        public const int GrowthCostMin = 1;
        public const int BeehiveValueMin = 1;
        public const float TripSecondsMin = 1f;
        public const float TripSecondsMax = 3600f;
        public const int FoodMultiplierMin = 1;
        public const int FoodMultiplierMax = 100;
        public const float BobMin = 0f;
        public const float IdleSecondsMin = 1f;
        public const float IdleSecondsMax = 600f;
        public const float CompanyRangeMultiplierMin = 1f;
        public const float CompanyRangeMultiplierMax = 10f;
        public const float LandingMetersMin = 10f;
        public const float LandingMetersMax = 100f;
        public const float LandingMetersDefault = 40f;
        public const int HopsCountMin = 1;
        public const int HopsCountMax = 20;

        public const int MonsterHitDamageMin = 1;
        public const int MonsterHitDamageMax = 100;
        public const int FightBackStageMin = 0;
        public const int FightBackStageMax = 10;
        public const int FightBackDamageMin = 0;
        public const int FightBackDamageMax = 10;

        public static int Clamp(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static float Clamp(float value, float min, float max)
        {
            if (float.IsNaN(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        /// <summary>
        /// The value for [Grown Slime] RegrowPerDay after the old [Medic Slime] value is moved over.
        /// Null when there is nothing to move: no old value, a bad one, or the new key was already changed.
        /// </summary>
        public static float? MigratedRegrow(string? oldRaw, float newValue, float newDefault)
        {
            if (oldRaw == null) return null;
            if (!float.TryParse(oldRaw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var old)) return null;
            if (float.IsNaN(old) || float.IsInfinity(old)) return null;
            if (System.Math.Abs(newValue - newDefault) > 1e-6f) return null;
            return Clamp(old, 0f, 1f);
        }
    }
}
