using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum ChargeVerdict { Ok, NotBattery, NotGrown, ItemFull, SlimeEmpty }

    /// <summary>
    /// Rules for the Battery Slime. The slime holds a charge of 0 to 100 percent of its own capacity.
    /// The capacity is a number of full item charges. Pure logic, no game types.
    /// </summary>
    public static class BatteryCharge
    {
        public const float Full = 100f;

        /// <summary>Item charges a slime holds when full. A stage value of 150 percent is 1.5 item charges.</summary>
        public static float Capacity(float stagePercent)
            => float.IsNaN(stagePercent) || stagePercent < 1f ? 0.01f : stagePercent / 100f;

        /// <summary>A saved or synced charge as a safe value: 0 to 100, a missing or bad value is full.</summary>
        public static float Sanitize(float? pct)
            => !pct.HasValue || float.IsNaN(pct.Value) || float.IsInfinity(pct.Value) ? Full : Math.Max(0f, Math.Min(Full, pct.Value));

        /// <summary>
        /// Moves charge from the slime to an item. The item takes as much as it can hold and the slime can give.
        /// Returns the new slime charge (percent), the new item charge (0..1) and the item charge given.
        /// </summary>
        public static (float SlimePct, float ItemCharge, float Given) Transfer(float slimePct, float capacity, float itemCharge)
        {
            slimePct = Math.Max(0f, Math.Min(Full, float.IsNaN(slimePct) ? 0f : slimePct));
            itemCharge = Math.Max(0f, Math.Min(1f, float.IsNaN(itemCharge) ? 0f : itemCharge));
            if (capacity <= 0f || float.IsNaN(capacity)) return (slimePct, itemCharge, 0f);
            float have = slimePct / Full * capacity;
            float given = Math.Min(1f - itemCharge, have);
            if (given <= 0f) return (slimePct, itemCharge, 0f);
            float itemNow = Math.Min(1f, itemCharge + given);
            float slimeNow = given >= have ? 0f : Math.Max(0f, (have - given) / capacity * Full);
            return (slimeNow, itemNow, given);
        }

        /// <summary>The new charge after part of a day. <paramref name="perDay"/> 1 is a full charge per day.</summary>
        public static float Recharge(float slimePct, float perDay, float dayFraction)
        {
            slimePct = Math.Max(0f, Math.Min(Full, float.IsNaN(slimePct) ? 0f : slimePct));
            if (perDay <= 0f || dayFraction <= 0f) return slimePct;
            return Math.Min(Full, slimePct + perDay * Full * dayFraction);
        }

        /// <summary>Can this player charge the held item now? A battery item has a battery inside.</summary>
        public static ChargeVerdict Check(SlimeType kind, bool grown, bool creature, bool heldRequiresBattery,
            bool hasBattery, float itemCharge, float slimePct)
        {
            if (kind != SlimeType.Battery) return ChargeVerdict.NotBattery;
            if (!grown || !creature) return ChargeVerdict.NotGrown;
            if (!heldRequiresBattery || !hasBattery) return ChargeVerdict.NotBattery;
            if (itemCharge >= 0.999f) return ChargeVerdict.ItemFull;
            if (slimePct <= 0.01f) return ChargeVerdict.SlimeEmpty;
            return ChargeVerdict.Ok;
        }

        public static string TipFor(ChargeVerdict verdict)
            => verdict == ChargeVerdict.Ok ? "Charge: [E]"
             : verdict == ChargeVerdict.ItemFull ? "Item is full"
             : verdict == ChargeVerdict.SlimeEmpty ? "Slime is out of charge"
             : "Cannot charge";

        /// <summary>Brightness of the body glow, 0.15 when empty to 1 when full. A slime that is out of charge still shows a faint glow.</summary>
        public static float Glow(float slimePct)
            => 0.15f + 0.85f * Math.Max(0f, Math.Min(Full, slimePct)) / Full;
    }
}
