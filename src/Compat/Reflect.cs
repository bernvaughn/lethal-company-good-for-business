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
