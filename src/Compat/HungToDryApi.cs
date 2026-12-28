using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GameNetcodeStuff;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// The public API of Hung to Dry (HungToDry.HungToDryAPI), by reflection only. There is no compile-time reference,
    /// so this mod loads and runs without it. Only the documented public static calls are used. If any lookup fails,
    /// one warning is logged and the Rescue Slime stops using the mod.
    /// </summary>
    internal static class HungToDryApi
    {
        private const string TypeName = "HungToDry.HungToDryAPI";
        private static bool _tried;
        private static bool _broken;
        private static MethodInfo? _wrapped, _hung, _ground, _buried, _dormant, _cocoon, _cut, _list;

        /// <summary>True when the mod is loaded and every call we need was found.</summary>
        public static bool Available
        {
            get
            {
                if (_broken || !HungToDry.Loaded) return false;
                if (!_tried) Bind();
                return !_broken;
            }
        }

        private static void Bind()
        {
            _tried = true;
            try
            {
                var type = Reflect.FindType("HungToDry", TypeName);
                if (type == null) throw new MissingMemberException(TypeName);
                var flags = BindingFlags.Public | BindingFlags.Static;
                _wrapped = Need(type, "IsWrapped", flags);
                _hung = Need(type, "IsHung", flags);
                _ground = Need(type, "IsOnGround", flags);
                _buried = Need(type, "IsBuried", flags);
                _dormant = Need(type, "IsDormant", flags);
                _cocoon = Need(type, "GetCocoonPosition", flags);
                _cut = Need(type, "CutDown", flags);
                _list = Need(type, "GetWrappedPlayers", flags);
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Rescue Slimes can cut down players wrapped by Hung to Dry.");
                GoodForBusiness.Slimes.RescueWatch.LogVersion(type);
            }
            catch (Exception e)
            {
                Break($"{e.GetType().Name}: {e.Message}");
            }
        }

        private static MethodInfo Need(Type type, string name, BindingFlags flags)
            => type.GetMethod(name, flags) ?? throw new MissingMethodException(TypeName, name);

        private static void Break(string why)
        {
            if (_broken) return;
            _broken = true;
            GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Rescue Slime is off: {why}. Hung to Dry is left alone.");
        }

        private static bool Flag(MethodInfo? m, PlayerControllerB p)
        {
            if (m == null || p == null) return false;
            try { return m.Invoke(null, new object[] { p }) is bool b && b; }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); return false; }
        }

        public static bool IsWrapped(PlayerControllerB p) => Available && Flag(_wrapped, p);
        public static bool IsHung(PlayerControllerB p) => Available && Flag(_hung, p);
        public static bool IsOnGround(PlayerControllerB p) => Available && Flag(_ground, p);
        public static bool IsBuried(PlayerControllerB p) => Available && Flag(_buried, p);
        public static bool IsDormant(PlayerControllerB p) => Available && Flag(_dormant, p);

        public static Vector3? CocoonPosition(PlayerControllerB p)
        {
            if (!Available || p == null) return null;
            try { return _cocoon!.Invoke(null, new object[] { p }) as Vector3?; }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); return null; }
        }

        /// <summary>Fills <paramref name="into"/> with the wrapped players. Returns false when the API is not usable.</summary>
        public static bool TryGetWrapped(List<PlayerControllerB> into)
        {
            into.Clear();
            if (!Available) return false;
            try
            {
                if (_list!.Invoke(null, null) is IEnumerable list)
                    foreach (var o in list)
                        if (o is PlayerControllerB p && p != null) into.Add(p);
                return true;
            }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); return false; }
        }

        /// <summary>Host only. Asks the mod to free the player. True means the mod sent it.</summary>
        public static bool CutDown(PlayerControllerB p)
        {
            if (!Available || p == null) return false;
            try { return _cut!.Invoke(null, new object[] { p }) is bool b && b; }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); return false; }
        }
    }
}
