using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Configuration
{
    /// <summary>
    /// The host's values for this session, kept in memory on a client only. A read through Get uses the host's
    /// value for a listed setting. Nothing here changes a config entry or the config file.
    /// </summary>
    internal static class SessionSettings
    {
        private static Dictionary<string, string> _host = new Dictionary<string, string>();

        /// <summary>Raised after Apply or Clear so caches built from settings can reset.</summary>
        public static event Action? Changed;

        public static bool Active => _host.Count > 0;

        public static void Apply(IDictionary<string, string> host)
        {
            var keep = new Dictionary<string, string>();
            foreach (var key in SettingsHandshake.ComparedKeys)
                if (key.Scope == ComparedScope.HostInMemory && host.TryGetValue(key.Id, out var v)) keep[key.Id] = v;
            _host = keep;
            Changed?.Invoke();
        }

        public static void Clear()
        {
            if (_host.Count == 0) return;
            _host = new Dictionary<string, string>();
            Changed?.Invoke();
        }

        public static T Get<T>(ConfigEntry<T> entry)
        {
            if (_host.Count == 0) return entry.Value;
            string id = SettingsHandshake.IdOf(entry.Definition.Section, entry.Definition.Key);
            if (!_host.TryGetValue(id, out var text)) return entry.Value;
            try
            {
                var value = (T)TomlTypeConverter.ConvertToValue(text, typeof(T));
                var range = entry.Description.AcceptableValues;
                if (range != null && !range.IsValid(value)) throw new FormatException("out of range");
                return value;
            }
            catch (Exception)
            {
                ModLog.WarnOnce("session|" + id, $"The host's value for {id} (\"{text}\") cannot be used. Using your own value.");
                return entry.Value;
            }
        }
    }
}
