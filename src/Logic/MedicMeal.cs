using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum MealPlace { Other, Outdoors, Chain, Orbit }

    public enum SlimeBiteVerdict { Ok, Whole, TooSmall }

    /// <summary>What a slime needs to know to decide if it eats from a giant Medic.</summary>
    public struct EaterInfo
    {
        public SlimeType Kind;
        public bool Grown, Dead, Captured, OnJob, Fleeing, Recall;
        public int Health, Full;
        public MealPlace Place;
    }

    /// <summary>
    /// Rules for a hurt slime that eats from a too-big Medic Slime. One bite takes the same health off the Medic
    /// as a player's bite. Pure logic, no game types.
    /// </summary>
    public static class MedicMeal
    {
        public const float PlayerBlockMeters = 6f;
        public const float WaitRingExtra = 3f;
        public const float EatDanceSeconds = 6f;

        /// <summary>A Medic never eats from itself.</summary>
        public static bool CanEatFrom(ulong eaterId, ulong medicId) => eaterId != medicId;

        /// <summary>A hurt grown slime with nothing else to do, outdoors, on the chain or in orbit.</summary>
        public static bool WantsToEat(EaterInfo e)
        {
            if (!e.Grown || e.Dead || e.Captured || e.OnJob || e.Fleeing || e.Recall) return false;
            if (e.Place == MealPlace.Other) return false;
            return e.Health < e.Full;
        }

        /// <summary>Only a live, grown, too-big Medic can be eaten, and only when the setting is on.</summary>
        public static bool IsEdible(SlimeType kind, bool grown, bool tooBig, bool dead, bool enabled)
            => enabled && kind == SlimeType.Medic && grown && tooBig && !dead;

        /// <summary>Index of the smallest distance, or -1 for an empty list.</summary>
        public static int PickNearest(IReadOnlyList<float> distances)
        {
            int best = -1;
            for (int i = 0; i < distances.Count; i++)
                if (best < 0 || distances[i] < distances[best]) best = i;
            return best;
        }

        /// <summary>True when a live player under full health stands within the range of the Medic.</summary>
        public static bool PlayerBlocks(IEnumerable<(float dist, int hp, bool dead)> players, float meters = PlayerBlockMeters)
        {
            foreach (var p in players)
                if (!p.dead && p.hp < MedicBites.MaxPlayerHealth && p.dist <= meters) return true;
            return false;
        }

        public static SlimeBiteVerdict Check(int medicHp, int step, int eaterHp, int eaterFull)
        {
            if (eaterHp >= eaterFull) return SlimeBiteVerdict.Whole;
            if (medicHp - step < 1) return SlimeBiteVerdict.TooSmall;
            return SlimeBiteVerdict.Ok;
        }

        /// <summary>Body radii counted: the eater stands at the Medic's edge.</summary>
        public static bool InReach(float dist, float medicRadius, float eaterRadius, float margin)
            => dist <= medicRadius + eaterRadius + margin;

        public static bool InOrbitRange(float dist, float meters) => dist <= meters;

        /// <summary>A slime that waits for its turn stops this far from the Medic's centre.</summary>
        public static float WaitRing(float medicRadius) => medicRadius + WaitRingExtra;

        public static string LogLine(string kind, int heal, int a, int b, int c, int d)
            => $"Medic Slime: {kind} slime bites, +{heal} health ({a}/{b}), Medic {c}/{d}";

        public static string RefusalLine(string kind, int c, int d)
            => $"Medic Slime: {kind} slime refused: Too small to bite (Medic {c}/{d})";
    }

    /// <summary>One slime eats from a Medic at a time.</summary>
    public sealed class MedicQueue
    {
        private readonly Dictionary<ulong, ulong> _holder = new Dictionary<ulong, ulong>();

        public bool TryClaim(ulong medicId, ulong eaterId)
        {
            if (_holder.TryGetValue(medicId, out var h)) return h == eaterId;
            _holder[medicId] = eaterId;
            return true;
        }

        public void Release(ulong eaterId)
        {
            ulong? key = null;
            foreach (var kv in _holder) if (kv.Value == eaterId) { key = kv.Key; break; }
            if (key.HasValue) _holder.Remove(key.Value);
        }

        public ulong? HolderOf(ulong medicId) => _holder.TryGetValue(medicId, out var h) ? h : (ulong?)null;

        /// <summary>Drops claims whose Medic or eater is gone.</summary>
        public void Prune(ICollection<ulong> alive)
        {
            var drop = new List<ulong>();
            foreach (var kv in _holder) if (!alive.Contains(kv.Key) || !alive.Contains(kv.Value)) drop.Add(kv.Key);
            foreach (var k in drop) _holder.Remove(k);
        }

        public void Clear() => _holder.Clear();
    }
}
