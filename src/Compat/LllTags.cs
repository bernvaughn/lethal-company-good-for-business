using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Bootstrap;

namespace GoodForBusiness.Compat
{
    /// <summary>Reads LethalLevelLoader content tags by reflection. Empty when it is missing.</summary>
    public static class LllTags
    {
        private const string Guid = "imabatby.lethallevelloader";
        private static bool _off;
        private static int _builtCount = -1;
        private static readonly Dictionary<Item, List<string>> Map = new Dictionary<Item, List<string>>();

        public static IReadOnlyList<string> For(Item item)
        {
            if (_off || item == null || !Chainloader.PluginInfos.ContainsKey(Guid)) return Array.Empty<string>();
            try
            {
                var patched = Reflect.FindType("LethalLevelLoader", "LethalLevelLoader.PatchedContent");
                var list = patched != null ? Reflect.Get(patched, "ExtendedItems") as IList : null;
                if (list == null) return Array.Empty<string>();
                if (list.Count != _builtCount)
                {
                    Map.Clear();
                    foreach (var ext in list)
                    {
                        if (ext == null) continue;
                        if (!(Reflect.Get(ext, "Item") is Item it) || it == null) continue;
                        var tags = new List<string>();
                        if (Reflect.Get(ext, "ContentTags") is IEnumerable ct)
                            foreach (var tag in ct)
                                if (tag != null && Reflect.Get(tag, "contentTagName") is string n) tags.Add(n);
                        Map[it] = tags;
                    }
                    _builtCount = list.Count;
                }
                return Map.TryGetValue(item, out var found) ? found : Array.Empty<string>();
            }
            catch (Exception e)
            {
                _off = true;
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] LethalLevelLoader food tags are off: {e.GetType().Name}: {e.Message}");
                return Array.Empty<string>();
            }
        }
    }
}
