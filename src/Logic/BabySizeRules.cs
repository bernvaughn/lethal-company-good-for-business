namespace GoodForBusiness.Logic
{
    /// <summary>The size factor of a baby slime item. It never touches a grown slime.</summary>
    public static class BabySizeRules
    {
        public const float Default = 0.67f;
        public const float Min = 0.3f;
        public const float Max = 1.5f;

        public static float Sanitize(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f) return Default;
            return value < Min ? Min : value > Max ? Max : value;
        }

        /// <summary>The drawn scale of a baby item: body scale times the item boost times BabySize.</summary>
        public static float ItemScale(float bodyScale, float babySize, float boost) => bodyScale * boost * Sanitize(babySize);
    }
}
