using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;

namespace GoodForBusiness.Compat
{
    /// <summary>Reads DawnLib tags by reflection. Returns "namespace:key" strings. Empty when DawnLib is missing.</summary>
    public static class DawnTags
    {
        private const string Guid = "com.github.teamxiaolan.dawnlib";
        private static bool _off;
        private static MethodInfo? _getInfo;

        public static IReadOnlyList<string> For(Item item)
        {
            var result = new List<string>();
            if (_off || item == null || !Chainloader.PluginInfos.ContainsKey(Guid)) return result;
            try
            {
                if (_getInfo == null)
                {
                    var ext = Reflect.FindType(Guid, "Dawn.ItemExtensions");
                    _getInfo = ext?.GetMethod("GetDawnInfo", BindingFlags.Public | BindingFlags.Static);
                    if (_getInfo == null) throw new MissingMethodException("Dawn.ItemExtensions.GetDawnInfo");
                }
                var info = _getInfo.Invoke(null, new object[] { item });
                if (info == null) return result;
                var all = info.GetType().GetMethod("AllTags", Reflect.All)?.Invoke(info, null) as IEnumerable;
                if (all == null) return result;
                foreach (var tag in all)
                {
                    if (tag == null) continue;
                    var ns = Reflect.Get(tag, "Namespace") as string;
                    var key = Reflect.Get(tag, "Key") as string;
                    if (key != null) result.Add((ns ?? "") + ":" + key);
                }
            }
            catch (Exception e)
            {
                _off = true;
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] DawnLib food tags are off: {e.GetType().Name}: {e.Message}");
            }
            return result;
        }
    }
}
