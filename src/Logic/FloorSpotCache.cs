using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What a landing spot list is valid for. Version rises when the walk map changes. Stamp is the ship pose. Levels and radius are rounded.</summary>
    public readonly struct FloorSpotKey : IEquatable<FloorSpotKey>
    {
        public readonly int Version, Stamp, From, To, Radius;
        public FloorSpotKey(int version, int stamp, float fromY, float toY, float radius)
        {
            Version = version;
            Stamp = stamp;
            From = (int)Math.Round(fromY / 0.05f);
            To = (int)Math.Round(toY / 0.05f);
            Radius = (int)Math.Round(radius / 0.01f);
        }

        /// <summary>The floor pair alone, for the per slime backoff.</summary>
        public static int Pair(float fromY, float toY) =>
            (int)Math.Round(fromY / FloorJump.LevelBin) * 1000 + (int)Math.Round(toY / FloorJump.LevelBin);

        public bool Equals(FloorSpotKey o) => Version == o.Version && Stamp == o.Stamp && From == o.From && To == o.To && Radius == o.Radius;
        public override bool Equals(object? obj) => obj is FloorSpotKey k && Equals(k);
        public override int GetHashCode() => (((Version * 31 + Stamp) * 31 + From) * 31 + To) * 31 + Radius;
    }

    /// <summary>
    /// One landing spot list per map version and floor pair, shared by every slime. A miss builds the list. Only one build runs per frame for the
    /// whole herd: a later miss in the same frame is skipped and asks again next frame. A hit costs a copy.
    /// </summary>
    public sealed class FloorSpotCache
    {
        private readonly Dictionary<FloorSpotKey, LandingSpot[]> _lists = new Dictionary<FloorSpotKey, LandingSpot[]>();
        private int _version = int.MinValue, _stamp, _frame = -1;
        public int Builds { get; private set; }
        public int MaxBuildsPerFrame { get; private set; }
        private int _frameBuilds;

        public int Count => _lists.Count;

        /// <summary>Returns a fresh copy the caller may edit. Skipped returns null.</summary>
        public FloorAnswer Get(FloorSpotKey key, int frame, Func<List<LandingSpot>> build, out List<LandingSpot>? spots)
        {
            if (key.Version != _version || key.Stamp != _stamp) { _lists.Clear(); _version = key.Version; _stamp = key.Stamp; }
            if (_lists.TryGetValue(key, out var hit)) { spots = new List<LandingSpot>(hit); return FloorAnswer.Cache; }
            if (frame != _frame) { _frame = frame; _frameBuilds = 0; }
            if (_frameBuilds >= 1) { spots = null; return FloorAnswer.Skipped; }
            _frameBuilds++;
            Builds++;
            if (_frameBuilds > MaxBuildsPerFrame) MaxBuildsPerFrame = _frameBuilds;
            var list = build();
            _lists[key] = list.ToArray();
            spots = new List<LandingSpot>(list);
            return FloorAnswer.Full;
        }

        public void Clear() { _lists.Clear(); _version = int.MinValue; }
    }
}
