using System;
using System.Collections;
using System.Reflection;
using GoodForBusiness.Logic;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using GoodForBusiness.Logic.SoftMods;

namespace GoodForBusiness.Compat
{
    /// <summary>The real game's view of the other mods, from the BepInEx Chainloader.</summary>
    internal sealed class ChainloaderEnvironment : IModEnvironment
    {
        public bool TryGetPlugin(string guid, out string version)
        {
            if (Chainloader.PluginInfos.TryGetValue(guid, out var info))
            {
                version = info.Metadata.Version.ToString();
                return true;
            }
            version = "";
            return false;
        }

        public Type? FindType(string fullName, string? assembly)
        {
            if (assembly == null) return Reflect.FindTypeAnywhere(fullName);
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == assembly);
            if (asm == null) return null;
            try
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
                // A bare name: the type in that assembly with this name, whatever its namespace.
                return fullName.IndexOf('.') < 0 ? asm.GetTypes().FirstOrDefault(x => x.Name == fullName) : null;
            }
            catch (System.Reflection.ReflectionTypeLoadException e) { return e.Types.FirstOrDefault(x => x != null && (x.FullName == fullName || x.Name == fullName)); }
        }
    }

    /// <summary>One SoftLink per optional mod. Every Compat file reads its mod through its link here.</summary>
    internal static class SoftMods
    {
        private static readonly IModEnvironment Env = new ChainloaderEnvironment();
        private static readonly Dictionary<string, SoftLink> Links = ModSpecs.All.ToDictionary(s => s.Guid, s => new SoftLink(s, Env, Log));

        public static SoftLink For(ModSpec spec) => Links[spec.Guid];

        private static void Log(SoftLogLevel level, string text)
        {
            if (level == SoftLogLevel.Warning) ModLog.Warn(text);
            else if (level == SoftLogLevel.Info) ModLog.Info(text);
            else ModLog.Debug(text);
        }

        private static bool _checked;

        // StartOfRound.Start is the first lobby with item prefabs and levels. No players need to be trapped or emoting.
        public static void SelfCheck(StartOfRound round)
        {
            if (_checked) return;
            _checked = true;
            var items = round.allItemsList?.itemsList ?? new List<Item>();

            For(ModSpecs.FarmAndCook).Check("Crockpot recipes", () => FarmAndCook.Recipes?.Count ?? 0,
                () => $"{items.Count(i => i != null && FarmAndCook.IdsOf(i).Length > 0)} ingredient items");
            For(ModSpecs.HungToDry).Check("rescue API methods", () => HungToDryApi.Available ? Bound(ModSpecs.HungToDry) : 0);
            For(ModSpecs.LethalCasino).Check("casino game types", () => LethalCasinoGames.GameTypes,
                () => $"{(StaticValue(ModSpecs.LethalCasino, "Prefabs") as IDictionary)?.Count ?? 0} prefabs");
            For(ModSpecs.CasinoPlus).Check("game groups in Plugin.Instance.State", LethalCasinoPlusGames.ReadableGames);
            For(ModSpecs.SellBodies).Check("body items", () => Prefabs(items, ModSpecs.SellBodies));
            For(ModSpecs.RandomDelivery).Check("trap lists (DeliveryTracker._traps)", () =>
                StaticValue(ModSpecs.RandomDelivery, "_traps") is IEnumerable ? 1 : 0);
            For(ModSpecs.ShoppingCart).Check("cart prefabs", () => ShoppingCart.Usable
                ? Prefabs(items.Where(i => i != null && string.Equals(i.itemName, PorterRules.CartName, StringComparison.OrdinalIgnoreCase)), ModSpecs.ShoppingCart) : 0);
            For(ModSpecs.Gorilla).Check("gorilla enemy prefabs", () => Enemies(round, ModSpecs.Gorilla));
            For(ModSpecs.Raptor).Check("raptor enemy prefabs", () => Enemies(round, ModSpecs.Raptor));
            For(ModSpecs.InteractiveTerminal).Check("registered slime lists", () => InteractiveTerminalBridge.AppRegistered ? 1 : 0);
            For(ModSpecs.FairAi).Check("quicksand hooks", () => FairAiQuicksand.Patched ? 1 : 0);
            For(ModSpecs.LethalLevelLoader).Check("extended items", () =>
                (StaticValue(ModSpecs.LethalLevelLoader, "ExtendedItems") as ICollection)?.Count ?? 0);
            For(ModSpecs.DawnLib).Check("items with Dawn info", () =>
            {
                var get = For(ModSpecs.DawnLib).Member("Dawn.ItemExtensions", "GetDawnInfo") as MethodInfo;
                return items.Count(i => i != null && get?.Invoke(null, new object[] { i }) != null);
            });
        }

        private static bool _checkedPlayers;

        /// <summary>
        /// TooManyEmotes adds a controller per player in PlayerControllerB.Start, after StartOfRound.Start. Run once, when the local
        /// player is ready. Warn only when players exist and no controller was read.
        /// </summary>
        public static void SelfCheckPlayers(StartOfRound round)
        {
            if (_checkedPlayers) return;
            int players = round.allPlayerScripts == null ? 0 : round.allPlayerScripts.Count(p => p != null);
            if (players == 0) { ModLog.Debug("Emote self-check skipped: no players yet."); return; }
            _checkedPlayers = true;
            For(ModSpecs.TooManyEmotes).Check("player emote controllers", () =>
                (StaticValue(ModSpecs.TooManyEmotes, "allPlayerEmoteControllers") as IDictionary)?.Count ?? 0,
                () => $"{players} players");
        }

        private static object? StaticValue(ModSpec spec, string name)
        {
            var member = For(spec).Member(spec.Types[0].FullName, name);
            if (member is PropertyInfo p) return p.GetValue(null);
            return (member as FieldInfo)?.GetValue(null);
        }

        private static int Bound(ModSpec spec)
            => spec.Types.Sum(t => t.Members.Count(m => For(spec).Member(t.FullName, m.Name) != null));

        private static int Prefabs(IEnumerable<Item> items, ModSpec spec)
        {
            var type = For(spec).TypeOf(spec.Types[0].FullName);
            return type == null ? 0 : items.Count(i => i != null && i.spawnPrefab != null && i.spawnPrefab.GetComponent(type) != null);
        }

        private static int Enemies(StartOfRound round, ModSpec spec)
        {
            var type = For(spec).TypeOf(spec.Types[0].FullName);
            var found = new HashSet<EnemyType>();
            if (type == null || round.levels == null) return 0;
            foreach (var level in round.levels)
            {
                if (level == null) continue;
                foreach (var list in new[] { level.Enemies, level.OutsideEnemies, level.DaytimeEnemies })
                {
                    if (list == null) continue;
                    foreach (var spawn in list)
                    {
                        var enemy = spawn?.enemyType;
                        if (enemy != null && enemy.enemyPrefab != null && enemy.enemyPrefab.GetComponent(type) != null)
                            found.Add(enemy);
                    }
                }
            }
            return found.Count;
        }

        /// <summary>Plugin Awake: resolve every optional mod now, so each one logs its one line at start.</summary>
        public static void InitAll()
        {
            foreach (var l in Links.Values) l.Resolve();
        }
    }
}
