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
        private const string TarantulaTypeName = TypeName + "+Tarantula";
        private static bool _tried;
        private static bool _broken;
        private static MethodInfo? _wrapped, _hung, _ground, _buried, _dormant, _cocoon, _cut, _list;
        /// <summary>Optional: null with a Hung to Dry that has no tarantula calls.</summary>
        private static MethodInfo? _venom, _captor, _letGo;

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
                var type = HungToDry.Link.TypeOf(TypeName);
                if (type == null) throw new MissingMemberException(TypeName);
                _wrapped = Need("IsWrapped");
                _hung = Need("IsHung");
                _ground = Need("IsOnGround");
                _buried = Need("IsBuried");
                _dormant = Need("IsDormant");
                _cocoon = Need("GetCocoonPosition");
                _cut = Need("CutDown");
                _list = Need("GetWrappedPlayers");
                _venom = Maybe("GetVenomState");
                _captor = Maybe("GetCaptor");
                _letGo = Maybe("LetGo");
                GoodForBusiness.Slimes.RescueWatch.LogVersion(type);
            }
            catch (Exception e)
            {
                Break($"{e.GetType().Name}: {e.Message}");
            }
        }

        private static MethodInfo Need(string name)
            => HungToDry.Link.Member(TypeName, name) as MethodInfo ?? throw new MissingMethodException(TypeName, name);

        private static MethodInfo? Maybe(string name) => HungToDry.Link.Member(TarantulaTypeName, name) as MethodInfo;

        private static void Break(string why)
        {
            if (_broken) return;
            _broken = true;
            HungToDry.Link.Fail(why + ". Hung to Dry is left alone");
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

        /// <summary>The tarantula bite state by name ("Collapsed", "HeldAtBurrow", "LetGo"...), or null without the tarantula calls.</summary>
        public static string? VenomState(PlayerControllerB p)
        {
            if (!Available || _venom == null || p == null) return null;
            try { return _venom.Invoke(null, new object[] { p })?.ToString(); }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); return null; }
        }

        /// <summary>A tarantula has the player in its jaws (dragging or holding them).</summary>
        public static bool InTarantulaJaws(PlayerControllerB p)
        {
            if (!Available || _captor == null || p == null) return false;
            try { return _captor.Invoke(null, new object[] { p }) is UnityEngine.Object o && o != null; }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); return false; }
        }

        /// <summary>Host only. The tarantula that bit the player drops them and backs off. Does nothing when none has them.</summary>
        public static void TarantulaLetGo(PlayerControllerB p)
        {
            if (!Available || _letGo == null || p == null) return;
            try { _letGo.Invoke(null, new object[] { p }); }
            catch (Exception e) { Break($"{e.GetType().Name}: {e.Message}"); }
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
