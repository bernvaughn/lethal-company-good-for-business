using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GoodForBusiness.Core;
using Newtonsoft.Json;

namespace GoodForBusiness.Logic
{
    public static class SlimeSaveSerializer
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Culture = CultureInfo.InvariantCulture,
            MissingMemberHandling = MissingMemberHandling.Ignore,
        };

        public static string ToJson(IReadOnlyList<SlimeSaveRecord> records)
        {
            return JsonConvert.SerializeObject(records, Formatting.None, Settings);
        }

        /// <summary>Never throws. Blank or bad JSON gives an empty array.</summary>
        public static SlimeSaveRecord[] FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return Array.Empty<SlimeSaveRecord>();

            try
            {
                var records = JsonConvert.DeserializeObject<List<SlimeSaveRecord?>>(json!, Settings);
                if (records == null)
                    return Array.Empty<SlimeSaveRecord>();
                return records
                    .Where(r => r != null && Enum.IsDefined(typeof(SlimeType), r.Type))
                    .Select(r => r!)
                    .ToArray();
            }
            catch (Exception)
            {
                return Array.Empty<SlimeSaveRecord>();
            }
        }
    }
}
