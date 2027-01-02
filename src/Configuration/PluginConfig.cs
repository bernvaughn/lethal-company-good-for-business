using System.Collections.Generic;
using BepInEx.Configuration;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Configuration
{
    public class PluginConfig
    {
        // General
        public ConfigEntry<bool> EnableMod { get; }
        public ConfigEntry<bool> DebugLogging { get; }
        public ConfigEntry<bool> ShowFirstTimeTips { get; }
        public ConfigEntry<bool> ConvertUnavailableKinds { get; }
        public ConfigEntry<bool> WaitForFirstLanding { get; }

        // Slime egg
        public ConfigEntry<int> EggRarity { get; }
        public ConfigEntry<string> EggRarityOverrides { get; }
        public ConfigEntry<int> EggValue { get; }
        public ConfigEntry<int> EggStorePrice { get; }
        public ConfigEntry<bool> EggSoldInStore { get; }
        public ConfigEntry<bool> AnnounceNewKind { get; }
        public ConfigEntry<int> HatchMinDays { get; }
        public ConfigEntry<int> HatchMaxDays { get; }

        // Equipment slime
        public ConfigEntry<int> EquipmentSlimeWeight { get; }
        public ConfigEntry<string> EquipmentSlimeGrowthCost { get; }
        public ConfigEntry<string> EquipmentSlimeStageGrowthCosts { get; }
        public ConfigEntry<string> AllowedItems { get; }
        public ConfigEntry<string> BlockedItems { get; }
        public ConfigEntry<SelectionMode> SelectionMode { get; }
        public ConfigEntry<float> PriceWeightFactor { get; }
        public ConfigEntry<string> PriceWeightFactorPerSizeStage { get; }
        public ConfigEntry<string> SlimedBeehiveValuePerSizeStage { get; }
        public ConfigEntry<string> LanternLightMultiplierPerSizeStage { get; }
        public ConfigEntry<string> ScoutSpeedMultiplierPerSizeStage { get; }

        // Bee lover slime
        public ConfigEntry<int> BeeLoverSlimeWeight { get; }
        public ConfigEntry<string> BeeLoverSlimeGrowthCost { get; }
        public ConfigEntry<string> BeeLoverSlimeStageGrowthCosts { get; }
        public ConfigEntry<int> SlimedBeehiveValue { get; }
        public ConfigEntry<float> BeeLoverTripSeconds { get; }
        public ConfigEntry<bool> BeeLoverShowTripTips { get; }

        // Medic slime
        public ConfigEntry<int> MedicSlimeWeight { get; }
        public ConfigEntry<string> MedicSlimeGrowthCost { get; }
        public ConfigEntry<string> MedicSlimeStageGrowthCosts { get; }
        public ConfigEntry<bool> GoesToHurtPlayers { get; }
        public ConfigEntry<bool> ComesInsideForHurtPlayers { get; }
        public ConfigEntry<int> HurtPlayerHealth { get; }
        public ConfigEntry<float> HurtPlayerRangeMeters { get; }
        public ConfigEntry<float> HurtPlayerRangeMetersTooBig { get; }
        public ConfigEntry<float> StayBesideSeconds { get; }
        public ConfigEntry<int> MedicBiteHeal { get; }
        public ConfigEntry<int> MedicBiteSteps { get; }
        public ConfigEntry<bool> SlimesEatGiantMedic { get; }
        public ConfigEntry<int> MedicSlimeBiteHeal { get; }
        public ConfigEntry<float> SlimeBiteGapSeconds { get; }
        public ConfigEntry<float> SlimeBiteOrbitMeters { get; }
        public ConfigEntry<float> GrownSlimeRegrowPerDay { get; }

        // Lantern slime
        public ConfigEntry<int> LanternSlimeWeight { get; }
        public ConfigEntry<string> LanternSlimeGrowthCost { get; }
        public ConfigEntry<string> LanternSlimeStageGrowthCosts { get; }
        public ConfigEntry<bool> LanternGoesInside { get; }
        public ConfigEntry<float> LanternBabyLightIntensity { get; }
        public ConfigEntry<float> LanternGrownLightIntensity { get; }
        public ConfigEntry<float> LanternBabyLightRange { get; }
        public ConfigEntry<float> LanternGrownLightRange { get; }
        public ConfigEntry<float> LanternShipLightFactor { get; }
        public ConfigEntry<float> LanternDaylightFactor { get; }
        public ConfigEntry<float> LanternGlowStrength { get; }
        public ConfigEntry<bool> GiantBeacon { get; }
        public ConfigEntry<bool> GiantSearchlight { get; }
        public ConfigEntry<bool> GiantDoorGlow { get; }
        public ConfigEntry<float> SearchlightMeters { get; }
        public ConfigEntry<string> SearchlightIgnore { get; }
        public ConfigEntry<float> SearchlightBrightness { get; }

        // Scout slime
        public ConfigEntry<int> ScoutSlimeWeight { get; }
        public ConfigEntry<string> ScoutSlimeGrowthCost { get; }
        public ConfigEntry<string> ScoutSlimeStageGrowthCosts { get; }
        public ConfigEntry<bool> ScoutGoesInside { get; }
        public ConfigEntry<bool> ScoutUnlocksDoors { get; }
        public ConfigEntry<bool> ScoutCollectsKeys { get; }
        public ConfigEntry<float> ScoutWaitSeconds { get; }
        public ConfigEntry<float> ScoutHopPauseSeconds { get; }
        public ConfigEntry<float> ScoutScanRange { get; }
        public ConfigEntry<bool> ScoutChirpOnShip { get; }
        public ConfigEntry<float> TrailMoteSeconds { get; }
        public ConfigEntry<float> TrailSpacingMeters { get; }

        // Scavenger slime (needs Sell Bodies)
        public ConfigEntry<int> ScavengerSlimeWeight { get; }
        public ConfigEntry<string> ScavengerSlimeGrowthCost { get; }
        public ConfigEntry<string> ScavengerSlimeStageGrowthCosts { get; }
        public ConfigEntry<float> ScavengerHaulRangeMeters { get; }
        public ConfigEntry<float> ScavengerHaulRangeMetersTooBig { get; }
        public ConfigEntry<float> ScavengerReachSeconds { get; }
        public ConfigEntry<bool> ScavengerEntersFacility { get; }
        public ConfigEntry<float> ScavengerFacilityHaulMeters { get; }

        // Casino slime (needs Lethal Casino)
        public ConfigEntry<int> CasinoSlimeWeight { get; }
        public ConfigEntry<string> CasinoSlimeGrowthCost { get; }
        public ConfigEntry<string> CasinoSlimeStageGrowthCosts { get; }
        public ConfigEntry<string> CasinoWorthlessFeedRangePerSizeStage { get; }
        public ConfigEntry<string> CasinoChipValueRangePerSizeStage { get; }
        public ConfigEntry<bool> LuckyFeedPaysChips { get; }
        public ConfigEntry<bool> CasinoEatsKeys { get; }
        public ConfigEntry<bool> CasinoVisitCasino { get; }
        public ConfigEntry<bool> CasinoReactToGames { get; }
        public ConfigEntry<float> CasinoWatchMeters { get; }
        public ConfigEntry<float> CasinoWatchDistance { get; }
        public ConfigEntry<bool> CasinoLuckyCharm { get; }
        public ConfigEntry<float> CasinoLuckyCharmStrength { get; }


        // Rescue slime (needs Hung to Dry)
        public ConfigEntry<int> RescueSlimeWeight { get; }
        public ConfigEntry<string> RescueSlimeGrowthCost { get; }
        public ConfigEntry<string> RescueSlimeStageGrowthCosts { get; }
        public ConfigEntry<bool> RescueGoesInside { get; }
        public ConfigEntry<bool> RescueComesInsideForSnareFlea { get; }
        public ConfigEntry<float> RescueRangeMeters { get; }
        public ConfigEntry<float> RescueRangeMetersTooBig { get; }
        public ConfigEntry<float> RescueSeconds { get; }
        public ConfigEntry<float> RescueEatRangeMeters { get; }
        public ConfigEntry<float> RescueDigestSeconds { get; }
        public ConfigEntry<string> SilkBundleValueRange { get; }
        public ConfigEntry<string> RescueEatsMonsters { get; }

        // Porter slime
        public ConfigEntry<int> PorterSlimeWeight { get; }
        public ConfigEntry<string> PorterSlimeGrowthCost { get; }
        public ConfigEntry<string> PorterSlimeStageGrowthCosts { get; }
        public ConfigEntry<float> PorterPickupMeters { get; }
        public ConfigEntry<string> PorterCarryCountPerSizeStage { get; }
        public ConfigEntry<bool> GiantsOpenDropship { get; }
        public ConfigEntry<float> DropshipOpenDelaySeconds { get; }
        public ConfigEntry<bool> GiantPorterLeap { get; }
        public ConfigEntry<float> PlayerDropWaitSeconds { get; }
        public ConfigEntry<float> PlayerDropClearMeters { get; }

        // Forager slime
        public ConfigEntry<int> ForagerSlimeWeight { get; }
        public ConfigEntry<string> ForagerSlimeGrowthCost { get; }
        public ConfigEntry<string> ForagerSlimeStageGrowthCosts { get; }
        public ConfigEntry<float> ForageRangeMeters { get; }
        public ConfigEntry<float> ForageRangeMetersTooBig { get; }
        public ConfigEntry<string> ForagerCarryCountPerSizeStage { get; }
        public ConfigEntry<string> NeverTakes { get; }
        public ConfigEntry<bool> IgnoreZeroValueItems { get; }

        // Distraction slime
        public ConfigEntry<int> DistractionSlimeWeight { get; }
        public ConfigEntry<string> DistractionSlimeGrowthCost { get; }
        public ConfigEntry<string> DistractionSlimeStageGrowthCosts { get; }
        public ConfigEntry<float> DistractionJumpReachMeters { get; }
        public ConfigEntry<float> DistractionJumpReachMetersTooBig { get; }
        public ConfigEntry<float> DistractionNoticeMeters { get; }
        public ConfigEntry<string> DistractionNeverDistracts { get; }
        public ConfigEntry<bool> DisablesTurrets { get; }
        public ConfigEntry<float> TurretDisableRangeTooBig { get; }
        public ConfigEntry<float> TurretDisableRange { get; }
        public ConfigEntry<float> TurretReenableSeconds { get; }
        public ConfigEntry<bool> DanceWhileDistracting { get; }
        public ConfigEntry<bool> ShowBeam { get; }
        public ConfigEntry<float> SirenVolume { get; }
        public ConfigEntry<float> NapSoundVolume { get; }

        // Cooking slime
        public ConfigEntry<int> CookingSlimeWeight { get; }
        public ConfigEntry<string> CookingSlimeGrowthCost { get; }
        public ConfigEntry<string> CookingSlimeStageGrowthCosts { get; }
        public ConfigEntry<string> CookingForageCountPerSizeStage { get; }

        private const string PerKindCostText = "Total scrap value to feed before this kind grows. Empty uses [Grown Slime] GrowthCost. A whole number above 0 here wins for this kind only. A change applies to slimes that are already fed.";
        private const string PerKindStagesText = "Comma-separated extra scrap value per size stage above the first grown size, for this kind only. Empty uses [Grown Slime] StageGrowthCosts. A list here wins for this kind only. It needs the same number of entries as [Grown Slime] StageGrowthCosts, each a whole number above 0.";

        private Dictionary<Core.SlimeType, (ConfigEntry<string> Cost, ConfigEntry<string> Stages)>? _kindCosts;
        private readonly HashSet<string> _warnedCosts = new HashSet<string>();

        private Dictionary<Core.SlimeType, (ConfigEntry<string> Cost, ConfigEntry<string> Stages)> KindCosts()
            => _kindCosts ??= new Dictionary<Core.SlimeType, (ConfigEntry<string>, ConfigEntry<string>)>
            {
                [Core.SlimeType.Equipment] = (EquipmentSlimeGrowthCost, EquipmentSlimeStageGrowthCosts),
                [Core.SlimeType.BeeLover] = (BeeLoverSlimeGrowthCost, BeeLoverSlimeStageGrowthCosts),
                [Core.SlimeType.Medic] = (MedicSlimeGrowthCost, MedicSlimeStageGrowthCosts),
                [Core.SlimeType.Lantern] = (LanternSlimeGrowthCost, LanternSlimeStageGrowthCosts),
                [Core.SlimeType.Scout] = (ScoutSlimeGrowthCost, ScoutSlimeStageGrowthCosts),
                [Core.SlimeType.Scavenger] = (ScavengerSlimeGrowthCost, ScavengerSlimeStageGrowthCosts),
                [Core.SlimeType.Casino] = (CasinoSlimeGrowthCost, CasinoSlimeStageGrowthCosts),
                [Core.SlimeType.Rescue] = (RescueSlimeGrowthCost, RescueSlimeStageGrowthCosts),
                [Core.SlimeType.Porter] = (PorterSlimeGrowthCost, PorterSlimeStageGrowthCosts),
                [Core.SlimeType.Forager] = (ForagerSlimeGrowthCost, ForagerSlimeStageGrowthCosts),
                [Core.SlimeType.Distraction] = (DistractionSlimeGrowthCost, DistractionSlimeStageGrowthCosts),
                [Core.SlimeType.Cooking] = (CookingSlimeGrowthCost, CookingSlimeStageGrowthCosts),
            };

        /// <summary>The per-kind stage cost text, or empty.</summary>
        public string KindStageCostText(Core.SlimeType kind) => KindCosts().TryGetValue(kind, out var e) ? SessionSettings.Get(e.Stages) : "";

        /// <summary>First growth step for a slime kind: its own setting, else [Grown Slime] GrowthCost.</summary>
        public int GrowthCostFor(Core.SlimeType kind)
        {
            int all = AllSlimesGrowthCost.Value;
            if (!KindCosts().TryGetValue(kind, out var e)) return all;
            int v = GrowthCostRules.ResolveFirst(e.Cost.Value, all, out _);
            return v;
        }

        /// <summary>Extra cost per stage for a slime kind: its own list, else [Grown Slime] StageGrowthCosts.</summary>
        public int[] StageCostsFor(Core.SlimeType kind)
        {
            var all = SizeStages.ParseCosts(SessionSettings.Get(StageGrowthCosts));
            if (!KindCosts().TryGetValue(kind, out var e)) return all;
            return GrowthCostRules.ResolveStages(SessionSettings.Get(e.Stages), all, out _);
        }

        /// <summary>Checks every per-kind cost entry. Warns once per bad text.</summary>
        private void CheckKindCosts()
        {
            int all = AllSlimesGrowthCost.Value;
            var allStages = SizeStages.ParseCosts(StageGrowthCosts.Value);
            foreach (var pair in KindCosts())
            {
                GrowthCostRules.ResolveFirst(pair.Value.Cost.Value, all, out var badCost);
                WarnCost(pair.Value.Cost, badCost, all.ToString(), "Expected a whole number above 0");
                GrowthCostRules.ResolveStages(pair.Value.Stages.Value, allStages, out var badStages);
                WarnCost(pair.Value.Stages, badStages, string.Join(",", allStages), "Expected " + allStages.Length + " whole numbers above 0, comma-separated");
            }
        }

        private void WarnCost(ConfigEntry<string> entry, bool bad, string fallback, string reason)
        {
            string id = entry.Definition.Section + "|" + entry.Definition.Key;
            string mark = id + "|" + entry.Value;
            if (!bad) { _warnedCosts.RemoveWhere(x => x.StartsWith(id + "|")); return; }
            if (!_warnedCosts.Add(mark)) return;
            ModLog.Warn(GrowthCostRules.WarningText(entry.Definition.Section, entry.Definition.Key, fallback, reason));
        }

        // Grown slime
        public ConfigEntry<string> GrownSlimeHealthPerSizeStage { get; }
        public ConfigEntry<int> AllSlimesGrowthCost { get; }
        public ConfigEntry<string> StageGrowthCosts { get; }
        public ConfigEntry<int> HoardingBugNestChance { get; }
        public ConfigEntry<float> BabySize { get; }
        public ConfigEntry<string> SizePerSizeStage { get; }
        public ConfigEntry<int> DoorLimitStage { get; }

        // Feeding
        public ConfigEntry<bool> AllowSlimedBeehive { get; }
        public ConfigEntry<string> NeverEatNames { get; }
        public ConfigEntry<int> TulipSnakeFoodMin { get; }
        public ConfigEntry<int> TulipSnakeFoodMax { get; }
        public ConfigEntry<int> SnareFleaFoodMin { get; }
        public ConfigEntry<int> SnareFleaFoodMax { get; }
        public ConfigEntry<float> SnareFleaAutoRescueSeconds { get; }
        public ConfigEntry<float> SnareFleaReachMeters { get; }
        public ConfigEntry<float> SnareFleaComeMeters { get; }
        public ConfigEntry<bool> EatsBabyManeater { get; }
        public ConfigEntry<int> BabyManeaterFood { get; }

        // Food
        public ConfigEntry<int> FoodMultiplier { get; }
        public ConfigEntry<string> FoodNames { get; }
        public ConfigEntry<string> FoodTagsDawnLib { get; }
        public ConfigEntry<string> FoodTagsLethalLevelLoader { get; }
        public ConfigEntry<string> NotFoodNames { get; }

        // Visuals
        public ConfigEntry<bool> ClassicLooks { get; }
        public ConfigEntry<EyeStyle> EyeStyle { get; }
        public ConfigEntry<float> EyeBrightness { get; }
        public ConfigEntry<float> EyeDepth { get; }
        public ConfigEntry<bool> SlimeSquish { get; }
        public ConfigEntry<float> SqueezeMinDrawnWidth { get; }
        public ConfigEntry<float> SqueezeMaxDrawnHeight { get; }
        public ConfigEntry<bool> TooBigEjection { get; }
        public ConfigEntry<bool> DeathBurst { get; }
        public ConfigEntry<bool> EatingAnimation { get; }
        public ConfigEntry<bool> ScoutMoteCloud { get; }
        public ConfigEntry<float> RefuseSoundVolume { get; }
        public ConfigEntry<float> HurtSoundVolume { get; }
        public ConfigEntry<bool> BounceOnSlimes { get; }
        public ConfigEntry<float> BounceFactor { get; }
        public ConfigEntry<float> BounceMinSpeed { get; }
        public ConfigEntry<float> BounceMaxSpeed { get; }
        public ConfigEntry<float> JumpBoost { get; }
        public ConfigEntry<float> BounceSoundVolume { get; }
        public ConfigEntry<bool> DanceWithEmotes { get; }
        public ConfigEntry<int> SizeVariation { get; }

        // Behaviour
        public ConfigEntry<bool> SlimesHop { get; }
        public ConfigEntry<float> IdleMinSeconds { get; }
        public ConfigEntry<float> IdleMaxSeconds { get; }
        public ConfigEntry<int> HopsMin { get; }
        public ConfigEntry<int> HopsMax { get; }
        public ConfigEntry<float> HopLengthMultiplier { get; }
        public ConfigEntry<float> SqueezeMinOpening { get; }
        public ConfigEntry<float> TravelPauseMultiplier { get; }

        // Super Jump
        public ConfigEntry<bool> SuperJumpEnabled { get; }
        public ConfigEntry<float> SuperJumpMinMeters { get; }
        public ConfigEntry<float> SuperJumpMaxMeters { get; }
        public ConfigEntry<float> SuperJumpMaxMetersTooBig { get; }
        public ConfigEntry<float> SuperJumpBridgeMaxMeters { get; }
        public ConfigEntry<float> SuperJumpCooldownSeconds { get; }
        public ConfigEntry<float> SuperJumpWindUpSeconds { get; }
        public ConfigEntry<float> SuperJumpMaxWindUpSeconds { get; }
        public ConfigEntry<float> SuperJumpFullChargeMeters { get; }
        public ConfigEntry<float> SuperJumpSoundVolume { get; }

        // Danger
        public ConfigEntry<string> CreaturesNotHostileToPlayers { get; }
        public ConfigEntry<bool> HoardingBugsStealBabies { get; }
        public ConfigEntry<int> MonsterHitDamage { get; }
        public ConfigEntry<int> FightBackMinStage { get; }
        public ConfigEntry<int> ExplosionDamage { get; }
        public ConfigEntry<int> FightBackDamage { get; }
        public ConfigEntry<string> FightBackKinds { get; }
        public ConfigEntry<float> DeadSlimeValueShare { get; }

        // Wander
        public ConfigEntry<bool> SlimesWander { get; }
        public ConfigEntry<string> WanderRangePerSizeStage { get; }
        public ConfigEntry<float> CompanyMoonRangeMultiplier { get; }
        public ConfigEntry<bool> LaunchOnLanding { get; }
        public ConfigEntry<float> LaunchStaggerSeconds { get; }
        public ConfigEntry<bool> JumpBetweenFloors { get; }
        public ConfigEntry<float> FloorJumpAfterSeconds { get; }
        public ConfigEntry<float> LadderJumpReachMeters { get; }
        public ConfigEntry<float> LadderJumpMaxRiseMeters { get; }
        public ConfigEntry<float> LastResortAfterSeconds { get; }
        public ConfigEntry<string> HeadHomeTime { get; }
        public ConfigEntry<float> TooBigLandingMeters { get; }
        public ConfigEntry<float> TooBigLaunchMaxMeters { get; }
        public ConfigEntry<int> WalkMapMaxNodes { get; }
        public ConfigEntry<float> WalkMapMaxMeters { get; }
        public ConfigEntry<float> WalkMapSliceMs { get; }
        public ConfigEntry<float> WalkMapWaitSeconds { get; }
        public ConfigEntry<float> BuildingClearanceMeters { get; }
        public ConfigEntry<bool> TooBigFloatInOrbit { get; }
        public ConfigEntry<float> OrbitHeightSpreadMeters { get; }
        public ConfigEntry<float> OrbitMinMeters { get; }
        public ConfigEntry<float> OrbitMaxMeters { get; }
        public ConfigEntry<bool> OrbitTumble { get; }
        public ConfigEntry<float> OrbitTumbleSpeed { get; }
        public ConfigEntry<bool> TooBigChain { get; }
        public ConfigEntry<int> ChainMaxPerStrand { get; }
        public ConfigEntry<float> ChainMaxDepthMeters { get; }
        public ConfigEntry<float> LaunchMinMeters { get; }
        public ConfigEntry<float> LaunchMaxMeters { get; }
        public ConfigEntry<float> TooBigNearShipMinMeters { get; }
        public ConfigEntry<float> TooBigNearShipMaxMeters { get; }
        public ConfigEntry<string> TooBigRoamMetersPerSizeStage { get; }
        public ConfigEntry<string> TurnBackDistancePerSizeStage { get; }
        public ConfigEntry<float> KeepClearMeters { get; }
        public ConfigEntry<float> FleeMeters { get; }
        public ConfigEntry<string> MonstersToAlwaysKeepClearOf { get; }
        public ConfigEntry<float> AlwaysKeepClearMeters { get; }
        public ConfigEntry<float> RetryAfterSeconds { get; }
        public ConfigEntry<int> RetryMax { get; }
        public ConfigEntry<bool> BraveOnJobs { get; }

        // Testing
        public ConfigEntry<bool> EnableTestHotkeys { get; }
        public ConfigEntry<UnityEngine.InputSystem.Key> HatchEggsKey { get; }
        public ConfigEntry<UnityEngine.InputSystem.Key> GrowSlimesKey { get; }
        public ConfigEntry<UnityEngine.InputSystem.Key> SpawnBabyKey { get; }
        public ConfigEntry<UnityEngine.InputSystem.Key> ShowShipExitKey { get; }
        public ConfigEntry<UnityEngine.InputSystem.Key> SpawnAllKindsKey { get; }

        /// <summary>One on/off entry per kind, under [Slime Kinds]. Built from SlimeKindTable.</summary>
        public Dictionary<SlimeType, ConfigEntry<bool>> KindEnabled { get; } = new Dictionary<SlimeType, ConfigEntry<bool>>();

        private readonly Dictionary<string, bool> _modLoaded = new Dictionary<string, bool>();

        /// <summary>True when a BepInEx plugin with this GUID is loaded. Cached after the first true answer.</summary>
        public bool ModLoaded(string guid)
        {
            if (_modLoaded.TryGetValue(guid, out var known) && known) return true;
            bool now = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(guid);
            _modLoaded[guid] = now;
            return now;
        }

        public KindState KindStateOf(SlimeKindDef def)
            => SlimeKindTable.State(def, KindEnabled[def.Kind].Value, ModLoaded);

        /// <summary>True when eggs and the test hotkey may make this kind. Existing slimes ignore this.</summary>
        public bool IsKindOn(SlimeType kind)
        {
            foreach (var def in SlimeKindTable.All)
                if (def.Kind == kind) return KindStateOf(def) == KindState.On;
            return false;
        }

        public string KindStatusLine()
        {
            var rows = new List<(SlimeKindDef, KindState)>();
            foreach (var def in SlimeKindTable.All) rows.Add((def, KindStateOf(def)));
            return SlimeKindTable.StatusLine(rows);
        }

        /// <summary>The hatch day range the host rolls from. A bad value logs one warning that names the setting.</summary>
        public (int Min, int Max) EggHatchRange()
        {
            var range = EggTimer.Range(HatchMinDays.Value, HatchMaxDays.Value, out var warning);
            if (warning != null) ModLog.WarnOnce("EggHatchRange:" + warning, warning);
            return range;
        }

        /// <summary>The kinds an egg can hatch into. The one place to add a new kind.</summary>
        public IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> EggKindTable() => new[]
        {
            (SlimeType.Equipment, IsKindOn(SlimeType.Equipment), EquipmentSlimeWeight.Value),
            (SlimeType.BeeLover, IsKindOn(SlimeType.BeeLover), BeeLoverSlimeWeight.Value),
            (SlimeType.Medic, IsKindOn(SlimeType.Medic), MedicSlimeWeight.Value),
            (SlimeType.Lantern, IsKindOn(SlimeType.Lantern), LanternSlimeWeight.Value),
            (SlimeType.Scout, IsKindOn(SlimeType.Scout), ScoutSlimeWeight.Value),
            (SlimeType.Casino, IsKindOn(SlimeType.Casino), CasinoSlimeWeight.Value),
            (SlimeType.Scavenger, IsKindOn(SlimeType.Scavenger), ScavengerSlimeWeight.Value),
            (SlimeType.Rescue, IsKindOn(SlimeType.Rescue), RescueSlimeWeight.Value),
            (SlimeType.Porter, IsKindOn(SlimeType.Porter), PorterSlimeWeight.Value),
            (SlimeType.Distraction, IsKindOn(SlimeType.Distraction), DistractionSlimeWeight.Value),
            (SlimeType.Forager, IsKindOn(SlimeType.Forager), ForagerSlimeWeight.Value),
            (SlimeType.Cooking, IsKindOn(SlimeType.Cooking), CookingSlimeWeight.Value),
        };

        // LethalConfig has no host-only or restart mark, so every description starts with a scope tag.
        private static ConfigEntry<T> Bind<T>(ConfigFile config, string section, string key, T defaultValue, string description) =>
            config.Bind(section, key, defaultValue, ConfigScope.Tag(section, key) + description);

        private static ConfigEntry<T> Bind<T>(ConfigFile config, string section, string key, T defaultValue, ConfigDescription description) =>
            config.Bind(section, key, defaultValue, new ConfigDescription(
                ConfigScope.Tag(section, key) + description.Description, description.AcceptableValues, description.Tags));

        private void BindKinds(ConfigFile config)
        {
            foreach (var def in SlimeKindTable.All)
            {
                var text = $"Lets eggs and the test hotkey make {def.Name} slimes. The host decides. Slimes of this kind that already exist stay and keep working. An unhatched egg of this kind picks another kind when it hatches."
                    + (def.RequiredModGuid != null ? $" Needs the mod {def.RequiredModName}. Without it this kind is off." : "");
                KindEnabled[def.Kind] = Bind(config, SlimeKindTable.Section, def.ConfigKey, true, text);
            }
        }

        public PluginConfig(ConfigFile config)
        {
            // General
            EnableMod = Bind(config, "General", "EnableMod", true, "Enable the GoodForBusiness mod. Every player must use the same value: with it off, the mod adds no network prefabs, so that player cannot join a host that has it on.");
            DebugLogging = Bind(config, "General", "DebugLogging", true, "Writes detailed lines to the BepInEx log. On by default during the 0.x play test releases so problem reports are useful; set false for a slightly smaller log and a little less work per frame.");
            ShowFirstTimeTips = Bind(config, "General", "ShowFirstTimeTips", true, "Shows one short HUD tip the first time you pick up a slime egg, see a hatch, feed a baby, feed a grown Casino Slime a worthless item, see a grown slime and see a too-big slime. Each tip shows once per save. Your own setting decides for you.");
            ConvertUnavailableKinds = Bind(config, "General", "ConvertUnavailableKinds", true,
                "When a save loads, a slime or egg whose kind is turned off or whose required mod is missing becomes a random available kind. False keeps the old behavior: the slime keeps its kind.");
            WaitForFirstLanding = Bind(config, "General", "WaitForFirstLanding", true,
                "Host only. Until the ship lands for the first time in a session, slimes do not eat, grow or hatch. This keeps slime state still while players join. False lets slimes eat in orbit from the start.");

            // Slime kinds
            BindKinds(config);

            // Slime egg
            EggRarity = Bind(config, "Slime Egg", "Rarity", 25,
                new ConfigDescription("How often the egg spawns as scrap, on every moon. Higher is more often. 0 turns it off.",
                    new AcceptableValueRange<int>(ConfigRules.RarityMin, int.MaxValue)));
            EggRarityOverrides = Bind(config, "Slime Egg", "RarityOverrides", "",
                "Per-moon rarity that replaces Rarity. Comma-separated Moon:Rarity entries, for example Titan:40,Rend:0,Vertigo:25. Modded moon names work too.");
            EggValue = Bind(config, "Slime Egg", "Value", 5,
                new ConfigDescription("Scrap value of the egg. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.EggValueMin, int.MaxValue)));
            EggStorePrice = Bind(config, "Slime Egg", "StorePrice", ConfigRules.StorePriceDefault,
                new ConfigDescription("Price of the egg in the Company store, in credits. Must match on all players.",
                    new AcceptableValueRange<int>(ConfigRules.StorePriceMin, ConfigRules.StorePriceMax)));
            EggSoldInStore = Bind(config, "Slime Egg", "SoldInStore", true,
                "Sell the egg in the Company store. False keeps the egg as scrap only. Must match on all players.");
            HatchMinDays = Bind(config, "Slime Egg", "HatchMinDays", EggTimer.DefaultMin,
                new ConfigDescription("Fewest days before an egg hatches. Each egg rolls its own number from HatchMinDays to HatchMaxDays when it appears. The number goes down by one at each take-off at the end of a day, when the egg is in the ship room. At 0 the egg hatches. 0 and 0 hatch at the next take-off. The host's setting decides for everyone. A minimum above the maximum uses the maximum for both.",
                    new AcceptableValueRange<int>(0, EggTimer.DaysMax)));
            HatchMaxDays = Bind(config, "Slime Egg", "HatchMaxDays", EggTimer.DefaultMax,
                new ConfigDescription("Most days before an egg hatches. See HatchMinDays. The host's setting decides for everyone.",
                    new AcceptableValueRange<int>(0, EggTimer.DaysMax)));
            AnnounceNewKind = Bind(config, "Slime Egg", "AnnounceNewKind", true,
                "Show a short tip to every player when an egg hatches a slime whose kind has no other living slime (any size, anywhere, in orbit too). Dead slimes and eggs do not count. The host's setting decides for everyone. A client's own setting has no effect.");

            // Equipment slime
            EquipmentSlimeWeight = Bind(config, "Equipment Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            EquipmentSlimeGrowthCost = Bind(config, "Equipment Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            EquipmentSlimeStageGrowthCosts = Bind(config, "Equipment Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            const string NameRules = "Comma-separated. Names match the store name or the prefab name, without case, spaces or punctuation. Only full names match.";
            AllowedItems = Bind(config, "Equipment Slime", "AllowedItems", "",
                new ConfigDescription("Only these items can drop. " + NameRules + " Empty means every store item, minus BlockedItems.", null));
            BlockedItems = Bind(config, "Equipment Slime", "BlockedItems", ItemPool.DefaultBlockedItems,
                new ConfigDescription("These items never drop. Ignored when AllowedItems is not empty. " + NameRules, null));
            SelectionMode = Bind(config, "Equipment Slime", "SelectionMode", Logic.SelectionMode.PriceWeighted,
                "Random gives every item the same chance. PriceWeighted makes cheap items more likely.");
            PriceWeightFactor = Bind(config, "Equipment Slime", "PriceWeightFactor", ItemPool.DefaultPriceWeightFactor,
                new ConfigDescription("PriceWeighted only. Chance of an item is 1 / price ^ this number. 0 acts like Random. Higher favours cheap items more. Used only when PriceWeightFactorPerSizeStage is empty.",
                    new AcceptableValueRange<float>(0f, 10f)));
            PriceWeightFactorPerSizeStage = Bind(config, "Equipment Slime", "PriceWeightFactorPerSizeStage", StageBonus.DefaultPriceWeightFactors,
                new ConfigDescription("PriceWeighted only. Comma-separated PriceWeightFactor per size stage, the first entry for the first grown size. A lower factor makes costly items more likely. 0 acts like Random. Each entry is 0 to 10. A short list uses the default for the missing stages. Empty means use PriceWeightFactor for every stage.", null));

            // Grown slime
            GrownSlimeHealthPerSizeStage = Bind(config, "Grown Slime", "HealthPerSizeStage",
                SlimeHealth.DefaultHealthPerSizeStage,
                new ConfigDescription("Comma-separated health per size stage. The first entry is the smallest grown size. One shovel hit does 1 damage. Each entry must be a whole number above 0.", null));

            GrownSlimeRegrowPerDay = Bind(config, "Grown Slime", "RegrowPerDay", 0.5f,
                new ConfigDescription("Part of its full health a hurt slime regains over one whole day on a moon. It follows the day clock, so nothing regrows in orbit. 0 turns it off. Applies to every kind.",
                    new AcceptableValueRange<float>(0f, 1f)));

            AllSlimesGrowthCost = Bind(config, "Grown Slime", "GrowthCost", GrowthCostRules.DefaultGrowthCost,
                new ConfigDescription("Total scrap value to feed before a slime grows, for every kind. A kind's own GrowthCost wins for that kind when it is not empty. A change applies to slimes that are already fed. Must be positive.",
                    new AcceptableValueRange<int>(ConfigRules.GrowthCostMin, int.MaxValue)));
            StageGrowthCosts = Bind(config, "Grown Slime", "StageGrowthCosts", SizeStages.DefaultCosts,
                new ConfigDescription("Comma-separated extra scrap value per size stage above the first grown size, for every kind. A grown slime keeps growing when fed. Stage 0 is the first grown size and costs GrowthCost. A kind's own StageGrowthCosts wins for that kind when it is not empty. Each entry must be a whole number above 0.", null));
            HoardingBugNestChance = Bind(config, "Baby Slime", "HoardingBugNestChance", NestBaby.DefaultChance,
                new ConfigDescription("Percent chance of a baby slime in a hoarding bug's nest. The host rolls once per nest using the egg kind weights. 0 turns this off.",
                    new AcceptableValueRange<int>(0, 100)));
            BabySize = Bind(config, "Baby Slime", "BabySize", BabySizeRules.Default,
                new ConfigDescription("Size of a baby slime as a factor of the old baby size. 1 is the size before this setting existed. SizeVariation still applies on top. Grown sizes do not change. Applies to babies that already exist.",
                    new AcceptableValueRange<float>(BabySizeRules.Min, BabySizeRules.Max)));
            SizePerSizeStage = Bind(config, "Grown Slime", "SizePerSizeStage", SizeStages.DefaultScales,
                new ConfigDescription("Comma-separated size per size stage, as a multiple of the base body radius (0.40 m, a baby at BabySize 1). The body radius of a stage is 0.40 m times its entry times its own SizeVariation. BabySize does not change these. The first entry is the first grown size. Each entry must be 1 or more and larger than the one before. A list that does not rise is lifted and a warning is logged. Decimals are allowed (for example 4.5). The door does not change the size.", null));
            DoorLimitStage = Bind(config, "Grown Slime", "DoorLimitStage", SizeStages.DefaultDoorLimit,
                new ConfigDescription("From this size stage upward a slime is too big for the ship door. It floats around the ship in orbit (looking sad), is excited on the way down, lands on a moon with a happy little dance, then roams near the ship with its normal face. Stage 0 is the first grown size. -1 means no slime is too big.",
                    new AcceptableValueRange<int>(-1, 10)));

            // Bee lover slime
            BeeLoverSlimeWeight = Bind(config, "Bee Lover Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            BeeLoverSlimeGrowthCost = Bind(config, "Bee Lover Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            BeeLoverSlimeStageGrowthCosts = Bind(config, "Bee Lover Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            SlimedBeehiveValue = Bind(config, "Bee Lover Slime", "SlimedBeehiveValue", 175,
                new ConfigDescription("Sell value of a Slimed Beehive. The host value is used for every player. Must be positive. Used only when SlimedBeehiveValuePerSizeStage is empty.",
                    new AcceptableValueRange<int>(ConfigRules.BeehiveValueMin, int.MaxValue)));
            SlimedBeehiveValuePerSizeStage = Bind(config, "Bee Lover Slime", "SlimedBeehiveValuePerSizeStage", StageBonus.DefaultBeehiveValues,
                new ConfigDescription("Comma-separated Slimed Beehive value per size stage, the first entry for the first grown size. Each entry must be 1 or more. A short list uses the default for the missing stages. Empty means use SlimedBeehiveValue for every stage.", null));
            BeeLoverTripSeconds = Bind(config, "Bee Lover Slime", "TripSeconds", 60f,
                new ConfigDescription("Seconds a grown Bee Lover slime is away when it takes a bee hive. Must be at least 1.",
                    new AcceptableValueRange<float>(ConfigRules.TripSecondsMin, ConfigRules.TripSecondsMax)));
            BeeLoverShowTripTips = Bind(config, "Bee Lover Slime", "ShowTripTips", false,
                "A HUD tip shows on each player's own screen when the Bee Lover Slime leaves for a hive and when it comes back. false shows neither tip. The sounds, the Slimed Beehive and the dance are not changed.");

            // Medic slime
            MedicSlimeWeight = Bind(config, "Medic Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            MedicSlimeGrowthCost = Bind(config, "Medic Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            MedicSlimeStageGrowthCosts = Bind(config, "Medic Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            GoesToHurtPlayers = Bind(config, "Medic Slime", "GoesToHurtPlayers", true, "Go to badly hurt players outside the facility.");
            ComesInsideForHurtPlayers = Bind(config, "Medic Slime", "ComesInsideForHurtPlayers", true, "A door-size Medic comes into the facility for a badly hurt player inside. It goes by the entrance nearest the player. A too-big Medic waits at that entrance.");
            HurtPlayerHealth = Bind(config, "Medic Slime", "HurtPlayerHealth", 50,
                new ConfigDescription("Go to players below this health.", new AcceptableValueRange<int>(1, 99)));
            HurtPlayerRangeMeters = Bind(config, "Medic Slime", "HurtPlayerRangeMeters", 350f,
                new ConfigDescription("Walk range for a grown Medic. Super jump range also counts.", new AcceptableValueRange<float>(1f, 2000f)));
            HurtPlayerRangeMetersTooBig = Bind(config, "Medic Slime", "HurtPlayerRangeMetersTooBig", 500f,
                new ConfigDescription("Walk range for a too-big Medic. Super jump range also counts.", new AcceptableValueRange<float>(1f, 2000f)));
            StayBesideSeconds = Bind(config, "Medic Slime", "StayBesideSeconds", 30f,
                new ConfigDescription("Seconds to wait for a player to take a bite.", new AcceptableValueRange<float>(1f, 300f)));
            MedicBiteHeal = Bind(config, "Medic Slime", "BiteHeal", 20,
                new ConfigDescription("Health that one bite heals.",
                    new AcceptableValueRange<int>(1, 100)));
            MedicBiteSteps = Bind(config, "Medic Slime", "BiteSteps", 3,
                new ConfigDescription("One bite takes the first grown size's full health (see [Grown Slime] HealthPerSizeStage) divided by this number off the Medic Slime, rounded down, at least 1. A bite never kills the Medic. A bigger Medic has more health, so it gives more bites.",
                    new AcceptableValueRange<int>(1, 10)));
            SlimesEatGiantMedic = Bind(config, "Medic Slime", "SlimesEatGiantMedic", true,
                "A hurt slime with nothing else to do eats from a too-big Medic Slime, with the same bite as a player's, and dances. False turns it off. A door-size Medic is never eaten.");
            MedicSlimeBiteHeal = Bind(config, "Medic Slime", "SlimeBiteHeal", 3,
                new ConfigDescription("Health a slime gains from one bite of a giant Medic, up to its full health.",
                    new AcceptableValueRange<int>(1, 100)));
            SlimeBiteGapSeconds = Bind(config, "Medic Slime", "SlimeBiteGapSeconds", 8f,
                new ConfigDescription("Seconds between two bites of one slime. One slime eats from a Medic at a time.",
                    new AcceptableValueRange<float>(1f, 120f)));
            SlimeBiteOrbitMeters = Bind(config, "Medic Slime", "SlimeBiteOrbitMeters", 40f,
                new ConfigDescription("On the chain and in orbit a hurt slime within this distance of the Medic eats from where it is.",
                    new AcceptableValueRange<float>(1f, 200f)));

            // Lantern slime
            LanternSlimeWeight = Bind(config, "Lantern Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            LanternSlimeGrowthCost = Bind(config, "Lantern Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            LanternSlimeStageGrowthCosts = Bind(config, "Lantern Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            LanternGoesInside = Bind(config, "Lantern Slime", "GoesInside", true,
                "When true, a grown Lantern Slime walks to the main entrance after the ship lands, goes into the facility and wanders there. It never goes in on the Company moon.");
            LanternBabyLightIntensity = Bind(config, "Lantern Slime", "BabyLightLumen", 300f,
                new ConfigDescription("Light strength (lumen) of a baby Lantern Slime.", new AcceptableValueRange<float>(0f, 1000000f)));
            LanternGrownLightIntensity = Bind(config, "Lantern Slime", "GrownLightLumen", 12000f,
                new ConfigDescription("Light strength (lumen) of a grown Lantern Slime.", new AcceptableValueRange<float>(0f, 1000000f)));
            LanternBabyLightRange = Bind(config, "Lantern Slime", "BabyLightMeters", 6f,
                new ConfigDescription("Light range in metres of a baby Lantern Slime.", new AcceptableValueRange<float>(0f, 200f)));
            LanternGrownLightRange = Bind(config, "Lantern Slime", "GrownLightMeters", 30f,
                new ConfigDescription("Light range in metres of a grown Lantern Slime.", new AcceptableValueRange<float>(0f, 200f)));
            LanternShipLightFactor = Bind(config, "Lantern Slime", "ShipLightFactor", 0.1f,
                new ConfigDescription("Factor on the Lantern's light on the ship (inside, on the deck, held aboard) and for a too-big Lantern floating in orbit. 1 is the full light.", new AcceptableValueRange<float>(0f, 1f)));
            LanternDaylightFactor = Bind(config, "Lantern Slime", "DaylightFactor", 0.1f,
                new ConfigDescription("Factor on the Lantern's light outside in daylight. It rises to 1 as the day goes dark (and with fog, storm or eclipse), and is 1 at night. Inside the facility the light is always full.", new AcceptableValueRange<float>(0f, 1f)));
            LanternGlowStrength = Bind(config, "Lantern Slime", "GlowStrength", Logic.LanternDim.DefaultGlowStrength,
                new ConfigDescription("Strength of the Lantern's body glow. 0 turns it off. At most 1, so the body keeps its colour. Recessed eyes glow faintly.", new AcceptableValueRange<float>(0f, Logic.LanternDim.MaxGlowStrength)));
            LanternLightMultiplierPerSizeStage = Bind(config, "Lantern Slime", "LightMultiplierPerSizeStage", StageBonus.DefaultLanternMultipliers,
                new ConfigDescription("Comma-separated multiplier per size stage, the first entry for the first grown size. It scales the grown lumen and range. Each entry must be 0 or more. A short list uses the default for the missing stages.", null));
            GiantBeacon = Bind(config, "Lantern Slime", "GiantBeacon", true,
                "A too-big Lantern on a moon sends a thin column of light straight up, visible from anywhere on the moon.");
            GiantSearchlight = Bind(config, "Lantern Slime", "GiantSearchlight", true,
                "A too-big Lantern on a moon sweeps a searchlight and locks it on the outdoor monster closest to the ship. With several, only the biggest slime's searchlight runs.");
            GiantDoorGlow = Bind(config, "Lantern Slime", "GiantDoorGlow", true,
                "While a too-big Lantern lives on a moon, a warm light glows at the ship door and outside the main entrance and each fire exit.");
            SearchlightMeters = Bind(config, "Lantern Slime", "SearchlightMeters", 60f,
                new ConfigDescription("How far from the ship, in metres, the searchlight finds a monster. Each size stage above the first too-big stage adds half of this.", new AcceptableValueRange<float>(10f, 200f)));
            SearchlightIgnore = Bind(config, "Lantern Slime", "SearchlightIgnore", "",
                "Comma-separated monster names the searchlight never locks on, as well as CreaturesNotHostileToPlayers.");
            SearchlightBrightness = Bind(config, "Lantern Slime", "SearchlightBrightness", 0.25f,
                new ConfigDescription("Brightness of the searchlight line and its red landing spot. 1 is the old strength. 0 hides the line.", new AcceptableValueRange<float>(0f, 1f)));

            // Scout slime
            ScoutSlimeWeight = Bind(config, "Scout Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            ScoutSlimeGrowthCost = Bind(config, "Scout Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            ScoutSlimeStageGrowthCosts = Bind(config, "Scout Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            ScoutGoesInside = Bind(config, "Scout Slime", "GoesInside", true,
                "When true, a grown Scout Slime walks to a fire exit (or the main entrance when the moon has none) after the ship lands and goes into the facility. It never goes in on the Company moon.");
            ScoutUnlocksDoors = Bind(config, "Scout Slime", "UnlocksDoors", true,
                "When true, a grown Scout Slime unlocks and opens a locked door on or near its route. It needs no key and uses none up.");
            ScoutCollectsKeys = Bind(config, "Scout Slime", "CollectsKeys", true,
                "When true, a grown Scout Slime picks up loose keys it passes near in the facility, carries them and drops them on the ship floor when it comes home.");
            TrailMoteSeconds = Bind(config, "Scout Slime", "TrailMoteSeconds", 20f,
                new ConfigDescription("Seconds one glowing mote of a too-big Scout Slime's scent trail lives. A size stage above the first too-big stage doubles it.", new AcceptableValueRange<float>(1f, 600f)));
            TrailSpacingMeters = Bind(config, "Scout Slime", "TrailSpacingMeters", 4f,
                new ConfigDescription("Metres between the motes of a too-big Scout Slime's scent trail inside the facility.", new AcceptableValueRange<float>(0.5f, 50f)));
            ScoutWaitSeconds = Bind(config, "Scout Slime", "WaitSeconds", 30f,
                new ConfigDescription("Seconds a Scout Slime waits at the main entrance before it walks the route again.", new AcceptableValueRange<float>(5f, 600f)));
            ScoutHopPauseSeconds = Bind(config, "Scout Slime", "HopPauseSeconds", 0.5f,
                new ConfigDescription("Seconds a Scout Slime rests between hops on its route. A higher value is slower.", new AcceptableValueRange<float>(0f, 3f)));
            ScoutSpeedMultiplierPerSizeStage = Bind(config, "Scout Slime", "SpeedMultiplierPerSizeStage", StageBonus.DefaultScoutSpeedMultipliers,
                new ConfigDescription("Comma-separated speed per size stage, the first entry for the first grown size. The rest between route hops is HopPauseSeconds divided by this number. Each entry must be 0.01 or more. A short list uses the default for the missing stages.", null));
            ScoutScanRange = Bind(config, "Scout Slime", "ScanRange", 40f,
                new ConfigDescription("Scan range in metres of a grown Scout Slime. Other slimes keep the normal range.", new AcceptableValueRange<float>(12f, 100f)));

            ScoutChirpOnShip = Bind(config, "Scout Slime", "ChirpOnShip", false,
                new ConfigDescription("When true, a grown Scout Slime chirps on every hop, also aboard the ship. When false (default), it chirps only off the ship and in the facility.", null));

            // Scavenger slime
            ScavengerSlimeWeight = Bind(config, "Scavenger Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            ScavengerSlimeGrowthCost = Bind(config, "Scavenger Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            ScavengerSlimeStageGrowthCosts = Bind(config, "Scavenger Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            ScavengerHaulRangeMeters = Bind(config, "Scavenger Slime", "HaulRangeMeters", ScavengerTrip.DefaultHaulRangeMeters,
                new ConfigDescription("A grown Scavenger Slime hauls a dead monster body or a Dead Slime to the ship when it lies outside within this many metres of the ship.", new AcceptableValueRange<float>(5f, 2000f)));
            ScavengerHaulRangeMetersTooBig = Bind(config, "Scavenger Slime", "HaulRangeMetersTooBig", ScavengerTrip.DefaultHaulRangeMetersTooBig,
                new ConfigDescription("The same range for a too-big Scavenger Slime.", new AcceptableValueRange<float>(5f, 2000f)));
            ScavengerEntersFacility = Bind(config, "Scavenger Slime", "EntersFacility", true,
                "When no body waits outside, a grown Scavenger Slime goes into the facility for a monster body or a Dead Slime that lies inside. It takes one body per trip and carries it out to the ship. A too-big Scavenger Slime never goes in. false keeps a grown Scavenger Slime outside.");
            ScavengerFacilityHaulMeters = Bind(config, "Scavenger Slime", "FacilityHaulMeters", 120f,
                new ConfigDescription("The longest walking route, in metres, from the entrance to a body inside that a grown Scavenger Slime will take on.", new AcceptableValueRange<float>(10f, 500f)));
            ScavengerReachSeconds = Bind(config, "Scavenger Slime", "ReachSeconds", 20f,
                new ConfigDescription("A too-big Scavenger Slime reaches into the facility for this many seconds to pull back a crewmate who died inside.", new AcceptableValueRange<float>(1f, 120f)));
            // Casino slime
            CasinoSlimeWeight = Bind(config, "Casino Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never. The kind exists only when Lethal Casino is installed.",
                    new AcceptableValueRange<int>(0, 1000000)));
            CasinoSlimeGrowthCost = Bind(config, "Casino Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            CasinoSlimeStageGrowthCosts = Bind(config, "Casino Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            CasinoWorthlessFeedRangePerSizeStage = Bind(config, "Casino Slime", "WorthlessFeedRangePerSizeStage", CasinoRules.DefaultFeedRanges,
                "A grown Casino Slime that is fed an item worth 0 (a busted item, or a key) gets a random amount instead. One min-max range per size stage, comma separated. A bad entry uses the default for its stage. Each end is 0 to 10000.");
            CasinoChipValueRangePerSizeStage = Bind(config, "Casino Slime", "ChipValueRangePerSizeStage", CasinoRules.DefaultChipRanges,
                "The value of the chips a too-big Casino Slime spits out each time the ship lands on the Company moon. One min-max range per size stage, comma separated. A range of 0-0 spits nothing. A bad entry uses the default for its stage. Each end is 0 to 10000.");
            LuckyFeedPaysChips = Bind(config, "Casino Slime", "LuckyFeedPaysChips", true,
                "When true, a lucky feed rolls a split: part of the value comes out as a casino Chips bag near the player who fed it, and the rest feeds the slime. False keeps the whole value as food. Needs the Lethal Casino Chips item.");
            CasinoEatsKeys = Bind(config, "Casino Slime", "EatsKeys", true,
                "When true, a Casino Slime eats a key, which is worth 0, so it feeds a random amount. Other kinds still refuse keys. This ignores the Key entry of NeverEatNames for Casino Slimes only.");
            CasinoVisitCasino = Bind(config, "Casino Slime", "VisitCasino", true,
                "When true, a grown Casino Slime on the Company moon goes to the casino (Lethal Casino) and stands near the game a player uses. It follows a player who walks there, or goes by itself after a while. A too-big one waits by the entrance.");
            CasinoReactToGames = Bind(config, "Casino Slime", "ReactToGames", true,
                "When true, a Casino Slime cheers when a player wins a casino game, flinches when a player loses, and watches a game that runs. Works with Lethal Casino and Lethal Casino Plus. A baby slime reacts too.");
            CasinoWatchMeters = Bind(config, "Casino Slime", "WatchMeters", ConfigRules.CasinoWatchMetersDefault,
                new ConfigDescription("How far from a game a Casino Slime reacts to it, in metres. It reacts to the nearest game that is played. A slime that is watching a game from a spot farther away reacts to that game at any distance.",
                    new AcceptableValueRange<float>(ConfigRules.CasinoWatchMetersMin, ConfigRules.CasinoWatchMetersMax)));
            CasinoWatchDistance = Bind(config, "Casino Slime", "WatchDistance", ConfigRules.CasinoWatchDistanceDefault,
                new ConfigDescription("How far from the player a watching Casino Slime stands, in metres (the middle of a 1 m ring). It stays out of the player's view of the game. In a tight room it stands up to 5 m away.",
                    new AcceptableValueRange<float>(ConfigRules.CasinoWatchDistanceMin, ConfigRules.CasinoWatchDistanceMax)));
            CasinoLuckyCharm = Bind(config, "Casino Slime", "LuckyCharm", true,
                "When true, a grown Casino Slime that watches a player at a game slowly raises that player's casino luck, the way the Lucky Pipe does. The casino fades it by its own rule. Never above what the pipe can give. A too-big slime cannot enter the casino and gives nothing. Needs Lethal Casino. Only the host's value counts.");
            CasinoLuckyCharmStrength = Bind(config, "Casino Slime", "LuckyCharmStrength", ConfigRules.LuckyCharmStrengthDefault,
                new ConfigDescription("How strong the lucky charm is. It multiplies the luck the watching slimes give: 1 is normal, 0 gives nothing, 2 doubles it. The luck is still never above what the Lucky Pipe can give. Only the host's value counts.",
                    new AcceptableValueRange<float>(ConfigRules.LuckyCharmStrengthMin, ConfigRules.LuckyCharmStrengthMax)));
            // Rescue slime
            RescueSlimeWeight = Bind(config, "Rescue Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never. The kind exists only when Hung to Dry is installed.",
                    new AcceptableValueRange<int>(0, 1000000)));
            RescueSlimeGrowthCost = Bind(config, "Rescue Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            RescueSlimeStageGrowthCosts = Bind(config, "Rescue Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            RescueGoesInside = Bind(config, "Rescue Slime", "GoesInside", true,
                "When true, a grown Rescue Slime goes into the facility by the main entrance to cut down a player wrapped or hanging inside. It never goes in on the Company moon.");
            RescueComesInsideForSnareFlea = Bind(config, "Rescue Slime", "ComesInsideForSnareFlea", true,
                "When true, and a Snare Flea is on a player inside the facility and no slime inside can come, the nearest free grown (door-size) Rescue Slime outside or on the ship goes in by the entrance with the shortest route to the player and eats the flea. Its outside leg is limited by RescueRangeMeters. A too-big Rescue Slime stays out. It gives up when the flea is gone. This does not depend on SnareFleaComeMeters or GoesInside.");
            RescueRangeMeters = Bind(config, "Rescue Slime", "RescueRangeMeters", RescueRules.DefaultRescueRange,
                new ConfigDescription("A grown Rescue Slime goes to a wrapped or hanging player who is within this many metres of it and has a route. The straight line also counts within super jump range or without a nav path. It never walks to a player with a live spider nearer than its turn-back distance.", new AcceptableValueRange<float>(1f, 2000f)));
            RescueRangeMetersTooBig = Bind(config, "Rescue Slime", "RescueRangeMetersTooBig", RescueRules.DefaultRescueRangeTooBig,
                new ConfigDescription("The same range for a too-big Rescue Slime. A too-big slime goes to a player outside, eats the spider that guards the cocoon, and cuts the player down.", new AcceptableValueRange<float>(1f, 2000f)));
            RescueSeconds = Bind(config, "Rescue Slime", "RescueSeconds", RescueRules.DefaultRescueSeconds,
                new ConfigDescription("Seconds a grown Rescue Slime stays beside a wrapped or hanging player before it cuts the player down.", new AcceptableValueRange<float>(1f, 120f)));
            RescueEatRangeMeters = Bind(config, "Rescue Slime", "EatRangeMeters", RescueRules.DefaultEatRange,
                new ConfigDescription("A too-big Rescue Slime eats a listed monster that attacks it or comes within this many metres.", new AcceptableValueRange<float>(0.5f, 20f)));
            RescueDigestSeconds = Bind(config, "Rescue Slime", "DigestSeconds", RescueRules.DefaultDigestSeconds,
                new ConfigDescription("Seconds a too-big Rescue Slime digests after it eats. It cannot eat again in that time, and it can be hurt as normal. Then it spits out a Silk Bundle. A reload of the game ends the digest.", new AcceptableValueRange<float>(5f, 3600f)));
            SilkBundleValueRange = Bind(config, "Rescue Slime", "SilkBundleValueRange", RescueRules.DefaultValueRange,
                "The scrap value of a Silk Bundle, as min-max. A bad value uses 40-90. Each end is 1 to 10000.");
            RescueEatsMonsters = Bind(config, "Rescue Slime", "EatsMonsters", RescueRules.DefaultEats,
                "Comma-separated monster names a too-big Rescue Slime eats. The names match the game's enemy name, ignoring case. The defaults are the Bunker Spider and the Hung to Dry spiders.");
            // Forager slime
            ForagerSlimeWeight = Bind(config, "Forager Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            ForagerSlimeGrowthCost = Bind(config, "Forager Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            ForagerSlimeStageGrowthCosts = Bind(config, "Forager Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            ForageRangeMeters = Bind(config, "Forager Slime", "ForageRangeMeters", ForageRules.DefaultRangeMeters,
                new ConfigDescription("A grown Forager Slime gathers loose items that lie outdoors within this many metres of the ship.", new AcceptableValueRange<float>(5f, 2000f)));
            ForageRangeMetersTooBig = Bind(config, "Forager Slime", "ForageRangeMetersTooBig", ForageRules.DefaultRangeMetersTooBig,
                new ConfigDescription("The same range for a too-big Forager Slime.", new AcceptableValueRange<float>(5f, 2000f)));
            ForagerCarryCountPerSizeStage = Bind(config, "Forager Slime", "CarryCountPerSizeStage", ForageRules.DefaultCarryCounts,
                new ConfigDescription("How many items a Forager Slime carries in one trip, one number per size stage. Only the too-big slime (the last stage) carries more than one."));
            NeverTakes = Bind(config, "Forager Slime", "NeverTakes", ForageRules.DefaultNeverTakes,
                "The item names a Forager Slime ignores. This list is the only thing that makes it ignore an item. The default holds the items the Lethal Casino mod places as part of the casino: Beer (bar mugs), Chips (ATM chip bags) and Pipe (the Lucky Pipe). Prizes that are normal scrap, such as a Gold bar, are not on it. You can add any item name. Comma-separated, case and spaces at the ends do not matter, the name must match exactly. An empty list ignores nothing.");
            IgnoreZeroValueItems = Bind(config, "Forager Slime", "IgnoreZeroValueItems", ForageRules.DefaultIgnoreZeroValueItems,
                "A Forager Slime does not take an item whose scrap value is 0. This covers tools and equipment (flashlight, shovel, key, walkie-talkie), which have no sell value. Items this mod makes for the Forager to bring home (slime-made items, Slime Eggs) are still taken.");
            // Porter slime
            PorterSlimeWeight = Bind(config, "Porter Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            PorterSlimeGrowthCost = Bind(config, "Porter Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            PorterSlimeStageGrowthCosts = Bind(config, "Porter Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            PorterPickupMeters = Bind(config, "Porter Slime", "PickupMeters", PorterRules.DefaultPickupMeters,
                new ConfigDescription("A Porter Slime goes for scrap that a player has held before, when it lies within this many metres of the main entrance outside.", new AcceptableValueRange<float>(2f, 30f)));
            PorterCarryCountPerSizeStage = Bind(config, "Porter Slime", "CarryCountPerSizeStage", PorterRules.DefaultCarryCounts,
                new ConfigDescription("How many items a Porter Slime carries in one trip, one number per size stage. The last stage is the too-big slime."));
            GiantsOpenDropship = Bind(config, "Porter Slime", "GiantsOpenDropship", true,
                "A Porter Slime (too big or grown) goes to a dropship that nobody has opened and opens it, the way a player does. It sets off when the dropship is announced and picks the way that arrives before the dropship leaves. false leaves the opening to the players.");
            DropshipOpenDelaySeconds = Bind(config, "Porter Slime", "DropshipOpenDelaySeconds", 5f,
                new ConfigDescription("Seconds a landed dropship waits for a player before a Porter Slime opens it. Cut short when the dropship is about to leave.", new AcceptableValueRange<float>(0f, 120f)));
            GiantPorterLeap = Bind(config, "Porter Slime", "GiantPorterLeap", true,
                "A too-big Porter going to open the dropship leaps to it in one arc. false makes it walk, unless that is too late. A grown Porter launches the same way when walking is too late.");
            PlayerDropWaitSeconds = Bind(config, "Porter Slime", "PlayerDropWaitSeconds", 30f,
                new ConfigDescription("Seconds an item that a player dropped outdoors must lie untouched before a Porter Slime takes it.", new AcceptableValueRange<float>(0f, 600f)));
            PlayerDropClearMeters = Bind(config, "Porter Slime", "PlayerDropClearMeters", 10f,
                new ConfigDescription("A Porter Slime does not take a dropped item while a player is within this many metres of it.", new AcceptableValueRange<float>(0f, 50f)));
            // Distraction slime
            DistractionSlimeWeight = Bind(config, "Distraction Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never.",
                    new AcceptableValueRange<int>(0, 1000000)));
            DistractionSlimeGrowthCost = Bind(config, "Distraction Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            DistractionSlimeStageGrowthCosts = Bind(config, "Distraction Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            DistractionJumpReachMeters = Bind(config, "Distraction Slime", "JumpReachMeters", 350f,
                new ConfigDescription("How far a grown slime responds to a chase when super jumps are on.", new AcceptableValueRange<float>(1f, 2000f)));
            DistractionJumpReachMetersTooBig = Bind(config, "Distraction Slime", "JumpReachMetersTooBig", 500f,
                new ConfigDescription("Range to a threat on a player for a too-big slime (never beyond SuperJumpMaxMetersTooBig).", new AcceptableValueRange<float>(1f, 2000f)));
            DistractionNoticeMeters = Bind(config, "Distraction Slime", "NoticeMeters", 40f,
                new ConfigDescription("The reach of a Distraction Slime, slime to monster in 3D. While the ship is landed, a slime draws an eligible monster when the monster chases a player or comes near one (12 m, or 6 s of its own walking), and it is within this reach of the slime. A chase that starts out of reach logs 'too far to help'. The monster is let go beyond 1.5 times this.", new AcceptableValueRange<float>(5f, 150f)));
            DanceWhileDistracting = Bind(config, "Distraction Slime", "DanceWhileDistracting", true,
                "A Distraction Slime dances (squash, stretch and wiggle, a little faster and bigger than the happy dance) while it tries to distract a monster. It is visual only, shown to every player, and a grown slime still hops away as fast as before.");
            ShowBeam = Bind(config, "Distraction Slime", "ShowBeam", true,
                "A thin cyan beam runs from a Distraction Slime to the monster it holds, and to each turret it has switched off (up to 4, nearest first). It stops at a wall. Visual only, drawn on each player's own screen. false draws no beam.");
            SirenVolume = Bind(config, "Distraction Slime", "SirenVolume", DistractCall.VolumeDefault, new ConfigDescription("Volume of the Distraction Slime's bubbling call for players. 0 turns it off for players; monsters still hear the lure noise.", new AcceptableValueRange<float>(DistractCall.VolumeMin, DistractCall.VolumeMax)));
            NapSoundVolume = Bind(config, "Napping", "NapSoundVolume", NapVoices.VolumeDefault, new ConfigDescription("Volume of the sleepy bubble sound and the yawn of napping slimes, for this player. 0 turns both off.", new AcceptableValueRange<float>(NapVoices.VolumeMin, NapVoices.VolumeMax)));
            DistractionNeverDistracts = Bind(config, "Distraction Slime", "NeverDistracts", "",
                "Comma-separated monster names that a Distraction Slime never draws. Empty by default: it draws any monster except those on CreaturesNotHostileToPlayers, at any size. Same name matching as CreaturesNotHostileToPlayers. A listed monster is still free to attack it by its own rules.");
            DisablesTurrets = Bind(config, "Distraction Slime", "DisablesTurrets", true,
                "A grown Distraction Slime holds every active turret in range switched off while it is in range. A too-big slime does this outside the facility, a door-size slime inside. It uses the game's own turret switch, the one a terminal code uses. Babies never do this.");
            TurretDisableRangeTooBig = Bind(config, "Distraction Slime", "TurretDisableRangeTooBig", 20f,
                new ConfigDescription("Range in metres (3D) of the turret aura of a too-big Distraction Slime outside the facility. One slime holds all turrets in range, for example both turrets from one dropship.", new AcceptableValueRange<float>(2f, 60f)));
            TurretDisableRange = Bind(config, "Distraction Slime", "TurretDisableRange", 8f,
                new ConfigDescription("Range in metres (3D) of the turret aura of a door-size grown Distraction Slime inside the facility.", new AcceptableValueRange<float>(1f, 30f)));
            TurretReenableSeconds = Bind(config, "Distraction Slime", "TurretReenableSeconds", 3f,
                new ConfigDescription("Seconds after the last Distraction Slime leaves range (or dies) before a held turret switches back on.", new AcceptableValueRange<float>(0f, 30f)));
            // Cooking slime (needs the Farming and Cooking mod)
            CookingSlimeWeight = Bind(config, "Cooking Slime", "Weight", 10,
                new ConfigDescription("Chance weight of this kind when an egg picks its slime. Zero means never. The kind only exists when the Farming and Cooking mod is installed.",
                    new AcceptableValueRange<int>(0, 1000000)));
            CookingSlimeGrowthCost = Bind(config, "Cooking Slime", "GrowthCost", "",
                new ConfigDescription(PerKindCostText, null));
            CookingSlimeStageGrowthCosts = Bind(config, "Cooking Slime", "StageGrowthCosts", "",
                new ConfigDescription(PerKindStagesText, null));
            CookingForageCountPerSizeStage = Bind(config, "Cooking Slime", "ForageCountPerSizeStage", StageBonus.DefaultForageCounts,
                new ConfigDescription("Comma-separated count per size stage, the first entry for the first grown size. A too-big Cooking Slime brings back this many raw ingredients on each landing on a moon. Each entry must be 0 or more. A short list uses the default for the missing stages.", null));

            // Feeding
            AllowSlimedBeehive = Bind(config, "Feeding", "AllowSlimedBeehive", false,
                "When true, slimes may eat the Slimed Beehive. Slimes never eat eggs or bodies. Scrap from other mods can be fed, whatever its item class.");
            NeverEatNames = Bind(config, "Feeding", "NeverEatNames", FoodRules.DefaultNeverEatNames,
                "Comma-separated words. A slime refuses any item whose name or prefab name contains an entry. Case, spaces and punctuation are ignored. This wins over every other feeding and food setting. The defaults are key objectives or items that hold other items.");

            TulipSnakeFoodMin = Bind(config, "Feeding", "TulipSnakeFoodMin", ClingerMeal.TulipSnakeMinDefault,
                new ConfigDescription("A slime that eats a clinging Tulip Snake grows by a roll between this and TulipSnakeFoodMax. Used only when Sell Bodies is not installed. With it, its own Tulip Snake body prices and multipliers are used.",
                    new AcceptableValueRange<int>(0, ClingerMeal.PriceMax)));
            TulipSnakeFoodMax = Bind(config, "Feeding", "TulipSnakeFoodMax", ClingerMeal.TulipSnakeMaxDefault,
                new ConfigDescription("The top of the Tulip Snake food roll. Used only when Sell Bodies is not installed.",
                    new AcceptableValueRange<int>(0, ClingerMeal.PriceMax)));
            SnareFleaFoodMin = Bind(config, "Feeding", "SnareFleaFoodMin", ClingerMeal.SnareFleaMinDefault,
                new ConfigDescription("A slime that eats a Snare Flea off a head grows by a roll between this and SnareFleaFoodMax. Used only when Sell Bodies is not installed. With it, its own Centipede body prices and multipliers are used.",
                    new AcceptableValueRange<int>(0, ClingerMeal.PriceMax)));
            SnareFleaFoodMax = Bind(config, "Feeding", "SnareFleaFoodMax", ClingerMeal.SnareFleaMaxDefault,
                new ConfigDescription("The top of the Snare Flea food roll. Used only when Sell Bodies is not installed.",
                    new AcceptableValueRange<int>(0, ClingerMeal.PriceMax)));
            SnareFleaAutoRescueSeconds = Bind(config, "Feeding", "SnareFleaAutoRescueSeconds", ClingerMeal.AutoRescueDefault,
                new ConfigDescription("A grown slime within reach of a player with a Snare Flea on the head takes the flea off and eats it after this many seconds, with no key press. 0 turns it off.",
                    new AcceptableValueRange<float>(0f, ClingerMeal.AutoRescueMax)));
            SnareFleaReachMeters = Bind(config, "Feeding", "SnareFleaReachMeters", ClingerMeal.FleaReachDefault,
                new ConfigDescription("How far a slime reaches for a Snare Flea, in metres from the slime's prompt box to the player's eye. The box grows with the slime.",
                    new AcceptableValueRange<float>(ClingerMeal.FleaReachMin, ClingerMeal.FleaReachMax)));
            SnareFleaComeMeters = Bind(config, "Feeding", "SnareFleaComeMeters", ClingerMeal.FleaComeDefault,
                new ConfigDescription("When a Snare Flea is on a player, the nearest free slime within this many metres (same side of the door, with a walking route) comes and eats it. A Rescue Slime goes first. A too-big slime does not come inside. 0 turns it off.",
                    new AcceptableValueRange<float>(0f, ClingerMeal.FleaComeMax)));
            EatsBabyManeater = Bind(config, "Feeding", "EatsBabyManeater", true,
                "When true, a grown or bigger slime eats the baby Maneater a player holds. The baby form only. A baby slime refuses it. The adult is never food.");
            BabyManeaterFood = Bind(config, "Feeding", "BabyManeaterFood", ManeaterMeal.FoodDefault,
                new ConfigDescription("How much a slime grows when it eats the baby Maneater. The food bonus does not apply.",
                    new AcceptableValueRange<int>(0, ClingerMeal.PriceMax)));

            // Food
            FoodMultiplier = Bind(config, "Food", "Multiplier", 2,
                new ConfigDescription("Food gives this many times its scrap value as growth. 1 turns the food bonus off.",
                    new AcceptableValueRange<int>(ConfigRules.FoodMultiplierMin, ConfigRules.FoodMultiplierMax)));
            FoodNames = Bind(config, "Food", "FoodNames", FoodRules.DefaultFoodNames,
                "Comma-separated words. An item is food when its name or prefab name contains an entry. Case, spaces and punctuation are ignored. Example: pickles matches Jar of pickles.");
            FoodTagsDawnLib = Bind(config, "Food", "FoodTagsDawnLib", FoodRules.DefaultDawnTags,
                "Comma-separated DawnLib tags. An item with any of them is food. Use a full key such as lethal_company:natural, or a bare name such as food to match it in any namespace. Ignored when DawnLib is not installed.");
            FoodTagsLethalLevelLoader = Bind(config, "Food", "FoodTagsLethalLevelLoader", FoodRules.DefaultLllTags,
                "Comma-separated LethalLevelLoader content tags. An item with any of them is food. Case is ignored. Ignored when LethalLevelLoader is not installed.");
            NotFoodNames = Bind(config, "Food", "NotFoodNames", FoodRules.DefaultNotFoodNames,
                "Comma-separated words, matched like FoodNames. A match is never food, whatever the other boxes say. The item can still be fed, without the bonus.");

            // Visuals
            EyeStyle = Bind(config, "Visuals", "EyeStyle", Logic.EyeStyle.Recess, "Recess paints the eyes and mouth as dents in the body: a deep shade of the body colour with an inner shadow, a light lower lip and a normal map. Flat paints near-black shapes. Applies to slimes made after the change. Visual only.");
            EyeBrightness = Bind(config, "Visuals", "EyeBrightness", SlimeFace.EyeBrightnessDefault,
                new ConfigDescription("Eye brightness as a share of body brightness. Only for EyeStyle Recess. Applies to slime textures made after the change. Visual only.",
                    new AcceptableValueRange<float>(SlimeFace.EyeBrightnessMin, SlimeFace.EyeBrightnessMax)));
            EyeDepth = Bind(config, "Visuals", "EyeDepth", SlimeFace.EyeDepthDefault,
                new ConfigDescription("Scales the inner shadow, rim, lip and normal map. 0 gives a flat coloured eye. Only for EyeStyle Recess. Applies to slime textures made after the change. Visual only.",
                    new AcceptableValueRange<float>(SlimeFace.EyeDepthMin, SlimeFace.EyeDepthMax)));
            DeathBurst = Bind(config, "Visuals", "DeathBurst", true, "A dying slime swells and bursts into goo. False plays the old shrink. Visual only.");
            ClassicLooks = Bind(config, "Visuals", "ClassicLooks", false, "True shows the slime looks from before the owner's picks, for all kinds: the old colours, bands and shapes. Visual only. Takes effect on slimes built after the change.");
            SlimeSquish = Bind(config, "Visuals", "SlimeSquish", true, "Slimes squash and stretch when they bob and hop. Visual only.");
            SqueezeMinDrawnWidth = Bind(config, "Visuals", "SqueezeMinDrawnWidth", DoorSqueeze.MinDrawnWidthDefault,
                new ConfigDescription("A squeezing slime is drawn no narrower than this share of its normal width. Visual only. Does not change which openings a slime can pass.",
                    new AcceptableValueRange<float>(DoorSqueeze.MinDrawnWidthMin, DoorSqueeze.MinDrawnWidthMax)));
            SqueezeMaxDrawnHeight = Bind(config, "Visuals", "SqueezeMaxDrawnHeight", DoorSqueeze.MaxDrawnHeightDefault,
                new ConfigDescription("A squeezing slime is drawn no taller than this factor of its normal height. The rest of the volume goes along the direction of travel. Visual only. Does not change which openings a slime can pass.",
                    new AcceptableValueRange<float>(DoorSqueeze.MaxDrawnHeightMin, DoorSqueeze.MaxDrawnHeightMax)));
            TooBigEjection = Bind(config, "Visuals", "TooBigEjection", true, "A slime that grows too big inside the ship swells, then is shot out of the ship door with a pop. False: it walks to the door and squeezes out.");
            ScoutMoteCloud = Bind(config, "Visuals", "ScoutMoteCloud", true, "A too-big Scout Slime on the ground has a slow cloud of scent motes around its body: faint without a scent trail, full with one. Visual only.");
            EatingAnimation = Bind(config, "Visuals", "EatingAnimation", true, "Slimes open the mouth and chew when they eat, and shake the head at a refused item. Visual only. False plays the old eat sound.");
            RefuseSoundVolume = Bind(config, "Visuals", "RefuseSoundVolume", RefuseNote.VolumeDefault, new ConfigDescription("The volume of the soft note a slime makes when it shakes its head at a refused item. 0 turns the sound off. The shake still plays.", new AcceptableValueRange<float>(RefuseNote.VolumeMin, RefuseNote.VolumeMax)));
            HurtSoundVolume = Bind(config, "Visuals", "HurtSoundVolume", HurtNote.VolumeDefault, new ConfigDescription("Volume of the small hurt note a slime makes when hit. 0 turns the sound off for players. Monsters still hear a hurt slime.", new AcceptableValueRange<float>(HurtNote.VolumeMin, HurtNote.VolumeMax)));
            BounceOnSlimes = Bind(config, "Bounce", "BounceOnSlimes", true, "A player who falls onto a grown or too-big slime bounces off it and takes no fall damage. False: the game's normal fall damage, and no bounce.");
            BounceFactor = Bind(config, "Bounce", "BounceFactor", SlimeBounce.FactorDefault, new ConfigDescription("Bounce speed as a share of the fall speed. 0 gives the smallest bounce.", new AcceptableValueRange<float>(SlimeBounce.FactorMin, SlimeBounce.FactorMax)));
            BounceMinSpeed = Bind(config, "Bounce", "BounceMinSpeed", SlimeBounce.MinSpeedDefault, new ConfigDescription("The smallest bounce speed in metres per second. About 1 m of height at 8.", new AcceptableValueRange<float>(SlimeBounce.MinSpeedLow, SlimeBounce.MinSpeedHigh)));
            BounceMaxSpeed = Bind(config, "Bounce", "BounceMaxSpeed", SlimeBounce.MaxSpeedDefault, new ConfigDescription("The largest bounce speed in metres per second, jump boost included. About 7.5 m of height at 24.", new AcceptableValueRange<float>(SlimeBounce.MaxSpeedLow, SlimeBounce.MaxSpeedHigh)));
            JumpBoost = Bind(config, "Bounce", "JumpBoost", SlimeBounce.JumpBoostDefault, new ConfigDescription("Holding jump at the moment of landing multiplies the bounce speed by this. 1 gives no boost.", new AcceptableValueRange<float>(SlimeBounce.JumpBoostMin, SlimeBounce.JumpBoostMax)));
            BounceSoundVolume = Bind(config, "Bounce", "BounceSoundVolume", SlimeBounce.VolumeDefault, new ConfigDescription("Volume of the soft boing a slime makes when a player bounces on it. 0 turns the sound off.", new AcceptableValueRange<float>(SlimeBounce.VolumeMin, SlimeBounce.VolumeMax)));

            // Behaviour
            SlimesHop = Bind(config, "Behaviour", "SlimesHop", true, "Slimes hop to new spots in the ship between idle spells.");
            IdleMinSeconds = Bind(config, "Behaviour", "IdleMinSeconds", 6f,
                new ConfigDescription("Shortest idle spell in seconds.",
                    new AcceptableValueRange<float>(ConfigRules.IdleSecondsMin, ConfigRules.IdleSecondsMax)));
            IdleMaxSeconds = Bind(config, "Behaviour", "IdleMaxSeconds", 15f,
                new ConfigDescription("Longest idle spell in seconds.",
                    new AcceptableValueRange<float>(ConfigRules.IdleSecondsMin, ConfigRules.IdleSecondsMax)));
            HopsMin = Bind(config, "Behaviour", "HopsMin", 2,
                new ConfigDescription("Fewest hops in one hopping spell.",
                    new AcceptableValueRange<int>(ConfigRules.HopsCountMin, ConfigRules.HopsCountMax)));
            HopsMax = Bind(config, "Behaviour", "HopsMax", 5,
                new ConfigDescription("Most hops in one hopping spell.",
                    new AcceptableValueRange<int>(ConfigRules.HopsCountMin, ConfigRules.HopsCountMax)));
            HopLengthMultiplier = Bind(config, "Behaviour", "HopLengthMultiplier", ConfigRules.HopLengthMultiplierDefault,
                new ConfigDescription("Multiplies the length of every hop of baby, grown and too-big slimes. Height and air time grow with it. A hop is shortened when there is no room.",
                    new AcceptableValueRange<float>(ConfigRules.HopLengthMultiplierMin, ConfigRules.HopLengthMultiplierMax)));
            SqueezeMinOpening = Bind(config, "Behaviour", "SqueezeMinOpening", Squeeze.DefaultFactor,
                new ConfigDescription("A slime squeezes through an opening (door, stair opening, furniture gap) when the far side has room for its whole body and the opening is at least this share of its width. 1 asks for the whole body (the old rule).",
                    new AcceptableValueRange<float>(Squeeze.MinFactor, Squeeze.MaxFactor)));
            TravelPauseMultiplier = Bind(config, "Behaviour", "TravelPauseMultiplier", ConfigRules.TravelPauseMultiplierDefault,
                new ConfigDescription("Multiplies the pause between hops while a slime travels (trips, the way to the door, going home, fleeing). Idle slimes keep HopsMin, HopsMax and the idle pauses.",
                    new AcceptableValueRange<float>(ConfigRules.TravelPauseMultiplierMin, ConfigRules.TravelPauseMultiplierMax)));

            // Super Jump
            SuperJumpEnabled = Bind(config, "Super Jump", "SuperJumpEnabled", true,
                "Grown and too-big slimes squeeze down, go boing and fly to far places in one big arc (ship to the main entrance, out to an item or a body, to the dropship, to a wrapped player). Off gives the old walking and the old separate launches.");
            SuperJumpMinMeters = Bind(config, "Super Jump", "SuperJumpMinMeters", 25f,
                new ConfigDescription("A slime super jumps when its walk to the destination is longer than this, in metres (or the walk is blocked, or it is stuck for a few seconds).",
                    new AcceptableValueRange<float>(5f, 200f)));
            SuperJumpMaxMeters = Bind(config, "Super Jump", "SuperJumpMaxMeters", 350f,
                new ConfigDescription("The farthest a grown slime jumps, in metres in a straight line.",
                    new AcceptableValueRange<float>(10f, 2000f)));
            SuperJumpMaxMetersTooBig = Bind(config, "Super Jump", "SuperJumpMaxMetersTooBig", 500f,
                new ConfigDescription("The farthest a too-big slime jumps, in metres in a straight line.",
                    new AcceptableValueRange<float>(10f, 2000f)));
            SuperJumpBridgeMaxMeters = Bind(config, "Super Jump", "BridgeMaxMeters", 350f,
                new ConfigDescription("Only for bridges. The farthest a slime jumps across a bridge, out or home, in a straight line in metres. A too-big slime uses the larger of this limit and SuperJumpMaxMetersTooBig.",
                    new AcceptableValueRange<float>(10f, 2000f)));
            SuperJumpCooldownSeconds = Bind(config, "Super Jump", "SuperJumpCooldownSeconds", 8f,
                new ConfigDescription("Seconds a slime waits between two voluntary super jumps (plus up to a quarter more).",
                    new AcceptableValueRange<float>(0f, 120f)));
            SuperJumpWindUpSeconds = Bind(config, "Super Jump", "SuperJumpWindUpSeconds", 0.6f,
                new ConfigDescription("Shortest squeeze before the boing, in seconds.",
                    new AcceptableValueRange<float>(0f, 3f)));
            SuperJumpMaxWindUpSeconds = Bind(config, "Super Jump", "SuperJumpMaxWindUpSeconds", 4f,
                new ConfigDescription("Longest squeeze before the boing, in seconds.",
                    new AcceptableValueRange<float>(0f, 10f)));
            SuperJumpFullChargeMeters = Bind(config, "Super Jump", "SuperJumpFullChargeMeters", 300f,
                new ConfigDescription("Distance for the longest squeeze, up to the jump limit in metres.",
                    new AcceptableValueRange<float>(10f, 2000f)));
            SuperJumpSoundVolume = Bind(config, "Super Jump", "SuperJumpSoundVolume", 0.8f,
                new ConfigDescription("Volume of the boing and the landing thud (0 to 1).",
                    new AcceptableValueRange<float>(0f, 1f)));

            // Wander
            SlimesWander = Bind(config, "Wander", "SlimesWander", true,
                "Grown slimes leave the ship and wander near it on a moon.");
            WanderRangePerSizeStage = Bind(config, "Wander", "WanderRangePerSizeStage", WanderTable.DefaultRange,
                "How far a grown slime may wander from its launch landing spot or the ramp, in metres per size stage. Applies only to an idle slime or one roaming for a job spot; never to a slime travelling to the facility, on a trip or going home.");
            TooBigRoamMetersPerSizeStage = Bind(config, "Wander", "TooBigRoamMetersPerSizeStage", TooBigRoam.DefaultRange,
                "How far from the ship ramp a slime too big for the ship roams while landed, in metres, one entry per size stage. Only the too-big stages are used. A braver slime goes a little farther.");
            LaunchOnLanding = Bind(config, "Wander", "LaunchOnLanding", true,
                "Slimes fly off the ship in an arc when it lands, so they do not need a walk route to the ground. Too-big slimes go at the start of the landing descent. Slimes with a job away from the ship go on the first door opening after each landing (also when the door is already open). When false, slimes use the walk route.");
            LaunchStaggerSeconds = Bind(config, "Wander", "LaunchStaggerSeconds", LaunchStagger.Default,
                new ConfigDescription("Seconds between door-size slimes leaving the ship at landing, nearest the door first. 0 launches them all at once. The whole launch never takes longer than 4 seconds: with many slimes the gap shrinks to fit.",
                    new AcceptableValueRange<float>(LaunchStagger.Min, LaunchStagger.Max)));
            JumpBetweenFloors = Bind(config, "Wander", "JumpBetweenFloors", true,
                "Grown slimes jump up and down between ship floors to clear map spots that fit their size. Turn off for stairs only.");
            FloorJumpAfterSeconds = Bind(config, "Wander", "FloorJumpAfterSeconds", 10f,
                new ConfigDescription("Seconds without progress before a slime jumps from its current spot to clear floor on the other deck.",
                    new AcceptableValueRange<float>(3f, 60f)));
            LadderJumpReachMeters = Bind(config, "Wander", "LadderJumpReachMeters", LadderJump.ReachDefault,
                new ConfigDescription("How far from the foot of a ladder, an off-mesh link or a steep step a slime may start its jump, in metres.",
                    new AcceptableValueRange<float>(LadderJump.ReachMin, LadderJump.ReachMax)));
            LadderJumpMaxRiseMeters = Bind(config, "Wander", "LadderJumpMaxRiseMeters", LadderJump.MaxRiseDefault,
                new ConfigDescription("The most height a slime jumps up or down along its route, in metres.",
                    new AcceptableValueRange<float>(LadderJump.MaxRiseMin, LadderJump.MaxRiseMax)));
            LastResortAfterSeconds = Bind(config, "Wander", "LastResortAfterSeconds", FloorJump.LastResortDefaultSeconds,
                new ConfigDescription("Seconds a slime with a real reason to change floors (leaving, coming home, a job) tries before the last-resort jump. Idle slimes never use it.",
                    new AcceptableValueRange<float>(5f, 300f)));
            HeadHomeTime = Bind(config, "Wander", "HeadHomeTime", HeadHome.DefaultTime,
                "The time of day when every slime outside heads back to the ship, like 9:00 PM or 21:00. Set it before the autopilot ship leaves at midnight.");
            TooBigLandingMeters = Bind(config, "Grown Slime", "TooBigLandingMeters", ConfigRules.LandingMetersDefault,
                new ConfigDescription("How far from the ship's hull a launched too-big slime may land at most, in metres.",
                    new AcceptableValueRange<float>(ConfigRules.LandingMetersMin, ConfigRules.LandingMetersMax)));
            TooBigLaunchMaxMeters = Bind(config, "Landing", "TooBigLaunchMaxMeters", ConfigRules.LaunchMaxWideDefault,
                new ConfigDescription("When there is no room within TooBigLandingMeters, the search for landing spots for too-big slimes widens in steps up to this many metres from the hull. Never less than TooBigLandingMeters. The search also stops at the edge of the moon's walkable ground (the farthest outside AI node plus 10 m) and, with super jump on, at SuperJumpMaxMetersTooBig. The log line names which of the three set the limit.",
                    new AcceptableValueRange<float>(ConfigRules.LaunchMaxWideMin, ConfigRules.LaunchMaxWideMax)));
            WalkMapMaxNodes = Bind(config, "Walk Map", "WalkMapMaxNodes", ConfigRules.WalkMapNodesDefault,
                new ConfigDescription("The most ground and link nodes the landed walk map keeps. Ship floor is never dropped. The nearest ground is kept first. A warning is logged when a moon reaches the cap.",
                    new AcceptableValueRange<int>(ConfigRules.WalkMapNodesMin, ConfigRules.WalkMapNodesMax)));
            WalkMapMaxMeters = Bind(config, "Walk Map", "WalkMapMaxMeters", ConfigRules.WalkMapMetersDefault,
                new ConfigDescription("How far past the ship's hull box the walk map may reach, in metres.",
                    new AcceptableValueRange<float>(ConfigRules.WalkMapMetersMin, ConfigRules.WalkMapMetersMax)));
            WalkMapSliceMs = Bind(config, "Walk Map", "WalkMapSliceMs", ConfigRules.WalkMapSliceMsDefault,
                new ConfigDescription("The most milliseconds per frame that all sliced work shares: the walk map, the ground probe, the landing plan, the roof retry and the face texture upload. Lower is smoother and slower.",
                    new AcceptableValueRange<float>(ConfigRules.WalkMapSliceMsMin, ConfigRules.WalkMapSliceMsMax)));
            WalkMapWaitSeconds = Bind(config, "Walk Map", "WalkMapWaitSeconds", ConfigRules.WalkMapWaitDefault,
                new ConfigDescription("After touchdown, slimes that need the landed walk map wait this many seconds for it, then start with what exists. 0 = never wait.",
                    new AcceptableValueRange<float>(ConfigRules.WalkMapWaitMin, ConfigRules.WalkMapWaitMax)));
            BuildingClearanceMeters = Bind(config, "Grown Slime", "BuildingClearanceMeters", ConfigRules.BuildingClearanceDefault,
                new ConfigDescription("A too-big slime outside keeps its whole body this many metres away from buildings, walls and large props, also ones added by other mods such as the casino. It lands, rests and roams only where it fits, and moves out when it overlaps one.",
                    new AcceptableValueRange<float>(ConfigRules.BuildingClearanceMin, ConfigRules.BuildingClearanceMax)));
            TooBigFloatInOrbit = Bind(config, "Grown Slime", "TooBigFloatInOrbit", true,
                "While the ship is in orbit, a too-big slime floats in space around the ship, keeps apart from the others and never enters the ship. It comes down beside the ship before landing and follows the ship up at take-off. Nothing can hurt it while it floats. When false, a too-big slime rests on the deck in orbit.");
            OrbitHeightSpreadMeters = Bind(config, "Grown Slime", "OrbitHeightSpreadMeters", 10f,
                new ConfigDescription("Each orbit sits up to this many metres above or below the ship's middle height. The orbits use the whole range. 0 puts every slime at one height.",
                    new AcceptableValueRange<float>(0f, 20f)));
            OrbitMinMeters = Bind(config, "Orbit", "OrbitMinMeters", ConfigRules.OrbitMinDefault,
                new ConfigDescription("Inner edge of the band the too-big slimes orbit in, in metres from the ship's middle. Never inside the ship's keep-out.",
                    new AcceptableValueRange<float>(ConfigRules.OrbitMinMin, ConfigRules.OrbitMinMax)));
            OrbitMaxMeters = Bind(config, "Orbit", "OrbitMaxMeters", ConfigRules.OrbitMaxDefault,
                new ConfigDescription("Outer edge of the band, in metres from the ship's middle. It does not grow with the number of slimes: when the shells are full, slimes share a shell and sit evenly round it. Only a band too small for everyone grows, as far as needed, and the log says so.",
                    new AcceptableValueRange<float>(ConfigRules.OrbitMaxMin, ConfigRules.OrbitMaxMax)));
            OrbitTumble = Bind(config, "Orbit", "OrbitTumble", true,
                "A too-big slime on its orbit turns slowly on all three axes, each at its own pace, as if it floats haphazardly through space. It eases in on reaching orbit and eases back upright before it leaves. A view only: the orbit, colliders and hosts are not changed. When false, slimes stay upright.");
            OrbitTumbleSpeed = Bind(config, "Orbit", "OrbitTumbleSpeed", ConfigRules.OrbitTumbleSpeedDefault,
                new ConfigDescription("Multiplies the tumble speed. One turn takes 10 to 40 seconds at 1. 0 keeps the slimes upright.",
                    new AcceptableValueRange<float>(ConfigRules.OrbitTumbleSpeedMin, ConfigRules.OrbitTumbleSpeedMax)));
            TooBigChain = Bind(config, "Grown Slime", "TooBigChain", true,
                "Too-big slimes ride in a chain under the ship. At take-off each one outside flies up and latches on under the hull, one under the other, and the chain sways as the ship climbs. In orbit the links let go from the bottom, a moment apart, and each slime drifts to its own orbit. At landing they gather into the chain again and drop off near the ground. Needs TooBigFloatInOrbit. A view only: the slimes count as with the ship the whole time. When false, they fly to a ring slot at take-off and launch in an arc at landing.");
            ChainMaxPerStrand = Bind(config, "Grown Slime", "ChainMaxPerStrand", ConfigRules.ChainMaxPerStrandDefault,
                new ConfigDescription("No strand of the chain holds more than this many slimes. The number of strands grows as needed (slimes / this, rounded up). Strands hang from points round the hull, away from the ship door, and a second ring starts farther out when the hull edge is full.",
                    new AcceptableValueRange<int>(ConfigRules.ChainMaxPerStrandMin, ConfigRules.ChainMaxPerStrandMax)));
            ChainMaxDepthMeters = Bind(config, "Grown Slime", "ChainMaxDepthMeters", ConfigRules.ChainMaxDepthDefault,
                new ConfigDescription("No slime in the chain hangs with its centre deeper than this many metres below the hull. When big slimes would hang deeper, a strand takes fewer slimes and more strands are used.",
                    new AcceptableValueRange<float>(ConfigRules.ChainMaxDepthMin, ConfigRules.ChainMaxDepthMax)));
            LaunchMinMeters = Bind(config, "Wander", "LaunchMinMeters", ConfigRules.LaunchMinMetersDefault,
                new ConfigDescription("A launched slime lands at least this far from the ship's hull (outer deck and ramp included), in metres.",
                    new AcceptableValueRange<float>(ConfigRules.LaunchMinMetersMin, ConfigRules.LaunchMinMetersMax)));
            LaunchMaxMeters = Bind(config, "Wander", "LaunchMaxMeters", ConfigRules.LaunchMaxMetersDefault,
                new ConfigDescription("A launched door-size slime lands at most this far from the ship's hull, in metres. Each slime lands at its own distance; a big herd spreads out to this limit. It is always at least 1 m more than LaunchMinMeters.",
                    new AcceptableValueRange<float>(ConfigRules.LaunchMaxMetersMin, ConfigRules.LaunchMaxMetersMax)));
            TooBigNearShipMinMeters = Bind(config, "Wander", "TooBigNearShipMinMeters", ConfigRules.NearShipMinMetersDefault,
                new ConfigDescription("A too-big slime that stays near the ship rests at least this far from the hull (outer deck included) to its edge, in metres. A bigger slime stands further back.",
                    new AcceptableValueRange<float>(ConfigRules.NearShipMinMetersMin, ConfigRules.NearShipMinMetersMax)));
            TooBigNearShipMaxMeters = Bind(config, "Wander", "TooBigNearShipMaxMeters", ConfigRules.NearShipMaxMetersDefault,
                new ConfigDescription("A too-big slime that stays near the ship rests at most this far from the hull to its edge, in metres. It is always at least 1 m more than TooBigNearShipMinMeters.",
                    new AcceptableValueRange<float>(ConfigRules.NearShipMaxMetersMin, ConfigRules.NearShipMaxMetersMax)));
            CompanyMoonRangeMultiplier = Bind(config, "Wander", "CompanyMoonRangeMultiplier", SlimeWander.CompanyRangeMultiplierDefault,
                new ConfigDescription("On the Company moon a grown slime's wander range is multiplied by this. The Company moon is safe.",
                    new AcceptableValueRange<float>(ConfigRules.CompanyRangeMultiplierMin, ConfigRules.CompanyRangeMultiplierMax)));
            RetryAfterSeconds = Bind(config, "Wander", "RetryAfterSeconds", Logic.TripRetry.RetryAfterDefault,
                new ConfigDescription("Seconds a slime on a trip that backed off from a monster waits before it checks its route again.", new AcceptableValueRange<float>(1f, 120f)));
            RetryMax = Bind(config, "Wander", "RetryMax", Logic.TripRetry.RetryMaxDefault,
                new ConfigDescription("How many times a slime on a trip checks its route again before it goes home. 0 goes home at once.", new AcceptableValueRange<int>(0, 20)));
            TurnBackDistancePerSizeStage = Bind(config, "Wander", "TurnBackDistancePerSizeStage", WanderTable.DefaultTurnBack,
                "How close a monster may come before an idle wandering slime turns back to the ship, in metres, one entry per size stage. A bigger slime is braver, so it lets a monster come closer. A slime on a job uses BraveOnJobs, KeepClearMeters and FleeMeters.");
            KeepClearMeters = Bind(config, "Wander", "KeepClearMeters", Logic.MonsterDetour.KeepClearDefault,
                new ConfigDescription("A slime on its way to a goal goes around a dangerous monster and keeps this far from it, in metres. With BraveOnJobs on, it passes anyway when no way around exists. With it off, it waits and retries.", new AcceptableValueRange<float>(2f, 50f)));
            FleeMeters = Bind(config, "Wander", "FleeMeters", Logic.MonsterDetour.FleeDefault,
                new ConfigDescription("A dangerous monster this close, or one that chases the slime, makes a slime on a trip flee and give up, in metres. With BraveOnJobs on, a slime on a job ignores this and flees only from a monster that targets it.", new AcceptableValueRange<float>(1f, 30f)));
            MonstersToAlwaysKeepClearOf = Bind(config, "Wander", "MonstersToAlwaysKeepClearOf", SlimeCombat.DefaultAlwaysKeepClear,
                "Monsters, comma-separated, that hurt whatever is near them without targeting it (a Stegosaurus tail-whips, Red Locust Bees sting). Turret is the name for any active turret, and the slime keeps clear of its line of fire. A slime of any size, on a job or roaming, goes around them and keeps AlwaysKeepClearMeters away, targeted or not. It does not turn back or give up its job for them. CreaturesNotHostileToPlayers still wins. A Bee Lover Slime is never kept clear of bees.");
            AlwaysKeepClearMeters = Bind(config, "Wander", "AlwaysKeepClearMeters", Logic.MonsterDetour.AlwaysKeepClearDefault,
                new ConfigDescription("How far a slime keeps from a monster on MonstersToAlwaysKeepClearOf, in metres. If the goal is inside this circle, the slime waits at its edge and retries.", new AcceptableValueRange<float>(2f, 50f)));
            BraveOnJobs = Bind(config, "Wander", "BraveOnJobs", true,
                "A slime on a job (Porter run, Scavenger trip, Scout, Lantern, Rescue, or the way to the facility) is afraid only of a monster that targets it or just hit it. It ignores a monster that has not noticed it, and goes around it when it can. When it flees, it keeps its job and its load, and goes back to the job afterwards. false gives the older behavior: every dangerous monster near makes it wait, turn back or give up.");

            SizeVariation = Bind(config, "Visuals", "SizeVariation", SlimeSize.VariationDefault,
                new ConfigDescription("How far each new slime's size may differ from its stage size, in percent. 0 turns it off. A change does not resize slimes that already exist.",
                    new AcceptableValueRange<int>(SlimeSize.VariationMin, SlimeSize.VariationMax)));

            DanceWithEmotes = Bind(config, "Slimes", "DanceWithEmotes", true,
                "Slimes dance while the player they face does an emote (game emotes and TooManyEmotes).");

            // Danger
            CreaturesNotHostileToPlayers = Bind(config, "Danger", "CreaturesNotHostileToPlayers", SlimeCombat.DefaultNotHostile,
                "Comma-separated names of creatures that do not attack players. The mod treats them as no threat wherever it needs to know that: a slime is not afraid of them, their attacks do no damage to slimes, a Distraction Slime never draws them, and the searchlight never locks on them. The names match the game's enemy name, ignoring case and spaces at the ends.");
            HoardingBugsStealBabies = Bind(config, "Danger", "HoardingBugsStealBabies", true,
                "Hoarding bugs can grab baby slimes like scrap. A baby that starts in a nest always belongs to the hoard. A baby on the ship is safe. A grown slime is never taken.");
            MonsterHitDamage = Bind(config, "Danger", "MonsterHitDamage", 3,
                new ConfigDescription("Damage of a dog bite or a monster attack that asks to kill a slime. Other hits use their own force. Slime health per stage is 4,6,9,12 by default.",
                    new AcceptableValueRange<int>(ConfigRules.MonsterHitDamageMin, ConfigRules.MonsterHitDamageMax)));
            ExplosionDamage = Bind(config, "Danger", "ExplosionDamage", 6,
                new ConfigDescription("Damage of one explosion on a grown or too-big slime inside its damage range: an Old Bird missile, a landmine, lightning, a Boomba. A baby is not hurt. 0 means explosions never hurt slimes.",
                    new AcceptableValueRange<int>(ConfigRules.ExplosionDamageMin, ConfigRules.ExplosionDamageMax)));
            FightBackMinStage = Bind(config, "Danger", "FightBackMinStage", 2,
                new ConfigDescription("Smallest size stage that hits back at a monster. Smaller slimes flee to the ship. Stage 0 is the first grown size.",
                    new AcceptableValueRange<int>(ConfigRules.FightBackStageMin, ConfigRules.FightBackStageMax)));
            FightBackDamage = Bind(config, "Danger", "FightBackDamage", 1,
                new ConfigDescription("Damage of one slime hit on a monster. 0 means slimes never hit back.",
                    new AcceptableValueRange<int>(ConfigRules.FightBackDamageMin, ConfigRules.FightBackDamageMax)));
            FightBackKinds = Bind(config, "Danger", "FightBackKinds", SlimeCombat.DefaultKinds,
                "Slime kinds, comma-separated, that may hit back. Other kinds always flee.");
            DeadSlimeValueShare = Bind(config, "Danger", "DeadSlimeValueShare", 0.8f,
                new ConfigDescription("Share of everything a grown slime was fed that its Dead Slime item is worth. 0 leaves no item.",
                    new AcceptableValueRange<float>(0f, 1f)));

            // Testing
            EnableTestHotkeys = Bind(config, "Testing", "EnableTestHotkeys", false,
                "For testing only. When true, the host can hatch every egg on the ship, grow every slime and spawn a baby slime, or one grown and one too-big slime of every kind, with a key. Leave it off for a normal game.");
            HatchEggsKey = Bind(config, "Testing", "HatchEggsKey", UnityEngine.InputSystem.Key.F9,
                "For testing only. Key that hatches every egg in the ship room at once, whatever its timer. Host only.");
            GrowSlimesKey = Bind(config, "Testing", "GrowSlimesKey", UnityEngine.InputSystem.Key.F10,
                "For testing only. Key that grows every slime one stage, as feeding it to the cost does. Host only.");
            SpawnBabyKey = Bind(config, "Testing", "SpawnBabyKey", UnityEngine.InputSystem.Key.F8,
                "For testing only. Key that spawns one baby slime of a random kind in front of you. Host only.");
            ShowShipExitKey = Bind(config, "Testing", "ShowShipExitKey", UnityEngine.InputSystem.Key.F7,
                "For testing only. Key that shows the ship exit for 20 seconds: markers at the inside point, the threshold and the outside point, and an arrow along the normal. Works on every peer.");
            SpawnAllKindsKey = Bind(config, "Testing", "SpawnAllKindsKey", UnityEngine.InputSystem.Key.F11,
                "For testing only. Key that spawns one grown and one too-big slime of every kind that is on. Host only.");

            HookStageBonus(PriceWeightFactorPerSizeStage, StageBonus.DefaultPriceWeightFactors, 0f, 10f, true);
            HookStageBonus(SlimedBeehiveValuePerSizeStage, StageBonus.DefaultBeehiveValues, ConfigRules.BeehiveValueMin, float.MaxValue, true);
            HookStageBonus(LanternLightMultiplierPerSizeStage, StageBonus.DefaultLanternMultipliers, 0f, float.MaxValue, false);
            HookStageBonus(CookingForageCountPerSizeStage, StageBonus.DefaultForageCounts, 0f, 50f, false);
            HookStageBonus(ScoutSpeedMultiplierPerSizeStage, StageBonus.DefaultScoutSpeedMultipliers, StageBonus.ScoutSpeedMin, float.MaxValue, false);
            HookStageBonus(ForagerCarryCountPerSizeStage, ForageRules.DefaultCarryCounts, 1f, ForageRules.MaxCarry, false);
            HookStageBonus(PorterCarryCountPerSizeStage, PorterRules.DefaultCarryCounts, 1f, PorterRules.MaxCarry, false);
            OnHealthChanged(GrownSlimeHealthPerSizeStage);
            GrownSlimeHealthPerSizeStage.SettingChanged += (_, __) => OnHealthChanged(GrownSlimeHealthPerSizeStage);
            OnStageCostsChanged(StageGrowthCosts);
            StageGrowthCosts.SettingChanged += (_, __) => { OnStageCostsChanged(StageGrowthCosts); CheckKindCosts(); };
            AllSlimesGrowthCost.SettingChanged += (_, __) => CheckKindCosts();
            foreach (var pair in KindCosts())
            {
                pair.Value.Cost.SettingChanged += (_, __) => CheckKindCosts();
                pair.Value.Stages.SettingChanged += (_, __) => CheckKindCosts();
            }
            CheckKindCosts();
            OnStageScalesChanged(SizePerSizeStage);
            SizePerSizeStage.SettingChanged += (_, __) => OnStageScalesChanged(SizePerSizeStage);
            OnHeadHomeChanged(HeadHomeTime);
            HeadHomeTime.SettingChanged += (_, __) => OnHeadHomeChanged(HeadHomeTime);
            OnWanderChanged(WanderRangePerSizeStage);
            OnWanderChanged(TurnBackDistancePerSizeStage);
            OnWanderChanged(TooBigRoamMetersPerSizeStage);
            WanderRangePerSizeStage.SettingChanged += (_, __) => OnWanderChanged(WanderRangePerSizeStage);
            TurnBackDistancePerSizeStage.SettingChanged += (_, __) => OnWanderChanged(TurnBackDistancePerSizeStage);
            TooBigRoamMetersPerSizeStage.SettingChanged += (_, __) => OnWanderChanged(TooBigRoamMetersPerSizeStage);
        }

        private static void OnStageBonusChanged(ConfigEntry<string> entry, string defaultText, float min, float max, bool allowEmpty)
        {
            var v = entry.Value;
            if (allowEmpty && string.IsNullOrWhiteSpace(v)) return;
            if (!StageBonus.IsValid(v, min, max))
            {
                LogValidationError(entry, entry.DefaultValue, $"Expected comma-separated numbers from {min} to {max}");
                entry.Value = (string)entry.DefaultValue;
                return;
            }
            if (StageBonus.IsShort(v, defaultText))
                ModLog.Warn($"{entry.Definition.Section}.{entry.Definition.Key} has fewer entries than size stages. The missing stages use the default values.");
        }

        private void HookStageBonus(ConfigEntry<string> entry, string defaultText, float min, float max, bool allowEmpty)
        {
            OnStageBonusChanged(entry, defaultText, min, max, allowEmpty);
            entry.SettingChanged += (_, __) => OnStageBonusChanged(entry, defaultText, min, max, allowEmpty);
        }

        private static void OnHealthChanged(ConfigEntry<string> entry)
        {
            if (!SlimeHealth.IsValid(entry.Value))
            {
                LogValidationError(entry, entry.DefaultValue, "Expected comma-separated whole numbers above 0");
                entry.Value = (string)entry.DefaultValue;
            }
        }

        private static void OnStageCostsChanged(ConfigEntry<string> entry)
        {
            if (!SizeStages.IsValid(entry.Value))
            {
                LogValidationError(entry, entry.DefaultValue, "Expected comma-separated whole numbers above 0");
                entry.Value = (string)entry.DefaultValue;
            }
        }

        private static void OnStageScalesChanged(ConfigEntry<string> entry)
        {
            if (!SizeStages.IsValidScales(entry.Value))
            {
                LogValidationError(entry, entry.DefaultValue, "Expected comma-separated numbers of 1 or more");
                entry.Value = (string)entry.DefaultValue;
                return;
            }
            int stages = SizeStages.MaxStage(SizeStages.ParseCosts(GoodForBusinessPlugin.ModConfig?.StageGrowthCosts?.Value)) + 1;
            var parsed = SizeStages.ParseScales(entry.Value);
            if (!SizeStages.IsIncreasing(entry.Value) || parsed.Length < stages)
                ModLog.Warn("SizePerSizeStage must have one rising entry per size stage (" + stages
                    + "). It is lifted to: " + string.Join(",", System.Linq.Enumerable.Select(SizeStages.Effective(parsed, stages - 1), f => f.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture))));
        }

        private static void OnHeadHomeChanged(ConfigEntry<string> entry)
        {
            if (HeadHome.ParseClock(entry.Value) >= 0) return;
            LogValidationError(entry, entry.DefaultValue, "Expected a time like 9:00 PM or 21:00");
            entry.Value = (string)entry.DefaultValue;
        }

        private static void OnWanderChanged(ConfigEntry<string> entry)
        {
            if (!WanderTable.IsValid(entry.Value))
            {
                LogValidationError(entry, entry.DefaultValue, "Expected comma-separated numbers of 0 or more");
                entry.Value = (string)entry.DefaultValue;
            }
        }

        private static void LogValidationError<T>(ConfigEntry<T> entry, object defaultValue, string reason)
        {
            ModLog.Error($"Config validation failed for {entry.Definition.Section}.{entry.Definition.Key}: {reason}. Resetting to default: {defaultValue}");
        }
    }
}