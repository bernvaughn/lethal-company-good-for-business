using System;
using GameNetcodeStuff;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Runs on every peer. Carries items and player bodies inside a slime, and puts them down again.
    /// A carried item uses the vanilla "held by an enemy" fields, so the game moves it with the slime.
    /// A carried body uses the same fields as the Bracken: attachedTo, attachedLimb and matchPositionExactly.
    /// </summary>
    internal static class SlimeCarry
    {
        private const string AnchorName = "CarryAnchor";

        /// <summary>The point inside the slime body where a load rides.</summary>
        public static Transform Anchor(Transform slime)
        {
            var t = slime.Find(AnchorName);
            if (t != null) return t;
            var go = new GameObject(AnchorName);
            go.transform.SetParent(slime, false);
            go.transform.localPosition = new Vector3(0f, 0.45f * EquipmentDropHeight(slime), 0f);
            return go.transform;
        }

        private static float EquipmentDropHeight(Transform slime)
        {
            var goo = slime.GetComponent<BusinessGooAI>();
            return goo != null ? EquipmentDrop.BodyHeight(goo) : 1f;
        }

        public static void TakeItem(Transform slime, GrabbableObject item, bool hasPull, Vector3 pullTo)
        {
            if (item == null) return;
            if (hasPull)
            {
                item.transform.position = pullTo;
                item.isInFactory = false;
            }
            item.parentObject = Anchor(slime);
            item.isHeldByEnemy = true;
            item.hasHitGround = false;
            item.EnablePhysics(false);
        }

        /// <summary>Puts an item on the floor at a spot. Aboard, the spot is in the ship frame (local). Else it is a world point.</summary>
        public static void DropItem(GrabbableObject item, Vector3 spot, bool aboard)
        {
            if (item == null) return;
            var round = StartOfRound.Instance;
            Transform? parent = aboard
                ? (round != null ? round.elevatorTransform : null)
                : (RoundManager.Instance != null ? RoundManager.Instance.spawnedScrapContainer : null);
            item.parentObject = null;
            item.isHeldByEnemy = false;
            if (parent != null) item.transform.SetParent(parent, true);
            var local = aboard && parent != null ? spot : (parent != null ? parent.InverseTransformPoint(spot) : spot);
            float offset = item.itemProperties != null ? item.itemProperties.verticalOffset : 0f;
            var target = local + Vector3.up * offset;
            item.transform.localPosition = target;
            item.EnablePhysics(true);
            item.fallTime = 0f;
            item.startFallingPosition = target;
            item.targetFloorPosition = target;
            item.hasHitGround = false;
            item.reachedFloorTarget = false;
            MarkInShip(item, aboard);
        }

        private static void MarkInShip(GrabbableObject item, bool aboard)
        {
            try
            {
                var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (local != null) local.SetItemInElevator(aboard, aboard, item);
                else { item.isInElevator = aboard; item.isInShipRoom = aboard; }
            }
            catch (Exception e)
            {
                item.isInElevator = aboard;
                item.isInShipRoom = aboard;
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] SetItemInElevator failed: {e.Message}");
            }
        }

        public static DeadBodyInfo? BodyOf(int playerId)
        {
            var round = StartOfRound.Instance;
            if (round == null || playerId < 0 || playerId >= round.allPlayerScripts.Length) return null;
            var p = round.allPlayerScripts[playerId];
            return p != null ? p.deadBody : null;
        }

        public static void TakeBody(Transform slime, int playerId, bool hasPull, Vector3 pullTo)
        {
            var body = BodyOf(playerId);
            if (body == null) return;
            if (hasPull) body.SetRagdollPositionSafely(pullTo);
            body.attachedTo = Anchor(slime);
            int limb = body.bodyParts != null && body.bodyParts.Length > 0 ? Mathf.Min(5, body.bodyParts.Length - 1) : -1;
            body.attachedLimb = limb >= 0 ? body.bodyParts![limb] : null;
            body.matchPositionExactly = true;
            if (body.grabBodyObject is RagdollGrabbableObject rg) rg.heldByEnemy = true;
        }

        public static void DropBody(int playerId, Vector3 spot, bool aboard)
        {
            var body = BodyOf(playerId);
            if (body == null) return;
            var round = StartOfRound.Instance;
            var world = aboard && round != null && round.elevatorTransform != null ? round.elevatorTransform.TransformPoint(spot) : spot;
            body.attachedTo = null;
            body.attachedLimb = null;
            body.matchPositionExactly = false;
            if (body.grabBodyObject is RagdollGrabbableObject rg2) rg2.heldByEnemy = false;
            body.SetRagdollPositionSafely(world);
            body.isInShip = aboard;
            if (body.grabBodyObject != null) MarkInShip(body.grabBodyObject, aboard);
        }
    }
}
