using System.Collections.Generic;
using static GoodForBusiness.Logic.SoftMods.MemberKind;

namespace GoodForBusiness.Logic.SoftMods
{
    /// <summary>
    /// One spec per optional mod: the names this mod reads. The Compat files read through these links, and the tests
    /// build fake types from the same list, so a name cannot drift between the code and the test.
    /// </summary>
    public static class ModSpecs
    {
        private static MemberSpec F(string n, bool opt = false) => new MemberSpec(n, Field, opt);
        private static MemberSpec P(string n, bool opt = false) => new MemberSpec(n, Property, opt);
        private static MemberSpec FP(string n, bool opt = false) => new MemberSpec(n, FieldOrProperty, opt);
        private static MemberSpec M(string n, bool opt = false, string? param = null) => new MemberSpec(n, Method, opt, param);

        public const string GorillaType = "Gorilla.src.GorillaAI";
        public const string RaptorType = "JPOGRaptor.JPOGRaptorAI";

        public static readonly ModSpec Gorilla = new ModSpec("bcs4313_Gorilla", "Lethal Gorilla", "gorilla targeting",
            "Distraction Slimes treat gorillas like any other monster.",
            new TypeSpec(GorillaType, null, false, M("EnterEnemyAggro", false, "EnemyAI"), F("enemyAggroTarget"), F("anger"), F("grappling"),
                F("treeHopActive"), F("isFriendly"), F("allyAlertRange", true)));

        public static readonly ModSpec Raptor = new ModSpec("JPOGRaptor", "JPOG Raptor", "raptor redirect",
            "Distraction Slimes treat raptors like any other monster.",
            new TypeSpec(RaptorType, null, false, M("DoAIInterval"), F("respondingToHelpCall"), F("noisePositionGuess"), F("helpCallMoveStartTime"), M("StateSwitchHelper", true)));

        public static readonly ModSpec FairAi = new ModSpec("GoldenKitten.FairAI", "FairAI", "ignoring FairAI quicksand",
            "Slimes can sink in FairAI quicksand.",
            new TypeSpec("FairAI.Patches.QuickSandPatch", "FairAI", false, M("SetSinking")));

        public static readonly ModSpec HungToDry = new ModSpec("Militus.HungToDry", "Hung to Dry", "Rescue Slimes",
            "The Rescue Slime and the silk bundle are not added.",
            new TypeSpec("HungToDry.HungToDryAPI", "HungToDry", false, M("IsWrapped"), M("IsHung"), M("IsOnGround"), M("IsBuried"), M("IsDormant"),
                M("GetCocoonPosition"), M("CutDown"), M("GetWrappedPlayers")));

        public static readonly ModSpec TooManyEmotes = new ModSpec("FlipMods.TooManyEmotes", "TooManyEmotes", "emote detection",
            "Slimes do not join a player's emote.",
            new TypeSpec("EmoteControllerPlayer", "TooManyEmotes", false, F("allPlayerEmoteControllers"), FP("isPerformingEmote")));

        public static readonly ModSpec SelfSortingStorage = new ModSpec("zigzag.SelfSortingStorage", "Self Sorting Storage", "storing items in the storage unit",
            "Carried items drop on the floor.",
            new TypeSpec("SelfSortingStorage.Cupboard.SmartCupboard", "SelfSortingStorage", false, F("memory"), F("placePositions"), F("triggerScript"), F("placedItems"),
                M("SpawnItem"), M("SetSizeClientRpc"), M("PlayDropSFXClientRpc"), M("UpdateNetworkQuantityClientRpc", true), M("UpdateDisplayedQuantityClientRpc", true), F("quantitiesTexts", true)),
            new TypeSpec("SelfSortingStorage.Cupboard.SmartMemory", "SelfSortingStorage", false, F("ItemList"), F("IgnoreSpaces"), F("Size"), M("StoreData"), M("IsFull")),
            new TypeSpec("SelfSortingStorage.Plugin", "SelfSortingStorage", true));

        public static readonly ModSpec InteractiveTerminal = new ModSpec("WhiteSpike.InteractiveTerminalAPI", "Interactive Terminal API", "the interactive slime list",
            "The plain terminal page is used.");

        public static readonly ModSpec LethalLevelLoader = new ModSpec("imabatby.lethallevelloader", "LethalLevelLoader", "LethalLevelLoader food tags",
            "Food tags are not read; item names decide what slimes eat.",
            new TypeSpec("LethalLevelLoader.PatchedContent", "LethalLevelLoader", false, FP("ExtendedItems")));

        public static readonly ModSpec DawnLib = new ModSpec("com.github.teamxiaolan.dawnlib", "DawnLib", "DawnLib food tags",
            "Food tags are not read; item names decide what slimes eat.",
            new TypeSpec("Dawn.ItemExtensions", null, false, M("GetDawnInfo")));

        public static readonly ModSpec LethalCasino = new ModSpec("mrgrm7.LethalCasino", "Lethal Casino", "Casino Slimes",
            "No Casino Slime, no lucky chip, no casino reactions.",
            new TypeSpec("LethalCasino.Plugin", null, false, FP("Prefabs", true)),
            new TypeSpec("LethalCasino.Custom.CustomScrapController", null, true, F("destroyOnZeroValue", true)),
            new TypeSpec("LethalCasino.Custom.CasinoBuilding", null, true),
            new TypeSpec("LethalCasino.Custom.SlotMachine", null, true),
            new TypeSpec("LethalCasino.Custom.Blackjack", null, true),
            new TypeSpec("LethalCasino.Custom.Roulette", null, true),
            new TypeSpec("LethalCasino.Custom.TheWheel", null, true));

        public static readonly ModSpec CasinoPlus = new ModSpec("LittleMarkoG.LethalCasinoPlus", "Lethal Casino Plus", "reading Casino Plus games",
            "Casino Slimes react to the Lethal Casino games only.",
            new TypeSpec("LethalCasinoPlus.Plugin", null, false, F("Instance"), F("State"), F("World", true)));

        public static readonly ModSpec SellBodies = new ModSpec("Entity378.sellbodies", "Sell Bodies", "hauling monster bodies",
            "Scavenger Slimes do not haul monster bodies.",
            new TypeSpec("SellBodies.Monos.BodySyncer", "SellBodies", false));

        public static readonly ModSpec FarmAndCook = new ModSpec("MelanieMelicious.FarmAndCook", "Farm and Cook", "the Cooking Slime's recipes",
            "The Cooking Slime does no cooking.",
            new TypeSpec("MelMelCraft.Ingredient", "MelanieMeliciousCraft", false, F("ingredient"), F("tool", true)),
            new TypeSpec("MelanieMeliciousCooked.Plugin", "MelanieMeliciousCooked", true, F("crockpot", true), F("oven", true), F("grill", true)));

        public static readonly ModSpec RandomDelivery = new ModSpec("Timofey.RandomDelivery", "RandomDelivery", "reading RandomDelivery traps",
            "The Porter Slime finds traps by a turret or landmine near a delivered item.",
            new TypeSpec("RandomDelivery.DeliveryTracker", "RandomDelivery", true, F("_traps", true)));

        public static readonly ModSpec ShoppingCart = new ModSpec("com.github.WhiteSpike.ShoppingCart", "Shopping Cart", "the shopping cart link",
            "Slimes do not use shopping carts.",
            new TypeSpec("CustomItemBehaviourLibrary.AbstractItems.ContainerBehaviour", "CustomItemBehaviourLibrary", false,
                F("restriction"), F("maximumAmountItems"), M("GetCurrentAmountItems"), F("maximumWeightAllowed", true), F("weightReduceMultiplier", true),
                M("GetTotalWeight", true), M("DecrementStoredItems", true)));

        public static readonly IReadOnlyList<ModSpec> All = new[]
        {
            Gorilla, Raptor, FairAi, HungToDry, TooManyEmotes, SelfSortingStorage, InteractiveTerminal, LethalLevelLoader, DawnLib,
            LethalCasino, CasinoPlus, SellBodies, FarmAndCook, RandomDelivery, ShoppingCart,
        };
    }
}
