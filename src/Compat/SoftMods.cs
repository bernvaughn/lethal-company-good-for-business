using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using BepInEx.Logging;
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
            var log = GoodForBusinessPlugin.Log;
            if (log == null) return;
            if (level == SoftLogLevel.Warning) log.LogWarning("[GoodForBusiness] " + text);
            else log.LogInfo("[GoodForBusiness] " + text);
        }

        /// <summary>Plugin Awake: resolve every optional mod now, so each one logs its one line at start.</summary>
        public static void InitAll()
        {
            foreach (var l in Links.Values) l.Resolve();
        }
    }
}
