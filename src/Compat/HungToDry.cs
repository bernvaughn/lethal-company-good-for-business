using GoodForBusiness.Logic.SoftMods;

namespace GoodForBusiness.Compat
{
    /// <summary>Soft check for Hung to Dry. No type reference, so the mod needs no hard dependency.</summary>
    internal static class HungToDry
    {
        public const string Guid = "Militus.HungToDry";
        internal static readonly SoftLink Link = SoftMods.For(ModSpecs.HungToDry);

        public static bool Loaded => Link.Ready;
    }
}
