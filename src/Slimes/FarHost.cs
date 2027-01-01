using System.Collections.Generic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host. Where the living players are, read once per 0.2 s for the whole herd, and the counts of the far think rate.
    /// A spectator's camera follows a living player, so a test on living players also covers a slime that is spectated up close.
    /// </summary>
    internal static class FarHost
    {
        private static readonly List<Vector2> Spots = new List<Vector2>();
        private static float _at = -100f;
        public static bool AnyAboard { get; private set; }

        /// <summary>Slimes far now, and intervals skipped. Counted work for the frame line.</summary>
        public static int FarCount, Skipped, Checks;

        public static void Reset() { FarCount = 0; _at = -100f; Spots.Clear(); }

        private static void Refresh()
        {
            float now = Time.time;
            if (now - _at < 0.2f && now >= _at) return;
            _at = now;
            Spots.Clear();
            AnyAboard = false;
            var round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return;
            foreach (var p in round.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                Spots.Add(new Vector2(p.transform.position.x, p.transform.position.z));
                if (p.isInHangarShipRoom) AnyAboard = true;
            }
        }

        /// <summary>Flat metres to the nearest living player. Infinity when none.</summary>
        public static float NearestMeters(Vector3 pos)
        {
            Refresh();
            float best = float.PositiveInfinity;
            foreach (var s in Spots)
            {
                float dx = s.x - pos.x, dz = s.y - pos.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) best = d;
            }
            return best;
        }

        public static bool AnyPlayerAboard { get { Refresh(); return AnyAboard; } }
    }
}
