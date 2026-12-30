using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One baboon hawk as the menace rule sees it. Flat position, no game types.</summary>
    public struct HawkFacts
    {
        public (float x, float z) Pos;
        /// <summary>Index into the players list of the player this hawk is focused on, or -1.</summary>
        public int FocusedPlayer;
    }

    /// <summary>Pure rules for monsters that menace a player before they attack (baboon hawks, the Kidnapper fox).</summary>
    public static class DistractMenace
    {
        /// <summary>A hawk counts as a threat only when it is within this distance of a player.</summary>
        public const float HawkPlayerMeters = 15f;
        /// <summary>Hawks within this distance of each other form a group.</summary>
        public const float HawkGroupMeters = 15f;
        public const int HawkGroupMin = 2;
        /// <summary>The Kidnapper fox menaces a player it stares at from within this distance.</summary>
        public const float FoxPlayerMeters = 15f;

        /// <summary>
        /// True when hawk i menaces a player: it is within HawkPlayerMeters of a player and either it is in a group of
        /// HawkGroupMin or more (chain link at HawkGroupMeters), or it is focused on a player within HawkPlayerMeters.
        /// victim is the player it menaces (index), groupSize the size of its group (1 when alone).
        /// </summary>
        public static bool HawkMenaces(int i, IReadOnlyList<HawkFacts> hawks, IReadOnlyList<(float x, float z)> players, out int victim, out int groupSize)
        {
            victim = -1;
            var groups = Groups(Positions(hawks), HawkGroupMeters);
            groupSize = 0;
            for (int k = 0; k < hawks.Count; k++) if (groups[k] == groups[i]) groupSize++;
            var me = hawks[i];
            if (me.FocusedPlayer >= 0 && me.FocusedPlayer < players.Count
                && DistractRoute.Dist(me.Pos, players[me.FocusedPlayer]) <= HawkPlayerMeters)
            {
                victim = me.FocusedPlayer;
                return true;
            }
            if (groupSize < HawkGroupMin) return false;
            float best = float.PositiveInfinity;
            for (int p = 0; p < players.Count; p++)
            {
                float d = DistractRoute.Dist(me.Pos, players[p]);
                if (d <= HawkPlayerMeters && d < best) { best = d; victim = p; }
            }
            return victim >= 0;
        }

        /// <summary>The Kidnapper fox menaces a player it stares at within FoxPlayerMeters.</summary>
        public static bool FoxMenaces((float x, float z) fox, (float x, float z)? stared)
            => stared.HasValue && DistractRoute.Dist(fox, stared.Value) <= FoxPlayerMeters;

        /// <summary>Chain clusters (single link at meters). Returns a group id per index; ids start at 0.</summary>
        public static int[] Groups(IReadOnlyList<(float x, float z)> pos, float meters)
        {
            var id = new int[pos.Count];
            for (int i = 0; i < id.Length; i++) id[i] = -1;
            int next = 0;
            var stack = new Stack<int>();
            for (int i = 0; i < id.Length; i++)
            {
                if (id[i] >= 0) continue;
                id[i] = next;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int a = stack.Pop();
                    for (int b = 0; b < id.Length; b++)
                        if (id[b] < 0 && DistractRoute.Dist(pos[a], pos[b]) <= meters) { id[b] = next; stack.Push(b); }
                }
                next++;
            }
            return id;
        }

        private static List<(float x, float z)> Positions(IReadOnlyList<HawkFacts> hawks)
        {
            var l = new List<(float x, float z)>(hawks.Count);
            foreach (var h in hawks) l.Add(h.Pos);
            return l;
        }

        /// <summary>The log line for a hawk group counted as a threat.</summary>
        public static string HawkGroupLine(int size, string player)
            => $"Distraction Slime: Baboon hawk group of {size} near {player} counts as a threat.";
    }
}
