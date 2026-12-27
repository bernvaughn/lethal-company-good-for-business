using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>States of a Lethal Gorilla (GorillaAI.currentBehaviourStateIndex). Values match the mod. Pure, so a test can check it.</summary>
    public enum GorillaState { Patrol = 0, AssertDom = 1, Aggro = 2, PerformingGrapple = 3, InvestigateNoise = 4, EnemyAggro = 5, Guard = 6, HeadingToEntrance = 7, Command = 8 }

    public static class GorillaDraw
    {
        /// <summary>The gorilla's own player target is always set near players, so only these states mean a chase.</summary>
        public static bool ChasesPlayer(int state) => state == (int)GorillaState.AssertDom || state == (int)GorillaState.Aggro || state == (int)GorillaState.PerformingGrapple;

        /// <summary>Null when the gorilla can take a monster as target. Otherwise the reason it cannot.</summary>
        public static string? WhyNotSettable(int state, bool grappling, bool treeHop, bool friendly)
        {
            if (friendly) return "tamed by a player";
            if (state == (int)GorillaState.PerformingGrapple || grappling) return "holding a player";
            if (treeHop) return "in a tree hop";
            return null;
        }

        /// <summary>Indexes of the others within range of the leader, by flat distance.</summary>
        public static List<int> PackMembers((float x, float z) leader, IReadOnlyList<(float x, float z)> others, float range)
        {
            var list = new List<int>();
            for (int i = 0; i < others.Count; i++)
            {
                float dx = others[i].x - leader.x, dz = others[i].z - leader.z;
                if (dx * dx + dz * dz <= range * range) list.Add(i);
            }
            return list;
        }

        public static string Draws(string name, int packSize) => $"Distraction Slime: draws {name}, pack of {packSize}";
        public static string Takes(string name) => $"Distraction Slime: {name}: gorilla takes the slime as target";
        public static string Already(string name) => $"Distraction Slime: {name}: gorilla takes the slime as target (already)";
        public static string NotSettable(string name, string why) => $"Distraction Slime: {name}: target not settable: {why}";
    }
}
