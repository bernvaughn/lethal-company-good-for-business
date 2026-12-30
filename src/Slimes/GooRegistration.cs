using GoodForBusiness.Logic;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Builds the network prefab and the one EnemyType for every grown slime.
    /// It registers the type with LethalLib but adds it to no moon spawn list.
    /// </summary>
    public static class GooRegistration
    {
        public static GameObject? Prefab { get; private set; }
        public static EnemyType? Type { get; private set; }
        internal const float BodyScale = 4f;
        /// <summary>Name of the hit box child. BabySlime resizes it with the body.</summary>
        internal const string HitBoxName = "Collision";

        public static void Register()
        {
            if (Prefab != null) return;
            var manager = NetworkManager.Singleton;
            if (manager == null) return;

            var prefab = LethalLib.Modules.NetworkPrefabs.CreateNetworkPrefab(GooNames.PrefabName);
            var no = prefab.GetComponent<NetworkObject>();
            if (no != null) no.AutoObjectParentSync = false;

            var agent = prefab.AddComponent<NavMeshAgent>();
            agent.radius = 0.45f;
            agent.height = 0.8f;
            agent.speed = 1.5f;
            agent.angularSpeed = 360f;
            agent.acceleration = 8f;
            agent.enabled = false; // the AI turns it on when it stands on a nav mesh

                        prefab.AddComponent<Animator>();
            var sfx = prefab.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.spatialBlend = 1f;
            var voiceGo = new GameObject("Voice");
            voiceGo.transform.SetParent(prefab.transform, false);
            var voice = voiceGo.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            var eye = new GameObject("Eye");
            eye.transform.SetParent(prefab.transform, false);
            eye.transform.localPosition = new Vector3(0f, 0.4f, 0f);

            // Hit box. A trigger on layer Enemies lets a shovel hit it. It blocks no player and no door.
            var colGo = new GameObject(HitBoxName);
            colGo.transform.SetParent(prefab.transform, false);
            int enemies = LayerMask.NameToLayer("Enemies");
            if (enemies >= 0) colGo.layer = enemies;
            // EnemyAICollisionDetect checks this tag before dispatching OnCollideWithEnemy.
            colGo.tag = "Enemy";
            // A kinematic Rigidbody on the hit box lets trigger contacts (a dog bump, a FairAI mine) reach it.
            // It must not sit on the root: raycast hits then report the root, and scan and interact miss the children.
            var body = colGo.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var box = colGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            // BabySlime.ApplyScale resizes this to the dome box times the body scale, so a swing that reaches the body hits.
            var (hx, hy, hz) = Logic.FeedBox.HitBoxSize(1f);
            var (cx, cy, cz) = Logic.FeedBox.HitBoxCenter(1f);
            box.size = new Vector3(hx, hy, hz);
            box.center = new Vector3(cx, cy, cz);
            var detect = colGo.AddComponent<EnemyAICollisionDetect>();

            var scanGo = new GameObject("ScanNode");
            scanGo.transform.SetParent(prefab.transform, false);
            scanGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            int scanLayer = LayerMask.NameToLayer("ScanNode");
            if (scanLayer >= 0) scanGo.layer = scanLayer;
            var sc = scanGo.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.6f;
            var scan = scanGo.AddComponent<ScanNodeProperties>();
            scan.headerText = "Slime";
            scan.subText = "";
            scan.nodeType = 1;
            scan.creatureScanID = -1;
            scan.minRange = 1;
            scan.maxRange = 12;
            // The vanilla scan line-of-sight check can hit ship colliders while landed (seen with a wider, two-storey ship). A slime near the ship must still scan.
            scan.requiresLineOfSight = false;

            // Bite trigger for a Medic. BabySlime turns it on only for a grown Medic and scales it with the body.
            BabySlimeRegistration.AddFeedTrigger(prefab);

            prefab.AddComponent<SlimeNetworkSync>();
            prefab.AddComponent<SlimeHopper>();
            prefab.AddComponent<SlimeFloat>();
            prefab.AddComponent<BabySlime>();
            prefab.AddComponent<CookingPot>();
            prefab.AddComponent<GoodForBusiness.Bees.BeeLoverAbility>();
            prefab.AddComponent<ScentTrailEffect>();
            var ai = prefab.AddComponent<BusinessGooAI>();
            ai.agent = agent;
            ai.eye = eye.transform;
            ai.creatureSFX = sfx;
            ai.creatureVoice = voice;
            ai.creatureAnimator = prefab.GetComponent<Animator>();
            ai.enemyBehaviourStates = new[] { new EnemyBehaviourState { name = "Idle" } };
            detect.mainScript = ai;

            var type = ScriptableObject.CreateInstance<EnemyType>();
            type.name = GooNames.EnemyName;
            type.enemyName = GooNames.EnemyName;
            type.enemyPrefab = prefab;
            type.canDie = true;
            type.canBeStunned = false;
            type.canBeDestroyed = false;
            type.destroyOnDeath = false;
            type.isOutsideEnemy = true;
            type.isDaytimeEnemy = false;
            type.MaxCount = 0;
            type.PowerLevel = 0f;
            type.spawningDisabled = true;
            Object.DontDestroyOnLoad(type);
            ai.enemyType = type;

            if (!manager.NetworkConfig.Prefabs.Contains(prefab))
                manager.AddNetworkPrefab(prefab);
            // Level type None: LethalLib registers the type but adds it to no moon.
            Enemies.RegisterEnemy(type, 0, Levels.LevelTypes.None, Enemies.SpawnType.Outside, null!, null!);

            Prefab = prefab;
            Type = type;
            GrownSlimeStore.Spawner = GooSpawner.Spawn;
            GooSpawner.Hook();
            ModLog.Debug($"Registered the enemy type '{GooNames.EnemyName}'.");
        }
    }
}
