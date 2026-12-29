using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public static class DoorLanding
    {
        private static readonly int[] Angles = { 0, 30, -30, 55, -55 };

        public static List<(float x, float z)> Candidates((float x, float z) door, (float x, float z) outward,
            float radius, float halfWidth, int slot)
        {
            var points = new List<(float x, float z)>();
            float length = MathF.Sqrt(outward.x * outward.x + outward.z * outward.z);
            if (length < 0.001f) return points;
            float nx = outward.x / length, nz = outward.z / length;
            for (int ring = 0; ring < 3; ring++)
            {
                float distance = 3f + radius + ring * 1.5f;
                for (int i = 0; i < Angles.Length; i++)
                {
                    float angle = Angles[(slot + i) % Angles.Length] * MathF.PI / 180f;
                    float along = distance * MathF.Cos(angle), side = distance * MathF.Sin(angle);
                    if (Math.Abs(side) < halfWidth + radius && along < 2.5f + radius) continue;
                    points.Add((door.x + nx * along - nz * side, door.z + nz * along + nx * side));
                }
            }
            return points;
        }

        /// <summary>Host only. Keeps the chosen spot through the wind-up, arc and short walk to the entrance.</summary>
        public sealed class Claims
        {
            public const float HoldSeconds = 20f;
            private readonly Dictionary<int, (string key, float x, float z, float radius, float until)> _spots = new();

            public void Claim(string key, int id, float x, float z, float radius, float now)
                => _spots[id] = (key, x, z, radius, now + HoldSeconds);

            public void Release(int id) => _spots.Remove(id);

            public void Clear() => _spots.Clear();

            public List<(float x, float z, float r)> Discs(string key, int exceptId, float now)
            {
                var discs = new List<(float x, float z, float r)>();
                foreach (var pair in _spots)
                {
                    var spot = pair.Value;
                    if (pair.Key != exceptId && spot.key == key && now < spot.until)
                        discs.Add((spot.x, spot.z, spot.radius + 0.3f));
                }
                return discs;
            }

            /// <summary>How many other live claims this door holds: the slot (the first angle) of this slime.</summary>
            public int SlotFor(string key, int id, float now) => Discs(key, id, now).Count;
        }

        public static string Label(int id) => id == 0 ? "main entrance" : "fire exit " + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public static string Key(int id) => id == 0 ? "main" : "fire " + id.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public static string ToDoor(string label) => "to door, " + label;
        public static string Home(string label) => "home, from " + label;
    }

    /// <summary>One slime at a time goes through a door: after an entry the door stays shut for the next one for a moment.</summary>
    public sealed class DoorTurn
    {
        public const float TurnSeconds = 1.2f;
        private readonly Dictionary<string, float> _last = new();

        public bool MayEnter(string key, float now) => !_last.TryGetValue(key, out float at) || now - at >= TurnSeconds || now < at;

        public void NoteEnter(string key, float now) => _last[key] = now;

        public void Clear() => _last.Clear();
    }
}
