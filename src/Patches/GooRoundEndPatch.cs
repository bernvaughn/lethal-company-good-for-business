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

        internal static void Reset() => _snapshot = null;

        public static void Before()
        {
            _snapshot = null;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
            // A slime must never stay captured past the round. Release it before the snapshot.
            // A ship stack rider keeps its seat: the stack rides the ship home. A surface rider leaves its stack with a line.
            foreach (var sync in SlimeNetworkSync.All.ToArray())
            {
                if (sync == null || !sync.IsHeldAny) continue;
                var rider = sync.GetComponent<BusinessGooAI>();
                if (rider != null && StackHost.KeepsAtRoundEnd(rider)) continue;
                if (rider != null && StackHost.IsRider(rider)) StackHost.Leave(rider, StackLeave.RoundEnd);
                sync.ForceRelease();
            }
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
                if (goo != null && goo.IsSpawned)
                {
                    var spawned = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                    if (spawned != null && !spawned.Contains(goo)) spawned.Add(goo);
                    continue;
                }
                GooSpawner.Recreating = true;
                try { GooSpawner.Spawn(pair.Value); }
                finally { GooSpawner.Recreating = false; }
            }
        }

        /// <summary>Stands in for NetworkObject.Despawn(bool) inside the vanilla round-end methods. A living slime stays.</summary>
        public static void DespawnUnlessKept(NetworkObject no, bool destroy)
        {
            if (no != null && no.IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
            {
                var goo = no.GetComponent<BusinessGooAI>();
                if (goo != null && !goo.isEnemyDead && (goo.Sync == null || !goo.Sync.IsHeldAny || StackHost.KeepsAtRoundEnd(goo)))
                {
                    goo.TeleportToShipIfOutside();
                    var spawned = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                    if (spawned != null && !spawned.Contains(goo)) spawned.Add(goo);
                    return;
                }
            }
            if (no != null) no.Despawn(destroy);
        }

        internal static IEnumerable<CodeInstruction> ReplaceDespawn(IEnumerable<CodeInstruction> code, string where)
        {
            var target = AccessTools.Method(typeof(NetworkObject), nameof(NetworkObject.Despawn), new[] { typeof(bool) });
            var helper = AccessTools.Method(typeof(GooRoundEnd), nameof(DespawnUnlessKept));
            int count = 0;
            foreach (var ins in code)
            {
                if (ins.Calls(target)) { count++; yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Call, helper); }
                else yield return ins;
            }
            if (count == 0)
                ModLog.Warn($"No Despawn call found in {where}. Slimes use the respawn fallback.");
        }
    }

    [HarmonyPatch(typeof(RoundManager), "DespawnPropsAtEndOfRound")]
    internal static class GooDespawnPropsPatch
    {
        [HarmonyPrefix] private static void Prefix()
        {
            try
            {
                GooRoundEnd.Before();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GooDespawnPropsPatch.Prefix", faultEx);
            }
        }
        [HarmonyPostfix] private static void Postfix()
        {
            try
            {
                GooRoundEnd.After();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GooDespawnPropsPatch.Postfix", faultEx);
            }
        }
        [HarmonyTranspiler] private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> code) =>
            GooRoundEnd.ReplaceDespawn(code, "DespawnPropsAtEndOfRound");
    }

    [HarmonyPatch(typeof(RoundManager), "UnloadSceneObjectsEarly")]
    internal static class GooUnloadScenePatch
    {
        [HarmonyPrefix] private static void Prefix()
        {
            try
            {
                GooRoundEnd.Before();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GooUnloadScenePatch.Prefix", faultEx);
            }
        }
        [HarmonyPostfix] private static void Postfix()
        {
            try
            {
                GooRoundEnd.After();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("GooUnloadScenePatch.Postfix", faultEx);
            }
        }
        [HarmonyTranspiler] private static IEnumerable<CodeInstruction> Transpile(IEnumerable<CodeInstruction> code) =>
            GooRoundEnd.ReplaceDespawn(code, "UnloadSceneObjectsEarly");
    }
}
