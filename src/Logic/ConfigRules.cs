using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Allowed ranges for config values, and clamping.</summary>
    public static class ConfigRules
    {
        public const float CasinoWatchMetersDefault = 10f;
        public const float CasinoWatchMetersMin = 2f;
        public const float CasinoWatchMetersMax = 40f;

        /// <summary>Old [Danger] keys that are retired. An old config loads and the keys are dropped.</summary>
        public static readonly string[] RetiredDangerKeys = { "MonstersThatAttackSlimes", "HungToDrySpidersAttackSlimes" };

        /// <summary>Old [Distraction Slime] keys that are retired.</summary>
        public static readonly string[] RetiredDistractionKeys = { "Distracts" };

        public const int RarityMin = 0;
        public const int EggValueMin = 1;
        public const int StorePriceMin = 0;
        public const int StorePriceMax = 9999;
        public const int StorePriceDefault = 100;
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
        public const float LaunchMaxWideMin = 20f;
        public const float LaunchMaxWideMax = 150f;
        public const float LaunchMaxWideDefault = 80f;
        public const int WalkMapNodesMin = 2000, WalkMapNodesMax = 200000, WalkMapNodesDefault = 20000;
        public const float WalkMapMetersMin = 2f, WalkMapMetersMax = 60f, WalkMapMetersDefault = 12f;
        public const float WalkMapSliceMsMin = 1f, WalkMapSliceMsMax = 16f, WalkMapSliceMsDefault = 4f;
        public const float WalkMapWaitMin = 0f, WalkMapWaitMax = 10f, WalkMapWaitDefault = 2f;

        /// <summary>The widest search for a too-big landing spot: never less than the normal landing range.</summary>
        public static float WideLaunchMeters(float wide, float landing) => Math.Max(Clamp(wide, LaunchMaxWideMin, LaunchMaxWideMax), landing);
        public const float BuildingClearanceMin = 0f;
        public const float BuildingClearanceMax = 5f;
        public const float BuildingClearanceDefault = 1f;
        public const float LaunchMinMetersMin = 2f;
        public const float LaunchMinMetersMax = 40f;
        public const float LaunchMinMetersDefault = 10f;
        public const float LaunchMaxMetersMin = 4f;
        public const float LaunchMaxMetersMax = 60f;
        public const float LaunchMaxMetersDefault = 20f;
        public const float OrbitMinDefault = 20f, OrbitMinMin = 10f, OrbitMinMax = 60f;
        public const float OrbitMaxDefault = 85f, OrbitMaxMin = 30f, OrbitMaxMax = 200f;
        public const float OrbitBandMinWidth = 10f;
        public const float OrbitTumbleSpeedDefault = 1f, OrbitTumbleSpeedMin = 0f, OrbitTumbleSpeedMax = 3f;
        public const int ChainMaxPerStrandMin = 1;
        public const int ChainMaxPerStrandMax = 12;
        public const int ChainMaxPerStrandDefault = 4;
        public const float ChainMaxDepthMin = 6f;
        public const float ChainMaxDepthMax = 60f;
        public const float ChainMaxDepthDefault = 18f;
        public const float TooBigLaunchLeadMin = 0f;
        public const float TooBigLaunchLeadMax = 15f;
        public const float TooBigLaunchLeadDefault = 3f;
        public const float NearShipMinMetersMin = 2f;
        public const float NearShipMinMetersMax = 60f;
        public const float NearShipMinMetersDefault = 15f;
        public const float NearShipMaxMetersMin = 4f;
        public const float NearShipMaxMetersMax = 100f;
        public const float NearShipMaxMetersDefault = 25f;
        public const int HopsCountMin = 1;
        public const int HopsCountMax = 20;
        public const float HopLengthMultiplierMin = 0.5f;
        public const float HopLengthMultiplierMax = 4f;
        public const float HopLengthMultiplierDefault = 2f;
        public const float TravelPauseMultiplierMin = 0.1f;
        public const float TravelPauseMultiplierMax = 1f;
        public const float TravelPauseMultiplierDefault = 0.4f;

        public const int MonsterHitDamageMin = 1;
        public const int MonsterHitDamageMax = 100;
        public const int ExplosionDamageMin = 0;
        public const int ExplosionDamageMax = 100;
        public const int FightBackStageMin = 0;
        public const int FightBackStageMax = 10;
        public const int FightBackDamageMin = 0;
        public const int FightBackDamageMax = 10;

        /// <summary>The launch ring from the hull. The far limit is always above the near one.</summary>
        public static (float min, float max) LaunchBand(float min, float max) => (min, Math.Max(max, min + 1f));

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

        /// <summary>
        /// The new default for a name list that still holds an earlier default (same names, any order, case or spacing).
        /// Null when the list was edited, is empty, or already is the new default.
        /// </summary>
        /// <summary>The new default when the value still equals the old default, else null (an edited value stays).</summary>
        public static float? MigratedOldDefault(float current, float oldDefault, float newDefault) =>
            Math.Abs(current - oldDefault) < 0.0001f ? newDefault : (float?)null;

        public static string? MigratedNameList(string? current, string newDefault, System.Collections.Generic.IEnumerable<string> previousDefaults)
        {
            if (string.IsNullOrWhiteSpace(current)) return null;
            var now = SlimeCombat.ParseNames(current);
            if (now.Count == 0 || now.SetEquals(SlimeCombat.ParseNames(newDefault))) return null;
            foreach (var prev in previousDefaults)
                if (now.SetEquals(SlimeCombat.ParseNames(prev))) return newDefault;
            return null;
        }
    }
}
