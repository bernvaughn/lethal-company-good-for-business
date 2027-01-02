using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum Clinger { TulipSnake, SnareFlea }

    /// <summary>
    /// A grown slime eats a clinging Tulip Snake or Snare Flea. The food is valued like the body the creature would sell as
    /// (SellBodiesFixed min and max, with its multipliers). Pure logic. The game code reads the settings.
    /// </summary>
    public static class ClingerMeal
    {
        public const int PriceMax = 10000;
        public const int TulipSnakeMinDefault = 25, TulipSnakeMaxDefault = 40;
        public const int SnareFleaMinDefault = 45, SnareFleaMaxDefault = 70;
        public const float FleaReachDefault = 4f, FleaReachMin = 1f, FleaReachMax = 20f;
        public const float AutoRescueDefault = 2f, AutoRescueMax = 60f;
        public const float FleaComeDefault = 60f, FleaComeMax = 150f;
        public const float FleaStuckMinSeconds = 15f, FleaStuckMaxSeconds = 60f, FleaStuckSecondsPerMeter = 0.75f;

        /// <summary>Seconds a coming slime may go without moving 0.5 m before it gives up. Grows with the route length.</summary>
        public static float ComeStuckSeconds(float routeMeters)
        {
            if (float.IsNaN(routeMeters) || routeMeters < 0f) return FleaStuckMinSeconds;
            float s = routeMeters * FleaStuckSecondsPerMeter;
            return s < FleaStuckMinSeconds ? FleaStuckMinSeconds : s > FleaStuckMaxSeconds ? FleaStuckMaxSeconds : s;
        }

        public static string Label(Clinger c) => c == Clinger.TulipSnake ? "Tulip Snake" : "Snare Flea";

        /// <summary>The creature name in SellBodiesFixed's config keys.</summary>
        public static string SellBodiesName(Clinger c) => c == Clinger.TulipSnake ? "Tulip Snake" : "Centipede";

        public static string Tip(Clinger c) => $"Feed the {Label(c)} to the slime";

        public static (int Min, int Max) DefaultRange(Clinger c)
            => c == Clinger.TulipSnake ? (TulipSnakeMinDefault, TulipSnakeMaxDefault) : (SnareFleaMinDefault, SnareFleaMaxDefault);

        /// <summary>A reversed range is swapped. Both ends are kept between 0 and <see cref="PriceMax"/>.</summary>
        public static (int Min, int Max) Range(int min, int max)
        {
            if (min > max) { var t = min; min = max; max = t; }
            return (Math.Max(0, Math.Min(PriceMax, min)), Math.Max(0, Math.Min(PriceMax, max)));
        }

        /// <summary>
        /// The price factor SellBodiesFixed applies to a body. 1 when its multiplier is off.
        /// Enemy: 1 + (inside power + outside power - 10) / 100. Vanilla: the round's scrap multiplier times 2.5.
        /// </summary>
        public static float Multiplier(bool enabled, float value, bool enemyOn, int maxInsidePower, int maxOutsidePower, bool vanillaOn, float scrapMultiplier)
        {
            if (!enabled) return 1f;
            float e = enemyOn ? 1f + (maxInsidePower + maxOutsidePower - 10) / 100f : 1f;
            float v = vanillaOn ? scrapMultiplier * 2.5f : 1f;
            return e * v * value;
        }

        /// <summary>Like Unity's Random.Range(int,int): min up to max - 1. Min when the range is empty. <paramref name="roll01"/> is in 0..1.</summary>
        public static int Roll(int min, int max, float roll01)
        {
            if (max <= min) return min;
            int n = min + (int)(Math.Max(0f, Math.Min(0.999999f, roll01)) * (max - min));
            return Math.Min(n, max - 1);
        }

        /// <summary>The food: the rolled price times the multiplier, cut to a whole number, never negative.</summary>
        public static int Value(int rolled, float multiplier) => Math.Max(0, (int)(rolled * multiplier));

        public static string LogLine(string creature, string player, int food, int min, int max, float multiplier, bool sellBodies)
            => string.Format(CultureInfo.InvariantCulture, "Slime ate a clinging {0} off {1}: food {2} ({3} range {4}-{5}, multiplier {6:0.###})",
                creature, player, food, sellBodies ? "sell-bodies" : "own", min, max, sellBodies ? multiplier : 1f);

        /// <summary>A setting of 0 or less turns the rescue off.</summary>
        public static bool RescueDue(float secondsInReach, float setting) => setting > 0f && secondsInReach >= setting;

        /// <summary>The index of the snake to eat: a snake that is not a main snake first, then the lowest cling position. -1 for none.</summary>
        public static int PickSnake(IList<(bool IsMain, float ClingPosition)> snakes)
        {
            int best = -1;
            for (int i = 0; i < snakes.Count; i++)
            {
                if (best < 0) { best = i; continue; }
                var a = snakes[i]; var b = snakes[best];
                if (a.IsMain != b.IsMain) { if (!a.IsMain) best = i; continue; }
                if (a.ClingPosition < b.ClingPosition) best = i;
            }
            return best;
        }

        /// <summary>What a slime shows a player with a clinger: nothing, the feed, or the too-small refusal.</summary>
        public enum ClingerPrompt { None, Feed, TooSmall }

        /// <summary>Only a grown slime (grown or too-big) eats a clinger. A baby is too small.</summary>
        public static bool SizeOk(bool grown) => grown;

        /// <summary>
        /// The prompt a slime shows to a player with a clinger. A grown slime offers the feed. A baby holding an item
        /// shows nothing here, so the normal feed prompt for the item wins. A baby with empty hands says it is too small.
        /// </summary>
        public static ClingerPrompt PromptFor(bool hasClinger, bool slimeFree, bool grown, bool holdingItem)
        {
            if (!hasClinger || !slimeFree) return ClingerPrompt.None;
            if (SizeOk(grown)) return ClingerPrompt.Feed;
            return holdingItem ? ClingerPrompt.None : ClingerPrompt.TooSmall;
        }

        /// <summary>A null game list is an empty one (CentipedeAI.allCentipedes is null until the first Snare Flea).</summary>
        public static IEnumerable<T> OrEmpty<T>(IEnumerable<T>? list) => list ?? System.Linq.Enumerable.Empty<T>();

        public struct ComeCandidate
        {
            public float Distance;
            public bool Grown, IsRescue, CanWalk, SameSide, RouteOk, TooBig, PlayerInside;
        }

        /// <summary>The slime that comes for a Snare Flea: a Rescue Slime first, then the nearest. -1 for none or when range is 0.</summary>
        public static int PickComer(IList<ComeCandidate> c, float rangeMeters)
        {
            if (rangeMeters <= 0f || c == null) return -1;
            int best = -1;
            for (int i = 0; i < c.Count; i++)
            {
                var a = c[i];
                if (!(a.Grown && a.CanWalk && a.SameSide && a.RouteOk && a.Distance <= rangeMeters && !(a.TooBig && a.PlayerInside))) continue;
                if (best < 0) { best = i; continue; }
                var b = c[best];
                if (a.IsRescue != b.IsRescue) { if (a.IsRescue) best = i; continue; }
                if (a.Distance < b.Distance) best = i;
            }
            return best;
        }

        public static string ComeLogLine(string player, string kind, float d)
            => string.Format(CultureInfo.InvariantCulture, "Slime comes for a Snare Flea on {0}: {1}, {2:0.0} m", player, kind, d);

        public static string NoComerLogLine(string player, float range)
            => string.Format(CultureInfo.InvariantCulture, "No slime within {0:0.#} m can come for the Snare Flea on {1}", range, player);
    }
}
