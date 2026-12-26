using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One gorilla seen by the banana rules: an id and a distance to the banana.</summary>
    public readonly struct GorillaNear
    {
        public GorillaNear(ulong id, float distance, bool calm)
        {
            Id = id;
            Distance = distance;
            Calm = calm;
        }

        public ulong Id { get; }
        public float Distance { get; }
        public bool Calm { get; }
    }

    /// <summary>Pure rules for the Banana Slime: banana count, who gets a banana, and the calm timers.</summary>
    public static class BananaRules
    {
        /// <summary>The scrap name used when the gorilla mod has no banana we can find.</summary>
        public const string SlimeBananaName = "Slime Banana";
        public const string DefaultBananasPerStage = "1,2,3,4";
        public const int MaxBananas = 20;
        public const float GiveMeters = 3f;
        public const float DefaultCalmSeconds = 90f;
        public const float DefaultPeaceMeters = 30f;
        /// <summary>The aura keeps a gorilla calm this long past each check, so a missed check does not drop it.</summary>
        public const float AuraRefreshSeconds = 2f;

        /// <summary>Bananas for a size stage. A short list uses the default for missing stages. Clamped to 0..20.</summary>
        public static int BananasFor(string? text, int stage)
        {
            var table = StageBonus.Parse(text, DefaultBananasPerStage, 0f, MaxBananas);
            var defaults = StageBonus.Parse(DefaultBananasPerStage, DefaultBananasPerStage, 0f, MaxBananas);
            int n = (int)Math.Round(StageBonus.ForStage(table, defaults, stage));
            return Math.Max(0, Math.Min(MaxBananas, n));
        }

        /// <summary>The gorilla that gets a banana: the nearest one that is not calm, within range. -1 for none.</summary>
        public static int PickGiven(IReadOnlyList<GorillaNear> gorillas, float range = GiveMeters)
        {
            int best = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < gorillas.Count; i++)
            {
                var g = gorillas[i];
                if (g.Calm || g.Distance > range || float.IsNaN(g.Distance)) continue;
                if (g.Distance < bestDist)
                {
                    best = i;
                    bestDist = g.Distance;
                }
            }
            return best;
        }

        /// <summary>True when a gorilla at this distance is inside the peace range of a too-big slime.</summary>
        public static bool InPeace(float distance, float meters)
            => meters > 0f && !float.IsNaN(distance) && distance <= meters;
    }

    /// <summary>
    /// Calm timers for gorillas, keyed by id. Time is passed in, so the class has no clock.
    /// Banana calm lasts a set time. The aura holds a gorilla calm only while it is refreshed.
    /// A hit ends banana calm and blocks the aura for a while.
    /// </summary>
    public sealed class CalmTimers
    {
        private readonly Dictionary<ulong, float> _banana = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, float> _aura = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, float> _blocked = new Dictionary<ulong, float>();

        /// <summary>Start or refresh banana calm. Returns false while a hit blocks calm for this gorilla.</summary>
        public bool CalmByBanana(ulong id, float now, float seconds)
        {
            if (seconds <= 0f) return false;
            _banana[id] = now + seconds;
            return true;
        }

        /// <summary>Hold a gorilla calm by the aura. Returns false when a hit blocks it.</summary>
        public bool RefreshAura(ulong id, float now, float seconds = BananaRules.AuraRefreshSeconds)
        {
            if (IsBlocked(id, now)) return false;
            _aura[id] = now + seconds;
            return true;
        }

        public bool IsBlocked(ulong id, float now) => _blocked.TryGetValue(id, out var until) && now < until;

        /// <summary>True when the gorilla is calm by banana or aura at this time.</summary>
        public bool IsCalm(ulong id, float now)
            => (_banana.TryGetValue(id, out var b) && now < b) || (_aura.TryGetValue(id, out var a) && now < a && !IsBlocked(id, now));

        public bool IsCalmByBanana(ulong id, float now) => _banana.TryGetValue(id, out var b) && now < b;

        /// <summary>Seconds of banana calm left. 0 when none.</summary>
        public float BananaLeft(ulong id, float now) => _banana.TryGetValue(id, out var b) && b > now ? b - now : 0f;

        /// <summary>A player hit the gorilla. Banana calm ends and the aura skips it for this long.</summary>
        public void Hit(ulong id, float now, float blockSeconds)
        {
            _banana.Remove(id);
            _aura.Remove(id);
            if (blockSeconds > 0f) _blocked[id] = now + blockSeconds;
        }

        /// <summary>Drop finished entries.</summary>
        public void Expire(float now)
        {
            Prune(_banana, now);
            Prune(_aura, now);
            Prune(_blocked, now);
        }

        public void Clear()
        {
            _banana.Clear();
            _aura.Clear();
            _blocked.Clear();
        }

        private static void Prune(Dictionary<ulong, float> map, float now)
        {
            List<ulong>? gone = null;
            foreach (var kv in map)
                if (kv.Value <= now) (gone ??= new List<ulong>()).Add(kv.Key);
            if (gone != null) foreach (var k in gone) map.Remove(k);
        }
    }
}
