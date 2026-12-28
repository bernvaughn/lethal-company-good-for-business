using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Logic.SoftMods;

namespace GoodForBusiness.Compat
{
    /// <summary>Reads DawnLib tags by reflection. Returns "namespace:key" strings. Empty when DawnLib is missing.</summary>
    public static class DawnTags
    {
        private static readonly SoftLink Link = SoftMods.For(ModSpecs.DawnLib);
        private static MethodInfo? _getInfo;

        public static IReadOnlyList<string> For(Item item)
        {
            var result = new List<string>();
            if (item == null || !Link.Ready) return result;
            try
            {
                if (_getInfo == null)
                {
                    _getInfo = Link.Member("Dawn.ItemExtensions", "GetDawnInfo") as MethodInfo;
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
                Link.Fail($"reading tags failed ({e.GetType().Name}: {e.Message})");
            }
            return result;
        }
    }
}
