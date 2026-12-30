using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum CasinoPlaceSource { None, Machine, Player }

    /// <summary>Where a casino event happened. A game with no real position reports at the player, never at the world origin. Pure.</summary>
    public static class CasinoPlace
    {
        /// <summary>A position this close to the world origin or to the container origin is a bare container, not a game.</summary>
        public const float OriginRadius = 0.5f;

        public static bool Usable((float x, float y, float z) p, (float x, float y, float z)? container = null)
        {
            if (!Finite(p)) return false;
            if (Near(p, (0f, 0f, 0f))) return false;
            if (container.HasValue && Finite(container.Value) && Near(p, container.Value)) return false;
            return true;
        }

        /// <summary>The machine position if usable, else the player position if usable, else none.</summary>
        public static ((float x, float y, float z) Pos, CasinoPlaceSource Source) Pick(
            (float x, float y, float z)? machine, (float x, float y, float z)? container, (float x, float y, float z)? player)
        {
            if (machine.HasValue && Usable(machine.Value, container)) return (machine.Value, CasinoPlaceSource.Machine);
            if (player.HasValue && Usable(player.Value)) return (player.Value, CasinoPlaceSource.Player);
            return ((0f, 0f, 0f), CasinoPlaceSource.None);
        }

        /// <summary>Indexes of the games with a usable position, and the names of the games dropped.</summary>
        public static List<int> Spots(IReadOnlyList<(string name, (float x, float y, float z)? pos)> games,
            (float x, float y, float z)? container, out List<string> dropped)
        {
            var kept = new List<int>();
            dropped = new List<string>();
            for (int i = 0; i < games.Count; i++)
            {
                if (games[i].pos.HasValue && Usable(games[i].pos!.Value, container)) kept.Add(i);
                else dropped.Add(games[i].name);
            }
            return kept;
        }

        private static bool Finite((float x, float y, float z) p)
            => !(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z));

        private static bool Near((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
            return dx * dx + dy * dy + dz * dz < OriginRadius * OriginRadius;
        }
    }
}
