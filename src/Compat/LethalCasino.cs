using System;
using System.Collections;
using GameNetcodeStuff;
using GoodForBusiness.Logic.SoftMods;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to Lethal Casino (mrgrm7). Everything is by reflection: no compile-time reference, so this mod loads
    /// and runs without it. The casino's chips are the network prefab "ChipBag" in LethalCasino.Plugin.Prefabs.
    /// Every failure returns null or false and never throws.
    /// </summary>
    internal static class LethalCasino
    {
        public const string Guid = "mrgrm7.LethalCasino";
        public const string PluginTypeName = "LethalCasino.Plugin";
        public const string ScrapControllerTypeName = "LethalCasino.Custom.CustomScrapController";
        public const string ChipKey = "ChipBag";

        private static GameObject? _chip;
        private static bool _looked;
        private static Type? _controller;
        private static bool _controllerLooked;

        internal static readonly SoftLink Link = SoftMods.For(ModSpecs.LethalCasino);
        public static bool Loaded => Link.Ready;

        private static Type? FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var t = asm.GetType(fullName, false);
                    if (t != null) return t;
                }
                catch (Exception) { /* a dynamic assembly may refuse */ }
            }
            return null;
        }

        public const string PlayerControllerTypeName = "LethalCasino.Custom.CustomPlayerController";
        private static bool _luckOff;
        private static readonly System.Collections.Generic.Dictionary<int, Component> LuckComps = new System.Collections.Generic.Dictionary<int, Component>();

        /// <summary>True when the casino's luck field was found and has not failed. False turns only the lucky charm off.</summary>
        public static bool LuckReady => Loaded && !_luckOff && Link.TypeOf(PlayerControllerTypeName) != null
            && Link.Member(PlayerControllerTypeName, "luckiness") is System.Reflection.FieldInfo { FieldType: var ft } && ft == typeof(float);

        private static void Off(string what, Exception e)
        {
            if (_luckOff) return;
            _luckOff = true;
            ModLog.Warn($"Lethal Casino luck: {what} failed ({e.GetType().Name}: {e.Message}). The lucky charm is off; chips and reactions still work.");
        }

        private static bool LuckField(PlayerControllerB? player, out System.Reflection.FieldInfo field, out Component comp)
        {
            field = null!; comp = null!;
            if (player == null || !LuckReady) return false;
            var type = Link.TypeOf(PlayerControllerTypeName)!;
            field = (System.Reflection.FieldInfo)Link.Member(PlayerControllerTypeName, "luckiness")!;
            int id = player.GetInstanceID();
            if (!LuckComps.TryGetValue(id, out var c) || c == null)
            {
                c = player.GetComponent(type);
                if (c == null) return false;
                LuckComps[id] = c;
            }
            comp = c;
            return true;
        }

        /// <summary>Reads the casino's luck (0 to 1) of a player on this peer. False when the casino or the field is missing.</summary>
        public static bool TryGetLuck(PlayerControllerB? player, out float luck)
        {
            luck = 0f;
            try
            {
                if (!LuckField(player, out var f, out var c)) return false;
                luck = (float)f.GetValue(c);
                return true;
            }
            catch (Exception e) { Off("reading", e); return false; }
        }

        /// <summary>Writes the casino's luck of a player on this peer. False when the casino or the field is missing.</summary>
        public static bool TrySetLuck(PlayerControllerB? player, float luck)
        {
            try
            {
                if (!LuckField(player, out var f, out var c)) return false;
                f.SetValue(c, luck);
                return true;
            }
            catch (Exception e) { Off("writing", e); return false; }
        }

        /// <summary>The casino's chip bag prefab, or null. It must hold a GrabbableObject and a NetworkObject.</summary>
        public static GameObject? ChipPrefab()
        {
            if (_chip != null) return _chip;
            if (!Loaded) return null;
            try
            {
                var plugin = FindType(PluginTypeName);
                var prefabs = plugin?.GetField("Prefabs", Reflect.All)?.GetValue(null) ?? plugin?.GetProperty("Prefabs", Reflect.All)?.GetValue(null);
                if (prefabs is IDictionary dict && dict.Contains(ChipKey) && dict[ChipKey] is GameObject go && go != null
                    && go.GetComponent<GrabbableObject>() != null && go.GetComponent<Unity.Netcode.NetworkObject>() != null)
                    _chip = go;
            }
            catch (Exception e)
            {
                _looked = true;
                Link.Fail($"reading the chips failed ({e.GetType().Name}: {e.Message})");
            }
            _looked = _chip != null || _looked;
            return _chip;
        }

        /// <summary>
        /// Makes a chip bag behave like one from the ATM: it vanishes at value 0. Adds the casino's scrap controller when it is missing,
        /// then sets destroyOnZeroValue. False when anything is missing.
        /// </summary>
        public static bool MarkChip(GrabbableObject? item)
        {
            if (item == null || !Loaded) return false;
            try
            {
                if (!_controllerLooked)
                {
                    _controllerLooked = true;
                    _controller = FindType(ScrapControllerTypeName);
                }
                if (_controller == null) return false;
                var comp = item.GetComponent(_controller) ?? item.gameObject.AddComponent(_controller);
                var field = _controller.GetField("destroyOnZeroValue", Reflect.All);
                if (comp == null || field == null || field.FieldType != typeof(bool)) return false;
                field.SetValue(comp, true);
                return true;
            }
            catch (Exception e)
            {
                Link.Fail($"marking a chip failed ({e.GetType().Name}: {e.Message})");
                return false;
            }
        }
    }
}
