using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. Spawns an item beside a slime and tosses it out with the spit show.</summary>
    internal static class SlimeSpit
    {
        /// <summary>Spawns the item with this scrap value, tells every peer to toss it, and starts the happy show. Returns the landing spot.</summary>
        public static Vector3 Spit(BusinessGooAI goo, Item item, int scrapValue, StartOfRound round, out bool aboard, out float radius, out int index)
        {
            var origin = goo.transform.position;
            aboard = round.shipInnerRoomBounds != null && ShipClearance.InShip(origin);
            var body = origin + Vector3.up * 0.4f;
            radius = BodyRadius(goo);
            var landing = FindSpot(origin, body, radius, aboard, round, out index);
            Transform? parent = aboard ? round.elevatorTransform : RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null;
            var obj = UnityEngine.Object.Instantiate(item.spawnPrefab, body, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), parent);
            var grab = obj.GetComponent<GrabbableObject>();
            grab.isInElevator = aboard;
            grab.isInShipRoom = aboard;
            var no = obj.GetComponent<NetworkObject>();
            no.Spawn();
            grab.SetScrapValue(scrapValue);
            // Start at the top-front of the body, outside the mesh, so the item is seen leaving the slime.
            var toward = landing - origin;
            toward.y = 0f;
            var start = origin + Vector3.up * (0.8f * BodyHeight(goo)) + (toward.sqrMagnitude > 1e-4f ? toward.normalized : Vector3.zero) * (0.3f * radius);
            var startLocal = parent != null ? parent.InverseTransformPoint(start) : start;
            var landingLocal = parent != null ? parent.InverseTransformPoint(landing) : landing;
            if (goo.Sync != null)
            {
                goo.Sync.SpitItemClientRpc(no, startLocal, landingLocal, aboard, scrapValue);
                float show = SpitArc.Duration(Vector3.Distance(start, landing)) + SlimeDance.Seconds;
                goo.BeginSpitShow(show);
                goo.Sync.HoldHappy(show);
            }
            return landing;
        }

        internal static float BodyHeight(BusinessGooAI goo)
        {
            float h = 0f;
            foreach (var rend in goo.GetComponentsInChildren<Renderer>())
            {
                if (rend == null || !rend.enabled) continue;
                h = Mathf.Max(h, rend.bounds.max.y - goo.transform.position.y);
            }
            return h > 0.1f ? h : 0.5f;
        }

        /// <summary>Horizontal radius of the slime's visible body, so the item lands outside it at any size.</summary>
        internal static float BodyRadius(BusinessGooAI goo)
        {
            float r = 0f;
            foreach (var rend in goo.GetComponentsInChildren<Renderer>())
            {
                if (rend == null || !rend.enabled) continue;
                var e = rend.bounds.extents;
                r = Mathf.Max(r, Mathf.Max(e.x, e.z));
            }
            if (r <= 0f)
                r = 0.5f * SizeConfig.StageScale(goo.SizeStage.Value) * (goo.Sync != null ? goo.Sync.PersonalSize : 1f);
            return r;
        }

        /// <summary>Picks the nearest visible floor spot beside the slime. Falls back to the floor under the slime.</summary>
        internal static Vector3 FindSpot(Vector3 origin, Vector3 body, float radius, bool aboard, StartOfRound round, out int index)
        {
            int mask = round.collidersAndRoomMaskAndDefault;
            var cands = DropSpots.Candidates(UnityEngine.Random.Range(0f, 360f), DropSpots.RadiiFor(radius));
            for (int i = 0; i < cands.Count; i++)
            {
                var from = new Vector3(origin.x + cands[i].x, origin.y + 1.2f, origin.z + cands[i].z);
                if (!Physics.Raycast(from, Vector3.down, out var hit, 2.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y <= 0.7f || !DropSpots.IsSameLevel(hit.point.y, origin.y)) continue;
                var spot = hit.point + Vector3.up * 0.05f;
                if (aboard && round.shipInnerRoomBounds != null && !ShipClearance.InShip(spot)) continue;
                if (Physics.Linecast(body, spot + Vector3.up * 0.3f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(spot + Vector3.up * 0.25f, 0.15f, round.collidersAndRoomMask, QueryTriggerInteraction.Ignore)) continue;
                index = i;
                return spot;
            }
            index = -1;
            if (Physics.Raycast(body, Vector3.down, out var under, 2f, mask, QueryTriggerInteraction.Ignore))
                return under.point + Vector3.up * 0.05f;
            return origin + Vector3.up * 0.05f;
        }
    }
}
