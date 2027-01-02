using System;
using System.Reflection;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// The vanilla baby Maneater, found by name. No compile-time reference to its types exists, so a game update that
    /// renames them turns the feature off with one log line.
    /// </summary>
    internal static class VanillaManeater
    {
        private static Type? _propType, _enemyType;
        private static FieldInfo? _enemyField, _transformField;
        private static readonly ManeaterBinding Binding = new ManeaterBinding(Has, ModLog.Warn);

        private static bool Has(string member)
        {
            try
            {
                switch (member)
                {
                    case ManeaterMeal.PropType: _propType = Reflect.FindType("Assembly-CSharp", ManeaterMeal.PropType); return _propType != null;
                    case ManeaterMeal.EnemyType: _enemyType = Reflect.FindType("Assembly-CSharp", ManeaterMeal.EnemyType); return _enemyType != null;
                    case ManeaterMeal.PropType + "." + ManeaterMeal.PropField:
                        _enemyField = _propType?.GetField(ManeaterMeal.PropField, Reflect.All); return _enemyField != null;
                    case ManeaterMeal.EnemyType + "." + ManeaterMeal.TransformField:
                        _transformField = _enemyType?.GetField(ManeaterMeal.TransformField, Reflect.All); return _transformField != null;
                }
            }
            catch (Exception e) { _propType = null; ModLog.WarnEvery("Maneater lookup failed: " + e.Message); }
            return false;
        }

        public static bool Available => Binding.Available;

        /// <summary>True for the exact vanilla carry prop.</summary>
        public static bool IsProp(GrabbableObject? item)
            => item != null && Available && ManeaterMeal.IsVanillaProp(item.GetType(), _propType);

        /// <summary>Reads the enemy behind a vanilla carry prop and whether it is in its transform animation.</summary>
        public static bool TryRead(GrabbableObject item, out EnemyAI enemy, out bool transforming)
        {
            enemy = null!;
            transforming = false;
            try
            {
                if (!IsProp(item)) return false;
                var e = _enemyField!.GetValue(item) as EnemyAI;
                if (e == null) return false;
                enemy = e;
                transforming = _transformField!.GetValue(e) is bool b && b;
                return true;
            }
            catch (Exception ex) { ModFault.Report("VanillaManeater.TryRead", ex); return false; }
        }
    }
}
