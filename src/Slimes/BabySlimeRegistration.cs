using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Registers the baby slime network prefab. Every peer must do this the same way.</summary>
    public static class BabySlimeRegistration
    {
        public const string PrefabName = "GoodForBusiness_BabySlime";
        public static GameObject? Prefab { get; private set; }
        public static Material? DonorMaterial { get; private set; }

        public static void Register()
        {
            if (Prefab != null) return;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;

            var prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(PrefabName);
            var netObj = prefab.GetComponent<NetworkObject>();
            netObj.AutoObjectParentSync = false; // each peer parents to the ship itself
            prefab.AddComponent<SlimeNetworkSync>();
            prefab.AddComponent<BabySlime>();

            // Scan node: a trigger on the ScanNode layer. Triggers never block the door or players.
            var scanGo = new GameObject("ScanNode");
            scanGo.transform.SetParent(prefab.transform, false);
            scanGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            int layer = LayerMask.NameToLayer("ScanNode");
            if (layer >= 0) scanGo.layer = layer;
            var col = scanGo.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.2f;
            var scan = scanGo.AddComponent<ScanNodeProperties>();
            scan.headerText = "Baby Slime";
            scan.subText = "";
            scan.nodeType = 0;
            scan.creatureScanID = -1;
            scan.minRange = 1;
            scan.maxRange = 10;

            // Feed trigger: the player looks at the slime and presses the interact key.
            var feedGo = new GameObject("FeedTrigger");
            feedGo.transform.SetParent(prefab.transform, false);
            feedGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            int interactLayer = LayerMask.NameToLayer("InteractableObject");
            if (interactLayer >= 0) feedGo.layer = interactLayer;
            try { feedGo.tag = "InteractTrigger"; } catch (UnityException) { }
            var feedCol = feedGo.AddComponent<BoxCollider>();
            feedCol.isTrigger = true;
            feedCol.size = new Vector3(0.3f, 0.26f, 0.3f);
            var trigger = feedGo.AddComponent<InteractTrigger>();
            trigger.hoverTip = "Feed: [E]";
            trigger.disabledHoverTip = "Hold scrap to feed";
            trigger.interactable = false;
            trigger.oneHandedItemAllowed = true;
            trigger.twoHandedItemAllowed = true;
            trigger.holdInteraction = false;
            trigger.interactCooldown = true;
            trigger.cooldownTime = 0.5f;
            trigger.onInteract = new InteractEvent();

            var audio = prefab.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 2f;
            audio.maxDistance = 20f;

            if (!manager.NetworkConfig.Prefabs.Contains(prefab))
                manager.AddNetworkPrefab(prefab);

            // Fallback material source if HDRP/Lit is not found at runtime.
            var egg = Egg.SlimeEggRegistration.EggPrefab;
            if (egg != null)
            {
                var r = egg.GetComponentInChildren<Renderer>(true);
                if (r != null) DonorMaterial = r.sharedMaterial;
            }
            Prefab = prefab;
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Registered the baby slime prefab.");
        }
    }
}
