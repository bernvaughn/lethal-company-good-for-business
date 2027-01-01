using System.Collections.Generic;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Lists each vanilla Key item when it starts, so a grown Scout never searches the scene for keys.
    /// The list is pruned of destroyed keys when it is read.
    /// </summary>
    [HarmonyPatch(typeof(GrabbableObject), "Start")]
    internal static class KeyItemTrackPatch
    {
        internal static readonly List<KeyItem> Keys = new List<KeyItem>();

        [HarmonyPostfix]
        private static void Postfix(GrabbableObject __instance)
        {
            try
            {
                if (__instance is KeyItem key && !Keys.Contains(key)) Keys.Add(key);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("KeyItemTrackPatch.Postfix", faultEx);
            }
        }

        /// <summary>The live keys. Destroyed ones leave the list here.</summary>
        internal static List<KeyItem> Live()
        {
            Keys.RemoveAll(k => k == null);
            return Keys;
        }
    }
}
