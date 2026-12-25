using BepInEx.Bootstrap;

namespace GoodForBusiness.Compat
{
    /// <summary>Soft check for Hung to Dry. No type reference, so the mod needs no hard dependency.</summary>
    internal static class HungToDry
    {
        public const string Guid = "Militus.HungToDry";
        private static bool? _loaded;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);
    }
}
