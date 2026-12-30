namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The prompt box (feed, heal, bite) of a slime, from the visible dome.
    /// The dome has radius Diameter x scale and a flat bottom on the root. The box encloses it with a thin pad.
    /// A large pad would put the eye of a player who touches the body inside the box, and the ray would miss.
    /// </summary>
    public static class FeedBox
    {
        /// <summary>Local pad per side, at scale 1.</summary>
        public const float Pad = 0.01f;

        public static float BodyRadius(float scale) => DeadSlimeBox.Diameter * scale;

        public static float BodyHeight(float scale) => (1f - DeadSlimeBox.FloorY) * DeadSlimeBox.Diameter * scale;

        /// <summary>Local box size at scale 1.</summary>
        public static (float x, float y, float z) Size
        {
            get
            {
                float w = 2f * (DeadSlimeBox.Diameter + Pad);
                return (w, BodyHeight(1f) + Pad, w);
            }
        }

        /// <summary>Local box centre at scale 1.</summary>
        public static (float x, float y, float z) Center => (0f, (BodyHeight(1f) + Pad) / 2f, 0f);

        /// <summary>Hit box size (shovel, knife, shotgun) at body scale k: the dome box, grown with the body.</summary>
        public static (float x, float y, float z) HitBoxSize(float scale) =>
            (Size.x * scale, Size.y * scale, Size.z * scale);

        /// <summary>Hit box centre at body scale k.</summary>
        public static (float x, float y, float z) HitBoxCenter(float scale) =>
            (Center.x * scale, Center.y * scale, Center.z * scale);

        public static float HalfWidth(float scale) => Size.x / 2f * scale;
        public static float CenterY(float scale) => Center.y * scale;
    }
}
