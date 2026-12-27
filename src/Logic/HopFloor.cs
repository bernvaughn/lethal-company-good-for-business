using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum HopFloorFail { Ok, NoStartFloor, NoWayOut }

    /// <summary>
    /// The floor test of a launch spot, without Unity. It asks what the hop asks: is there a floor under the slime, and could it
    /// hop from there onto a floor within the step limit? A spot that fails is a spot the slime would be refused on (NoFloor),
    /// so no launch may choose it. The game casts the rays and hands over the heights.
    /// </summary>
    public static class HopFloor
    {
        /// <summary>Points on the ring at the minimum hop length that the way-out test uses.</summary>
        public const int RingPoints = 8;
        /// <summary>At least this many ring points must have a floor within the step limit.</summary>
        public const int MinRing = 2;
        /// <summary>The start ray begins this far above the point and is this long. The hop uses the same numbers.</summary>
        public const float StartLift = 1f;
        public const float StartSpan = 4f;

        /// <param name="pointY">The height of the launch spot.</param>
        /// <param name="startSurfaces">Heights crossed by the start ray.</param>
        /// <param name="ringSurfaces">One list of crossed heights for each ring point.</param>
        public static HopFloorFail Check(float pointY, IReadOnlyList<(float y, bool ship)> startSurfaces,
            IReadOnlyList<IReadOnlyList<(float y, bool ship)>> ringSurfaces, float stepLimit, int minRing, out float startFloor)
        {
            startFloor = 0f;
            bool have = false;
            float best = float.MaxValue;
            foreach (var s in startSurfaces)
            {
                float d = Math.Abs(s.y - pointY);
                if (d >= best) continue;
                best = d; startFloor = s.y; have = true;
            }
            if (!have || best > stepLimit) return HopFloorFail.NoStartFloor;
            int good = 0;
            foreach (var ring in ringSurfaces)
            {
                var pick = HopLanding.PickFloor(startFloor, startFloor, ring, stepLimit);
                if (pick != null && Math.Abs(pick.Value.y - startFloor) <= stepLimit) good++;
            }
            return good >= minRing ? HopFloorFail.Ok : HopFloorFail.NoWayOut;
        }

        /// <summary>The ring points (flat offsets) round a spot at the given radius.</summary>
        public static (float dx, float dz)[] RingOffsets(float radius)
        {
            var r = new (float dx, float dz)[RingPoints];
            for (int i = 0; i < RingPoints; i++)
            {
                double a = i * 2d * Math.PI / RingPoints;
                r[i] = ((float)(Math.Sin(a) * radius), (float)(Math.Cos(a) * radius));
            }
            return r;
        }
    }

    /// <summary>Counts NoFloor refusals in a row at one place. A slime that never hopped since it landed and is refused 5 times is stranded.</summary>
    public sealed class NoFloorWatch
    {
        public const int Refusals = 5;
        private (float x, float z) _at;
        public int Count { get; private set; }
        public bool HoppedSinceLanding { get; private set; }

        public void Note(HopRefusal why, (float x, float z) at)
        {
            if (why != HopRefusal.NoFloor) { Count = 0; return; }
            if (Count > 0)
            {
                float dx = at.x - _at.x, dz = at.z - _at.z;
                if (Math.Sqrt(dx * dx + dz * dz) > LadderJump.StallSpotMeters) Count = 0;
            }
            if (Count == 0) _at = at;
            Count++;
        }

        public void NoteHop() { HoppedSinceLanding = true; Count = 0; }
        public void NewLanding() { HoppedSinceLanding = false; Count = 0; }
        public void Reset() => Count = 0;
        public bool Due => Count >= Refusals && !HoppedSinceLanding;
    }

    /// <summary>Flat boxes in world XZ that other mods built near the ship. Launch spots keep clear of them.</summary>
    public sealed class StructureKeepOut
    {
        public const float DefaultMargin = 2f;
        private readonly List<(float cx, float cz, float ex, float ez)> _boxes = new List<(float, float, float, float)>();

        public int Count => _boxes.Count;

        /// <summary>Adds a box by its centre and half-extents.</summary>
        public void Add(float cx, float cz, float ex, float ez) => _boxes.Add((cx, cz, ex, ez));

        public void Clear() => _boxes.Clear();

        /// <summary>True when the body disc overlaps a box grown by the margin.</summary>
        public bool Blocks((float x, float z) p, float radius, float margin = DefaultMargin)
        {
            foreach (var b in _boxes)
            {
                float dx = Math.Max(Math.Abs(p.x - b.cx) - b.ex, 0f);
                float dz = Math.Max(Math.Abs(p.z - b.cz) - b.ez, 0f);
                float reach = radius + margin;
                if (dx * dx + dz * dz < reach * reach) return true;
            }
            return false;
        }
    }

    public static class LandingLog
    {
        public static string Line(int id, string? moon) =>
            $"Landing {id} on {(string.IsNullOrEmpty(moon) ? "unknown moon" : moon)}";
    }
}
