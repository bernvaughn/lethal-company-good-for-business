using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One player inside the casino, as the follow rule sees them.</summary>
    public readonly struct CasinoPlayerState
    {
        public readonly ulong Id;
        /// <summary>Distance to the nearest game that runs. Large when none runs.</summary>
        public readonly float ActiveDistance;
        /// <summary>Distance to the nearest game, played or not.</summary>
        public readonly float NearestGameDistance;
        /// <summary>Seconds since this player last played. Large when never.</summary>
        public readonly float SincePlay;

        /// <summary>True when an active game names this player, or this player's last play is that active game. Counts at any distance.</summary>
        public readonly bool OwnsActive;

        public CasinoPlayerState(ulong id, float activeDistance, float nearestGameDistance, float sincePlay, bool ownsActive = false)
        {
            Id = id; ActiveDistance = activeDistance; NearestGameDistance = nearestGameDistance; SincePlay = sincePlay; OwnsActive = ownsActive;
        }
    }

    /// <summary>Which player a Casino Slime stays with. Pure.</summary>
    public static class CasinoFollow
    {
        public const float RunningMeters = 6f;
        public const float NearGameMeters = 4f;
        public const float RecentSeconds = 60f;

        public static bool Qualifies(CasinoPlayerState p)
            => p.OwnsActive || p.ActiveDistance <= RunningMeters || (p.NearestGameDistance <= NearGameMeters && p.SincePlay <= RecentSeconds);

        /// <summary>The player to watch, or null when nobody plays near a game (the slime tours). The current player wins while they qualify.</summary>
        public static ulong? Pick(IReadOnlyList<CasinoPlayerState> players, ulong? current)
        {
            if (players == null) return null;
            ulong? best = null;
            float bestAge = float.MaxValue;
            foreach (var p in players)
            {
                if (!Qualifies(p)) continue;
                if (current.HasValue && p.Id == current.Value) return p.Id;
                float age = p.OwnsActive || p.ActiveDistance <= RunningMeters ? 0f : p.SincePlay;
                if (age < bestAge) { bestAge = age; best = p.Id; }
            }
            return best;
        }
    }

    /// <summary>What a stalled Casino Slime does. Pure.</summary>
    public static class CasinoStall
    {
        /// <summary>True when a stall inside the casino picks another spot and never makes a ladder jump.</summary>
        public static bool RepickInstead(bool fromInside, bool goalInside) => fromInside && goalInside;
    }

    /// <summary>Keeps hops on the casino floor. Pure.</summary>
    public static class CasinoFloor
    {
        public const float Tolerance = 0.3f;
        /// <summary>A height difference above this is a level change (see CasinoLevel). A plain hop never makes one.</summary>
        public const float StepTolerance = CasinoLevel.StepTolerance;
        public const float HopBackMeters = 10f;

        public static bool Accept(float floorY, float landingY, bool insideAtLanding)
            => insideAtLanding && System.Math.Abs(landingY - floorY) <= Tolerance;

        /// <summary>A slime pushed out walks back by hops when it is within 10 m of where it stood inside.</summary>
        public static bool HopBack(float distanceToLastInside) => distanceToLastInside <= HopBackMeters;
    }
}
