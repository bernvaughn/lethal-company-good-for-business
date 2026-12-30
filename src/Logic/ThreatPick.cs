using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum ThreatKind { Turret, Monster }

    /// <summary>A turret or a monster that a Distraction Slime may go for.</summary>
    public struct DistractThreat
    {
        public ThreatKind Kind;
        public ulong Id;
        public bool Wanted;
        public bool Held;
        public string Name;
        public (float x, float z) Pos;
    }

    public struct ThreatChoice
    {
        public bool Found;
        public DistractThreat Threat;
        public (float x, float z) Player;
        public string PlayerName;
        public float DistanceToPlayer;
        public string Reason;
    }

    /// <summary>
    /// The target rule of a Distraction Slime, one rule for both sizes: the player closest to the slime,
    /// then the threat closest to that player. A short stickiness keeps it from hopping back and forth.
    /// </summary>
    public static class ThreatPick
    {
        public const float ReevaluateSeconds = 3f;
        /// <summary>A new threat must be this much nearer the player to replace the current one.</summary>
        public const float SwitchMarginMeters = 5f;
        /// <summary>The current threat stays at least this long.</summary>
        public const float StickySeconds = 4f;

        /// <summary>
        /// players: position and name of each player on the slime's side. current: the threat now chosen, or null.
        /// sinceSeconds: how long the current threat has been chosen.
        /// </summary>
        public static ThreatChoice Choose((float x, float z) slime, IReadOnlyList<((float x, float z) pos, string name)> players,
            IReadOnlyList<DistractThreat> threats, DistractThreat? current, float sinceSeconds)
        {
            var none = new ThreatChoice { Reason = players.Count == 0 ? "no player on its side" : "no threat" };
            if (players.Count == 0)
            {
                float nearest = float.PositiveInfinity;
                var choice = none;
                foreach (var t in threats)
                {
                    if (t.Kind != ThreatKind.Turret) continue;
                    if (current.HasValue && current.Value.Kind == t.Kind && current.Value.Id == t.Id)
                        return new ThreatChoice { Found = true, Threat = t, Reason = "continues guarding" };
                    if (!t.Wanted) continue;
                    float distance = Dist(slime, t.Pos);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    choice = new ThreatChoice { Found = true, Threat = t, Reason = "a job slime waits on it" };
                }
                return choice;
            }
            int pi = 0;
            float pd = float.PositiveInfinity;
            for (int i = 0; i < players.Count; i++)
            {
                float d = Dist(slime, players[i].pos);
                if (d < pd) { pd = d; pi = i; }
            }
            var player = players[pi];
            int bi = -1;
            float bd = float.PositiveInfinity;
            for (int i = 0; i < threats.Count; i++)
            {
                float d = Dist(player.pos, threats[i].Pos);
                if (d < bd) { bd = d; bi = i; }
            }
            if (bi < 0) return none;
            var pick = threats[bi];
            string reason = "nearest threat";
            if (current.HasValue && !(current.Value.Kind == pick.Kind && current.Value.Id == pick.Id))
            {
                int ci = -1;
                for (int i = 0; i < threats.Count; i++)
                    if (threats[i].Kind == current.Value.Kind && threats[i].Id == current.Value.Id) { ci = i; break; }
                if (ci >= 0)
                {
                    float cd = Dist(player.pos, threats[ci].Pos);
                    if ((pick.Kind == ThreatKind.Turret && threats[ci].Held)
                        || sinceSeconds < StickySeconds || cd - bd < SwitchMarginMeters)
                    {
                        pick = threats[ci]; bd = cd; reason = "keeps its threat";
                    }
                    else reason = "a nearer threat";
                }
            }
            return new ThreatChoice { Found = true, Threat = pick, Player = player.pos, PlayerName = player.name, DistanceToPlayer = bd, Reason = reason };
        }

        public static string Line(ThreatChoice c) => c.PlayerName == null
            ? $"Distraction Slime target: Turret #{c.Threat.Id} ({c.Reason})."
            : string.Format(CultureInfo.InvariantCulture,
            "Distraction Slime target: player {0}, {1}, {2:0} m from them ({3}).", c.PlayerName, c.Threat.Kind == ThreatKind.Turret ? "Turret #" + c.Threat.Id : c.Threat.Name, c.DistanceToPlayer, c.Reason);

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
