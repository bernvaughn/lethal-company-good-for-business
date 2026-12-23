using GoodForBusiness.Core;
using Newtonsoft.Json;

namespace GoodForBusiness.Logic
{
    public sealed class SlimeSaveRecord
    {
        [JsonProperty("type")] public SlimeType Type { get; set; }
        [JsonProperty("x")] public float X { get; set; }
        [JsonProperty("y")] public float Y { get; set; }
        [JsonProperty("z")] public float Z { get; set; }
        [JsonProperty("growthProgress")] public float GrowthProgress { get; set; }
        [JsonProperty("isGrown")] public bool IsGrown { get; set; }
        [JsonProperty("ownerPlayerId")] public int OwnerPlayerId { get; set; }
    }
}
