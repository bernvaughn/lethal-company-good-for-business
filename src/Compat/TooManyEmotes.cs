using System;
using GoodForBusiness.Logic.SoftMods;
using System.Collections;
using System.Linq;
using System.Reflection;
using GameNetcodeStuff;

namespace GoodForBusiness.Compat
{
    /// <summary>Soft check for TooManyEmotes. Reflection only, so there is no hard dependency. Any failure turns it off.</summary>
    internal static class TooManyEmotes
    {
        public const string Guid = "FlipMods.TooManyEmotes";
        private static bool _resolved, _broken;
        private static IDictionary? _controllers;
        private static FieldInfo? _controllersField;
        private static MemberInfo? _isEmoting;

        private static readonly SoftLink Link = SoftMods.For(ModSpecs.TooManyEmotes);
        public static bool Loaded => Link.Ready;

        public static bool IsEmoting(PlayerControllerB player)
        {
            if (!Loaded || _broken || player == null) return false;
            try
            {
                if (!_resolved) Resolve();
                if (_broken || _controllersField == null || _isEmoting == null) return false;
                var dict = _controllersField.GetValue(null) as IDictionary;
                if (dict == null || !dict.Contains(player)) return false;
                var controller = dict[player];
                return controller != null && ReadBool(_isEmoting, controller);
            }
            catch (Exception e)
            {
                Break("lookup failed: " + e.Message);
                return false;
            }
        }

        private static void Resolve()
        {
            _resolved = true;
            _controllersField = Link.Member("EmoteControllerPlayer", "allPlayerEmoteControllers") as FieldInfo;
            _isEmoting = Link.Member("EmoteControllerPlayer", "isPerformingEmote");
            if (_controllersField == null || _isEmoting == null) Break("EmoteControllerPlayer.allPlayerEmoteControllers / isPerformingEmote not found");
        }

        /// <summary>Find a field or property by name on the type or any base type (isPerformingEmote lives on EmoteController, as a field).</summary>
        private static MemberInfo? FindMember(Type? type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Reflect.All | BindingFlags.DeclaredOnly);
                if (f != null) return f;
                var p = t.GetProperty(name, Reflect.All | BindingFlags.DeclaredOnly);
                if (p != null) return p;
            }
            return null;
        }

        private static bool ReadBool(MemberInfo member, object target)
        {
            object? v = member is FieldInfo f ? f.GetValue(target) : ((PropertyInfo)member).GetValue(target);
            return v is true;
        }

        private static void Break(string why)
        {
            if (_broken) return;
            _broken = true;
            Link.Fail(why);
        }
    }
}
