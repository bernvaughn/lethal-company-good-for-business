using GoodForBusiness.Core;
using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    internal static class NestBabyHost
    {
        internal static readonly NestRollBook Book = new NestRollBook();

        internal static void TryRoll(HoarderBugAI bug)
        {
            ulong id = bug.NetworkObjectId;
            var nest = bug.nestPosition;
            var centre = (nest.x, nest.y, nest.z);
            if (!Book.TryClaim(id, centre, out bool taken)) return;

            int chance = 0;
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                chance = cfg.HoardingBugNestChance.Value;
                bool roll = !taken && chance > 0;
                var (kind, result) = NestBaby.Decide(chance, taken, roll ? Random.Range(0, 100) : 0,
                    cfg.EggKindTable(), roll ? Random.Range(0, 1000000) : 0);
                if (kind == SlimeType.None)
                {
                    ModLog.Debug(NestBaby.LogLine(id, centre, chance, result, kind, null));
                    return;
                }

                var round = StartOfRound.Instance;
                var prefab = BabySlimeRegistration.Prefab;
                if (round == null || prefab == null)
                {
                    ModLog.Debug(NestBaby.LogLine(id, centre, chance, "round or prefab unavailable", kind, null));
                    return;
                }
                var spot = NestBaby.FirstClear(centre, (x, z) => Probe(nest, x, z, round.collidersAndRoomMaskAndDefault));
                if (spot is { } p)
                {
                    EggHatcher.SpawnBaby(round, prefab, kind, new Vector3(p.x, p.y, p.z), false, out var sync);
                    sync.GetComponent<BabySlimeItem>().MarkNestHoardClientRpc(nest);
                }
                else result = "no clear spot";
                ModLog.Debug(NestBaby.LogLine(id, centre, chance, result, kind, spot));
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery(NestBaby.LogLine(id, centre, chance, e.Message, SlimeType.None, null));
            }
        }

        private static (float x, float y, float z)? Probe(Vector3 nest, float x, float z, int mask)
        {
            var candidate = new Vector3(x, nest.y, z);
            if (!NavMesh.SamplePosition(candidate, out var walk, 0.6f, NavMesh.AllAreas)) return null;
            if (Mathf.Abs(walk.position.y - nest.y) > 1f) return null;
            if (!Physics.Raycast(walk.position + Vector3.up * 0.5f, Vector3.down, out var floor,
                1f, mask, QueryTriggerInteraction.Ignore) || floor.normal.y <= 0.7f) return null;
            var point = floor.point;
            var up = Vector3.up * 0.5f;
            if (Physics.Linecast(nest + up, point + up, mask, QueryTriggerInteraction.Ignore)) return null;
            if (Physics.CheckSphere(point + Vector3.up * 0.25f, 0.15f, mask, QueryTriggerInteraction.Ignore)) return null;
            return (point.x, point.y, point.z);
        }
    }
}
