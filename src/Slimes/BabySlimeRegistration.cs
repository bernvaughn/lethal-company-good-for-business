using GoodForBusiness.Logic;
using GoodForBusiness.Egg;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Registers the baby slime as a grabbable item. Like the egg, it clones a vanilla item and its network prefab,
    /// so the game keeps the sounds, the grab collider and the network parenting. Every peer must do this the same way.
    /// </summary>
    public static class BabySlimeRegistration
    {
        public const string PrefabName = "GoodForBusiness_BabySlime";
        internal static readonly string[] DonorNames = { "Easter egg", "Egg", "Toy cube", "Rubber Ducky", "Pill bottle" };
        public static GameObject? Prefab { get; private set; }
        public static Material? DonorMaterial { get; private set; }

        /// <summary>The grab collider size and centre at normal scale. The slime grows by scaling these.</summary>
        internal static readonly Vector3 GrabSize = new Vector3(0.24f, 0.2f, 0.24f);
        internal const float ScanRadius = 0.3f;
        internal static readonly Vector3 GrabCenter = new Vector3(0f, 0.1f, 0f);

        public static void Register()
        {
            if (Prefab != null) return;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;

            var donorPrefab = DonorClone.FindDonor(manager, DonorNames, out var donorItem);
            if (donorPrefab == null || donorItem == null)
            {
                ModLog.Error("No vanilla item found to clone. The baby slime is not registered.");
                return;
            }

            var item = Object.Instantiate(donorItem);
            item.name = "Baby Slime";
            item.itemName = "Baby Slime";
            // Not scrap: it has no value and the Company desk does not take it. Also, the vanilla full
            // crew wipe removes only scrap, so a baby in the ship room survives it (owner ruling
            // 2027-01-01). Do not flip this flag. Tests/WipeKeepsBabiesTests.cs guards it.
            item.isScrap = false;
            item.minValue = 0;
            item.maxValue = 0;
            item.creditsWorth = 0;
            // twoHanded blocks pocketing in vanilla. twoHandedAnimation false keeps the one-hand pose.
            item.twoHanded = true;
            item.twoHandedAnimation = false;
            item.weight = 1.05f;            // about 5 lb
            item.saveItemVariable = true;
            // False: vanilla then does not drop the item from its spawn point with a ray to the floor below.
            // That ray found the hull or the lower deck when the slime started at floor level.
            item.itemSpawnsOnGround = false;
            item.canBeGrabbedBeforeGameStart = true;
            item.allowDroppingAheadOfPlayer = true;
            item.verticalOffset = 0f;
            item.restingRotation = Vector3.zero;
            item.meshVariants = new Mesh[0];
            item.materialVariants = new Material[0];
            Object.DontDestroyOnLoad(item);

            var prefab = LethalLib.Modules.NetworkPrefabs.CloneNetworkPrefab(donorPrefab, PrefabName);
            Convert(prefab, item);
            item.spawnPrefab = prefab;
            if (!manager.NetworkConfig.Prefabs.Contains(prefab))
                manager.AddNetworkPrefab(prefab);
            // Registered as an item, not scrap, so the game saves it with the ship items but never spawns it as loot.
            Items.RegisterItem(item);

            var egg = SlimeEggRegistration.EggPrefab;
            if (egg != null)
            {
                var r = egg.GetComponentInChildren<Renderer>(true);
                if (r != null) DonorMaterial = r.sharedMaterial;
            }
            Prefab = prefab;
            ModLog.Debug($"Registered the baby slime item, cloned from '{donorItem.itemName}'.");
        }

        private static void Convert(GameObject prefab, Item item)
        {
            var old = prefab.GetComponent<GrabbableObject>();
            var baby = prefab.AddComponent<BabySlimeItem>();
            DonorClone.CopyGrabbableFields(old, baby);
            Object.DestroyImmediate(old);
            baby.grabbable = true;
            baby.grabbableToEnemies = false; // BabySlimeItem turns this on while a hoarding bug may take the slime
            baby.itemProperties = item;
            baby.mainObjectRenderer = null; // BabySlime sets it when it builds the body

            // Vanilla re-enables every mesh renderer on grab and drop, so remove the donor look.
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r);
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f);

            // The grab collider: keep the donor collider (layer, tag, trigger mode) and fit it to the slime.
            var col = prefab.GetComponent<Collider>();
            BoxCollider box;
            if (col is BoxCollider b) box = b;
            else
            {
                bool wasTrigger = col != null && col.isTrigger;
                if (col != null) Object.DestroyImmediate(col);
                box = prefab.AddComponent<BoxCollider>();
                box.isTrigger = wasTrigger;
            }
            box.size = GrabSize;
            box.center = GrabCenter;

            // Reuse the donor scan node when there is one.
            var scans = prefab.GetComponentsInChildren<ScanNodeProperties>(true);
            ScanNodeProperties scan;
            if (scans.Length > 0) scan = scans[0];
            else
            {
                var scanGo = new GameObject("ScanNode");
                scanGo.transform.SetParent(prefab.transform, false);
                scanGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                var sc = scanGo.AddComponent<SphereCollider>();
                sc.isTrigger = true;
                sc.radius = 0.2f;
                scan = scanGo.AddComponent<ScanNodeProperties>();
            }
            int scanLayer = LayerMask.NameToLayer("ScanNode");
            if (scanLayer >= 0) scan.gameObject.layer = scanLayer;
            scan.headerText = "Baby Slime";
            scan.subText = "";
            scan.nodeType = 0;
            scan.creatureScanID = -1;
            scan.minRange = 1;
            scan.maxRange = 10;
            scan.scrapValue = 0;
            // The donor scan collider is made for a small egg and is hard to hit. Use one generous sphere.
            foreach (var c in scan.GetComponents<Collider>()) Object.DestroyImmediate(c);
            scan.transform.localPosition = GrabCenter;
            var scanCol = scan.gameObject.AddComponent<SphereCollider>();
            scanCol.isTrigger = true;
            scanCol.radius = ScanRadius;
            scanCol.center = Vector3.zero;

            // Feed trigger: the player looks at the slime, holds scrap and presses the interact key.
            // It encloses the grab collider. BabySlime turns it on only while the local player holds scrap.
            AddFeedTrigger(prefab);

            prefab.AddComponent<SlimeNetworkSync>();
            prefab.AddComponent<SlimeHopper>();
            prefab.AddComponent<SlimeFloat>();
            prefab.AddComponent<BabySlime>();

            var audio = prefab.GetComponent<AudioSource>();
            if (audio == null) audio = prefab.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.minDistance = 2f;
            audio.maxDistance = 20f;
        }

        /// <summary>
        /// Adds the interact trigger on layer InteractableObject. Players use it to feed a slime, or to bite a Medic.
        /// BabySlime turns it on and off. Its box encloses the visible body dome (see FeedBox) and BabySlime scales it with the body.
        /// </summary>
        internal static InteractTrigger AddFeedTrigger(GameObject prefab)
        {
            var feedGo = new GameObject("FeedTrigger");
            feedGo.transform.SetParent(prefab.transform, false);
            feedGo.transform.localPosition = Vector3.zero;
            int interactLayer = LayerMask.NameToLayer("InteractableObject");
            if (interactLayer >= 0) feedGo.layer = interactLayer;
            try { feedGo.tag = "InteractTrigger"; } catch (UnityException) { }
            var feedCol = feedGo.AddComponent<BoxCollider>();
            feedCol.isTrigger = true;
            feedCol.center = new Vector3(FeedBox.Center.x, FeedBox.Center.y, FeedBox.Center.z);
            feedCol.size = new Vector3(FeedBox.Size.x, FeedBox.Size.y, FeedBox.Size.z);
            var trigger = feedGo.AddComponent<InteractTrigger>();
            trigger.hoverTip = "Feed: [E]";
            trigger.disabledHoverTip = "Hold an item to feed";
            trigger.interactable = false;
            trigger.oneHandedItemAllowed = true;
            trigger.twoHandedItemAllowed = true;
            trigger.holdInteraction = false;
            trigger.interactCooldown = true;
            trigger.cooldownTime = 0.5f;
            trigger.onInteract = new InteractEvent();
            return trigger;
        }
    }
}
