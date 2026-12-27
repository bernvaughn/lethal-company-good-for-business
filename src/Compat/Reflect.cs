using System;
using System.Linq;
using System.Reflection;

namespace GoodForBusiness.Compat
{
    internal static class Reflect
    {
        public const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static Type? FindType(string assemblyName, string typeName)
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == assemblyName);
            return asm?.GetType(typeName, false);
        }

        /// <summary>Finds a type by full name in any loaded assembly, or null. A dynamic assembly that refuses is skipped.</summary>
        public static Type? FindTypeAnywhere(string fullName)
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

        public static object? Get(object target, string name)
        {
            var t = target.GetType();
            var p = t.GetProperty(name, All);
            if (p != null) return p.GetValue(target);
            var f = t.GetField(name, All);
            return f?.GetValue(target);
        }
    }
}
