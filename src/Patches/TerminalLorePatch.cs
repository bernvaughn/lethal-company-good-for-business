using GoodForBusiness.Logic;
using HarmonyLib;
using System.Linq;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Adds one terminal keyword per slime lore row. A minimal version: the "Terminal lore entries" task
    /// replaces it with scan unlocks and a list of slimes.
    /// </summary>
    [HarmonyPatch(typeof(Terminal), "Awake")]
    internal static class TerminalLorePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Terminal __instance)
        {
            try
            {
                var nodes = __instance.terminalNodes;
                if (nodes == null || nodes.allKeywords == null) return;
                var list = nodes.allKeywords.ToList();
                foreach (var entry in SlimeLore.All)
                {
                    if (list.Any(k => k != null && k.word == entry.Keyword)) continue;
                    var node = UnityEngine.ScriptableObject.CreateInstance<TerminalNode>();
                    node.name = "GfbLore_" + entry.Keyword;
                    node.displayText = entry.Text();
                    node.clearPreviousText = true;
                    node.maxCharactersToType = 25;
                    var keyword = UnityEngine.ScriptableObject.CreateInstance<TerminalKeyword>();
                    keyword.name = "GfbLoreKeyword_" + entry.Keyword;
                    keyword.word = entry.Keyword;
                    keyword.specialKeywordResult = node;
                    list.Add(keyword);
                }
                nodes.allKeywords = list.ToArray();
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Could not add the slime lore keywords: " + e.Message);
            }
        }
    }
}
