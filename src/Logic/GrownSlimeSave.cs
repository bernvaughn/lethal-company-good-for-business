using System;
using System.Collections.Generic;
using System.Globalization;
using GoodForBusiness.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GoodForBusiness.Logic
{
    public sealed class GrownSlimeRecord
    {
        [JsonProperty("kind")] public string? Kind { get; set; }
        /// <summary>Position in ship-local space (relative to the ship transform), not world space.</summary>
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        [JsonProperty("z")] public float Z { get; set; }
        [JsonProperty("fed")] public int Fed { get; set; }
        /// <summary>Everything the slime was fed in its life. Missing means 0 (old saves).</summary>
        [JsonProperty("lifetimeFed")] public int LifetimeFed { get; set; }
        /// <summary>0 or less means full health for the size stage.</summary>
        [JsonProperty("health")] public int Health { get; set; }
        [JsonProperty("sizeStage")] public int SizeStage { get; set; }
        /// <summary>Personal size factor. 0 or missing means 1.</summary>
        [JsonProperty("sizeFactor")] public float SizeFactor { get; set; }
        [JsonProperty("abilityUsedToday")] public bool AbilityUsedToday { get; set; }
        /// <summary>Ingredients a Cooking Slime holds. Missing means none.</summary>
        [JsonProperty("cookHeld")] public List<HeldIngredientRecord>? CookHeld { get; set; }
    }

    /// <summary>One ingredient held by a Cooking Slime. The ingredient ids are read again from the item name on load.</summary>
    public sealed class HeldIngredientRecord
    {
        [JsonProperty("name")] public string? Name { get; set; }
        [JsonProperty("value")] public int Value { get; set; }
    }

    public enum GrownLoadStatus { Ok, Empty, Unreadable, Newer }

    public sealed class GrownSlimeLoad
    {
        public GrownSlimeRecord[] Records { get; }
        public string? Warning { get; }
        /// <summary>Kind names of records dropped because the kind was removed, one per record.</summary>
        public IReadOnlyList<string> Removed { get; }
        public GrownLoadStatus Status { get; }
        /// <summary>Raw JSON of entries with a kind this build does not know (a newer build wrote them). Written back untouched.</summary>
        public IReadOnlyList<string> Kept { get; }

        public GrownSlimeLoad(GrownSlimeRecord[] records, string? warning, IReadOnlyList<string>? removed = null,
            GrownLoadStatus status = GrownLoadStatus.Ok, IReadOnlyList<string>? kept = null)
        {
            Records = records;
            Warning = warning;
            Removed = removed ?? Array.Empty<string>();
            Status = status;
            Kept = kept ?? Array.Empty<string>();
        }
    }

    /// <summary>Saves a slime kind by its enum name, so a new kind needs only a new enum member.</summary>
    public static class SlimeKinds
    {
        public static string Name(SlimeType type) => type.ToString();

        public static bool TryParse(string? name, out SlimeType type)
        {
            type = SlimeType.None;
            if (string.IsNullOrEmpty(name) || char.IsDigit(name![0]) || name[0] == '-') return false;
            if (!Enum.TryParse(name, false, out SlimeType parsed)) return false;
            if (parsed == SlimeType.None || !Enum.IsDefined(typeof(SlimeType), parsed)) return false;
            type = parsed;
            return true;
        }
    }

    public static class GrownSlimeSave
    {
        /// <summary>The JSON format version. Bump it together with <see cref="SaveFormat.Current"/>.</summary>
        public const int Version = 1;

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Culture = CultureInfo.InvariantCulture,
            MissingMemberHandling = MissingMemberHandling.Ignore,
        };

        public static string Write(IReadOnlyList<GrownSlimeRecord> records) => Write(records, null);

        /// <summary>Writes the records, then the kept raw entries unchanged.</summary>
        public static string Write(IReadOnlyList<GrownSlimeRecord> records, IReadOnlyList<string>? kept)
        {
            var list = JArray.FromObject(records, JsonSerializer.Create(Settings));
            if (kept != null)
                foreach (var raw in kept)
                {
                    try { list.Add(JToken.Parse(raw)); }
                    catch (Exception) { }
                }
            var root = new JObject
            {
                ["v"] = Version,
                ["slimes"] = list,
            };
            return root.ToString(Formatting.None);
        }

        private static bool IsIdentifier(string? name)
        {
            if (string.IsNullOrEmpty(name) || name!.Length > 40 || !char.IsLetter(name[0])) return false;
            foreach (var c in name) if (!char.IsLetterOrDigit(c)) return false;
            return true;
        }

        /// <summary>Never throws. Null or blank means a slot with no slimes.</summary>
        public static GrownSlimeLoad Read(string? json)
        {
            var none = Array.Empty<GrownSlimeRecord>();
            if (string.IsNullOrWhiteSpace(json)) return new GrownSlimeLoad(none, null, null, GrownLoadStatus.Empty);
            const string unreadable = "Grown slime save data could not be read. Loaded no slimes.";
            try
            {
                var root = JsonConvert.DeserializeObject<JToken>(json!, new JsonSerializerSettings
                {
                    Culture = CultureInfo.InvariantCulture,
                    DateParseHandling = DateParseHandling.None,
                    MaxDepth = 64,
                });
                if (!(root is JObject obj) || !(obj["v"] is JValue vv) || vv.Type != JTokenType.Integer || !(obj["slimes"] is JArray list))
                    return new GrownSlimeLoad(none, "Grown slime save data has an unknown format. Loaded no slimes.", null, GrownLoadStatus.Unreadable);
                var version = vv.Value is long l ? l : 0;
                if (version > Version)
                    return new GrownSlimeLoad(none,
                        $"Grown slime save data is version {version}, newer than this build's version {Version}. It stays untouched and no grown slimes load.",
                        null, GrownLoadStatus.Newer);

                var serializer = JsonSerializer.Create(Settings);
                var records = new List<GrownSlimeRecord>();
                var kept = new List<string>();
                var dropped = 0;
                var removed = new List<string>();
                foreach (var item in list)
                {
                    GrownSlimeRecord? rec = null;
                    try { rec = item.ToObject<GrownSlimeRecord>(serializer); }
                    catch (Exception) { }
                    if (rec == null)
                    {
                        dropped++;
                        continue;
                    }
                    if (RemovedKinds.IsRemoved(rec.Kind)) { removed.Add(rec.Kind!); continue; }
                    if (!SlimeKinds.TryParse(rec.Kind, out _))
                    {
                        // A well-formed kind name this build does not know: a newer build may know it. Keep the raw entry.
                        if (item is JObject && IsIdentifier(rec.Kind) && rec.Kind != "None") kept.Add(item.ToString(Formatting.None));
                        else dropped++;
                        continue;
                    }
                    if (rec.SizeStage < 0) rec.SizeStage = 0;
                    if (rec.LifetimeFed < 0) rec.LifetimeFed = 0;
                    rec.SizeFactor = SlimeSize.Sanitize(rec.SizeFactor);
                    records.Add(rec);
                }
                string? warning = null;
                if (dropped > 0 || kept.Count > 0)
                    warning = $"Grown slime save data: dropped {dropped} unreadable entr{(dropped == 1 ? "y" : "ies")}, kept {kept.Count} of an unknown kind untouched.";
                return new GrownSlimeLoad(records.ToArray(), warning, removed, records.Count == 0 && dropped == 0 && kept.Count == 0 ? GrownLoadStatus.Empty : GrownLoadStatus.Ok, kept);
            }
            catch (Exception)
            {
                return new GrownSlimeLoad(none, unreadable, null, GrownLoadStatus.Unreadable);
            }
        }
    }
}
