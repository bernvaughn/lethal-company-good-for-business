using System;
using System.Collections.Generic;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// Host only. An Old Bird that sees no player targets a slime it sees, through its own threat system.
    /// A player in sight always wins. The pick rule is <see cref="OldBirdAim"/>.
    /// </summary>
    [HarmonyPatch(typeof(RadMechAI), nameof(RadMechAI.CheckSightForThreat))]
    internal static class OldBirdSlimePatch
    {
        private static readonly Dictionary<RadMechAI, BusinessGooAI> Last = new Dictionary<RadMechAI, BusinessGooAI>();

        internal static void Reset() => Last.Clear();

        [HarmonyPostfix]
        private static void Postfix(RadMechAI __instance, ref bool __result)
        {
            try
            {
                if (!__instance.IsServer || !__instance.IsOwner || __instance.isEnemyDead) return;
                if (__instance.targetedThreat != null && __instance.targetedThreat.threatScript is GameNetcodeStuff.PlayerControllerB) return;
                var eye = __instance.eye != null ? __instance.eye : __instance.transform;

                bool playerVisible = false;
                foreach (var p in StartOfRound.Instance.allPlayerScripts)
                {
                    if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                    var to = p.gameplayCamera.transform.position - eye.position;
                    if (to.magnitude > OldBirdAim.SightMeters) continue;
                    if (Vector3.Angle(eye.forward, to) > OldBirdAim.HalfAngle) continue;
                    if (Physics.Linecast(eye.position, p.gameplayCamera.transform.position, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                    playerVisible = true;
                    break;
                }
                if (playerVisible) return; // vanilla finds the player

                var live = GooSpawner.Live;
                var goos = new List<BusinessGooAI>(live.Count);
                var rows = new List<(float, float, bool, bool)>(live.Count);
                foreach (var g in live)
                {
                    if (g == null) continue;
                    var to = g.transform.position + Vector3.up * 0.5f - eye.position;
                    bool seen = !Physics.Linecast(eye.position, g.transform.position + Vector3.up * 0.5f,
                        StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                    float angle = Vector3.Angle(eye.forward, to);
                    goos.Add(g);
                    rows.Add((to.magnitude, angle, seen, !g.ThreatDead()));
                }
                int i = OldBirdAim.Pick(false, rows);
                if (i < 0) { Last.Remove(__instance); return; }

                var goo = goos[i];
                IVisibleThreat threat = goo;
                if (__instance.targetedThreat != null && ReferenceEquals(__instance.targetedThreat.threatScript, threat))
                {
                    __result = true;
                    return;
                }
                float dist = rows[i].Item1;
                __instance.SetTargetToThreatClientRpc(goo.NetworkObject, goo.transform.position);
                __instance.SetTargetedThreat(threat, goo.transform.position, dist);
                goo.ShowScared();
                __result = true;
                if (!Last.TryGetValue(__instance, out var prev) || prev != goo)
                {
                    Last[__instance] = goo;
                    if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                        GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Old Bird targets slime ({goo.Kind}, stage {goo.SizeStage.Value}) at {dist:0.#} m.");
                }
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Old Bird slime check failed: " + e.Message);
            }
        }
    }
}
