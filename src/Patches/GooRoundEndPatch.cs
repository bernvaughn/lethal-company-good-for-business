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
        private static List<KeyValuePair<BusinessGooAI, GrownSlimeRecord>>? _snapshot;

        public static void Before()
        {
            _snapshot = null;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            // A slime must never stay captured past the round. Release it before the snapshot.
            foreach (var sync in SlimeNetworkSync.All.ToArray())
                if (sync != null && sync.IsCaptured) sync.ForceRelease();
            var list = new List<KeyValuePair<BusinessGooAI, GrownSlimeRecord>>();
            foreach (var goo in GooSpawner.Live)
                if (goo != null && goo.IsSpawned) list.Add(new KeyValuePair<BusinessGooAI, GrownSlimeRecord>(goo, goo.ToRecord()));
            _snapshot = list;
        }

        public static void After()
        {
            var snap = _snapshot;
            _snapshot = null;
            if (snap == null) return;
            // Respawn only the goos that are gone. A despawned object is destroyed or no longer spawned.
            foreach (var pair in snap)
            {
                var goo = pair.Key;
                if (goo != null && goo.IsSpawned) continue;
                GooSpawner.Spawn(pair.Value);
            }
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
