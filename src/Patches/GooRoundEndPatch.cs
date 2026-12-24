using System.Collections.Generic;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Vanilla removes enemies at the end of a round. A grown slime lives on the ship, so snapshot each one before
    /// and respawn any that were removed after. A despawn is not a death, so no message shows.
    /// </summary>
    internal static class GooRoundEnd
    {
        private static List<GrownSlimeRecord>? _snapshot;

        public static void Before()
        {
            _snapshot = null;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            var list = new List<GrownSlimeRecord>();
            foreach (var goo in GooSpawner.Live) if (goo != null && goo.IsSpawned) list.Add(goo.ToRecord());
            _snapshot = list;
        }

        public static void After()
        {
            var snap = _snapshot;
            _snapshot = null;
            if (snap == null || snap.Count == 0) return;
            // Count the live ones left. Respawn only the missing ones, matched by count from the end.
            int alive = 0;
            foreach (var goo in GooSpawner.Live) if (goo != null && goo.IsSpawned) alive++;
            for (int i = alive; i < snap.Count; i++) GooSpawner.Spawn(snap[i]);
        }
    }

    [HarmonyPatch(typeof(RoundManager), "DespawnPropsAtEndOfRound")]
    internal static class GooDespawnPropsPatch
    {
        [HarmonyPrefix] private static void Prefix() => GooRoundEnd.Before();
        [HarmonyPostfix] private static void Postfix() => GooRoundEnd.After();
    }

    [HarmonyPatch(typeof(RoundManager), "UnloadSceneObjectsEarly")]
    internal static class GooUnloadScenePatch
    {
        [HarmonyPrefix] private static void Prefix() => GooRoundEnd.Before();
        [HarmonyPostfix] private static void Postfix() => GooRoundEnd.After();
    }
}
