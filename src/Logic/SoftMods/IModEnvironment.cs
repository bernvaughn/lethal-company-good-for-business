using System;

namespace GoodForBusiness.Logic.SoftMods
{
    /// <summary>What a soft link needs to know about the running game. The game passes the BepInEx Chainloader; tests pass a fake.</summary>
    public interface IModEnvironment
    {
        /// <summary>True when the plugin with this GUID is loaded. The version is its plugin version.</summary>
        bool TryGetPlugin(string guid, out string version);

        /// <summary>Finds a type by full name, or null. The assembly name may be null (search every assembly).</summary>
        Type? FindType(string fullName, string? assembly);
    }

    public enum SoftLogLevel { Info, Warning, Debug }
}
