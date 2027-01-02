using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace GoodForBusiness.Logic
{
    public enum ComparedScope { HostInMemory, LogOnly }

    public readonly struct ComparedKey
    {
        public ComparedKey(string section, string key, ComparedScope scope) { Section = section; Key = key; Scope = scope; }
        public string Section { get; }
        public string Key { get; }
        public ComparedScope Scope { get; }
        public string Id => SettingsHandshake.IdOf(Section, Key);
    }

    public sealed class SettingDifference
    {
        public SettingDifference(string key, string local, string host) { Key = key; Local = local; Host = host; }
        public string Key { get; }
        public string Local { get; }
        public string Host { get; }
    }

    public sealed class HandshakeResult
    {
        public HandshakeResult(bool versionDiffers, IReadOnlyList<SettingDifference> differences) { VersionDiffers = versionDiffers; Differences = differences; }
        public bool VersionDiffers { get; }
        public IReadOnlyList<SettingDifference> Differences { get; }
        public bool Any => VersionDiffers || Differences.Count > 0;
    }

    /// <summary>The join check: which settings are compared, how they travel and how they are compared. Pure. It never changes a setting.</summary>
    public static class SettingsHandshake
    {
        public const string Missing = "<missing>";
        public const string HelloMessage = "GFB_Hello";
        public const string HostSettingsMessage = "GFB_HostSettings";
        public const float TimeoutSeconds = 20f;

        public static string IdOf(string section, string key) => "[" + section + "] " + key;

        /// <summary>Sections whose own StageGrowthCosts list wins for that kind.</summary>
        public static readonly string[] KindSections =
        {
            "Equipment Slime", "Bee Lover Slime", "Medic Slime", "Lantern Slime", "Scout Slime", "Scavenger Slime",
            "Casino Slime", "Rescue Slime", "Porter Slime", "Forager Slime", "Distraction Slime", "Cooking Slime",
        };

        public static readonly IReadOnlyList<ComparedKey> ComparedKeys = BuildKeys();

        private static IReadOnlyList<ComparedKey> BuildKeys()
        {
            var list = new List<ComparedKey>();
            void Mem(string s, string k) => list.Add(new ComparedKey(s, k, ComparedScope.HostInMemory));
            void Log(string s, string k) => list.Add(new ComparedKey(s, k, ComparedScope.LogOnly));
            Log("General", "EnableMod");
            foreach (var def in SlimeKindTable.All) Log(SlimeKindTable.Section, def.ConfigKey);
            Log("Slime Egg", "StorePrice");
            Log("Slime Egg", "SoldInStore");
            Log("Slime Egg", "Value");
            Log("Danger", "HoardingBugsStealBabies");
            Log("Bee Lover Slime", "SlimedBeehiveValue");
            Mem("Feeding", "AllowSlimedBeehive");
            Mem("Feeding", "NeverEatNames");
            Mem("Feeding", "SnareFleaReachMeters");
            Mem("Feeding", "EatsBabyManeater");
            Mem("Feeding", "BabyManeaterFood");
            Mem("Casino Slime", "EatsKeys");
            Mem("Grown Slime", "DoorLimitStage");
            Mem("Grown Slime", "StageGrowthCosts");
            Mem("Grown Slime", "SizePerSizeStage");
            Mem("Grown Slime", "HealthPerSizeStage");
            Mem("Baby Slime", "BabySize");
            foreach (var s in KindSections) Mem(s, "StageGrowthCosts");
            Mem("Medic Slime", "BiteSteps");
            Mem("Scout Slime", "ScanRange");
            Mem("Food", "Multiplier");
            Mem("Food", "FoodNames");
            Mem("Food", "FoodTagsDawnLib");
            Mem("Food", "FoodTagsLethalLevelLoader");
            Mem("Food", "NotFoodNames");
            foreach (var s in KindSections) Log(s, "GrowthCost");
            Log("Grown Slime", "GrowthCost");
            return list;
        }

        // ---- wire format ----

        public static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n");

        public static string Unescape(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    i++;
                    sb.Append(s[i] == 'n' ? '\n' : s[i] == 'r' ? '\r' : s[i]);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        /// <summary>Line 1: version. Line 2: user name. Then one "[Section] Key=value" line per setting, sorted.</summary>
        public static string Encode(string version, string username, IDictionary<string, string> values)
        {
            var sb = new StringBuilder();
            sb.Append(Escape(version)).Append('\n').Append(Escape(username ?? ""));
            foreach (var id in values.Keys.OrderBy(k => k, StringComparer.Ordinal))
                sb.Append('\n').Append(Escape(id)).Append('=').Append(Escape(values[id] ?? ""));
            return sb.ToString();
        }

        public static bool TryDecode(string? text, out string version, out string username, out Dictionary<string, string> values)
        {
            version = ""; username = ""; values = new Dictionary<string, string>();
            if (text == null) return false;
            var lines = text.Split('\n');
            if (lines.Length < 2) return false;
            version = Unescape(lines[0]);
            username = Unescape(lines[1]);
            for (int i = 2; i < lines.Length; i++)
            {
                // The key text holds no unescaped '='? A key may hold '=' only if escaped never; split on the first '='.
                int eq = lines[i].IndexOf('=');
                if (eq <= 0) return false;
                values[Unescape(lines[i].Substring(0, eq))] = Unescape(lines[i].Substring(eq + 1));
            }
            return true;
        }

        /// <summary>FNV-1a 64 over the sorted canonical text, as 16 hex digits. Stable across processes.</summary>
        public static string Hash(IDictionary<string, string> values)
        {
            ulong h = 14695981039346656037UL;
            foreach (var b in Encoding.UTF8.GetBytes(Encode("", "", values)))
            {
                h ^= b;
                h *= 1099511628211UL;
            }
            return h.ToString("x16");
        }

        // ---- comparison ----

        /// <summary>The values as written. No trim and no case fold. A key on one side only counts as a difference.</summary>
        public static HandshakeResult Compare(string localVersion, IDictionary<string, string> local, string hostVersion, IDictionary<string, string> host)
        {
            var diffs = new List<SettingDifference>();
            foreach (var id in local.Keys.Union(host.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                string l = local.TryGetValue(id, out var lv) ? lv : Missing;
                string h = host.TryGetValue(id, out var hv) ? hv : Missing;
                if (!string.Equals(l, h, StringComparison.Ordinal)) diffs.Add(new SettingDifference(id, l, h));
            }
            return new HandshakeResult(!string.Equals(localVersion, hostVersion, StringComparison.Ordinal), diffs);
        }

        // ---- text ----

        public const string TipHeader = "GoodForBusiness";

        public static string VersionTip(string mine, string host) => $"GoodForBusiness: you have {mine}, the host has {host}. Update to match.";

        public static string SettingsTip(int n) => n == 1
            ? "GoodForBusiness: 1 setting differs from the host; see the log."
            : $"GoodForBusiness: {n} settings differ from the host; see the log.";

        /// <summary>One tip at most. A version difference wins.</summary>
        public static string? Tip(string mine, string host, HandshakeResult r)
        {
            if (r.VersionDiffers) return VersionTip(mine, host);
            return r.Differences.Count > 0 ? SettingsTip(r.Differences.Count) : null;
        }

        public static List<string> ClientLogLines(string mine, string host, HandshakeResult r)
        {
            var lines = new List<string>();
            if (r.VersionDiffers) lines.Add($"Version differs: you have {mine}, the host has {host}.");
            foreach (var d in r.Differences)
                lines.Add($"Setting differs: {d.Key}: yours = \"{d.Local}\", host = \"{d.Host}\".");
            return lines;
        }

        public static List<string> HostLogLines(string player, string hostVersion, string clientVersion, HandshakeResult r)
        {
            var lines = new List<string>();
            if (r.VersionDiffers) lines.Add($"Player {player} has version {clientVersion}, the host has {hostVersion}.");
            foreach (var d in r.Differences)
                lines.Add($"Player {player}: {d.Key}: player = \"{d.Local}\", host = \"{d.Host}\".");
            return lines;
        }

        public static string HostSameLine(string player) => $"Player {player} has the host's version and listed settings.";

        public static string HostNoHelloLine(string player) =>
            $"Player {player} sent no version check within {TimeoutSeconds:0} seconds. They may have an older version of the mod.";

        public static string ClientNoReplyTip() =>
            "GoodForBusiness: the host did not answer the version check. The host may have an older version.";

        public static string ClientNoReplyLine() =>
            $"The host sent no version check reply within {TimeoutSeconds:0} seconds. The host may have an older version of the mod.";
    }
}
