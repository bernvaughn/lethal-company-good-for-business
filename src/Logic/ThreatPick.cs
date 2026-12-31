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
        /// <summary>The turret is held and a slime is in its fire or on its way under the hold. The holder keeps it.</summary>
        public bool Protects;
        /// <summary>Another Distraction Slime already guards this turret or leads this monster.</summary>
        public bool Taken;
        /// <summary>A turret that fired in the last 30 s of not being held.</summary>
        public bool FiredRecently;
        /// <summary>A turret that hit or aimed at a slime in the last 5 s.</summary>
        public bool ShotSlime;
        /// <summary>This slime is the nearest free one to the turret that shoots a slime.</summary>
        public bool Rescuer;
        /// <summary>A monster that chases a player.</summary>
        public bool ChasesPlayer;
        /// <summary>A monster near a working slime.</summary>
        public bool NearWorker;
        public string Name;
        public (float x, float z) Pos;
        /// <summary>The player this monster attacks, when known. The distance and the choice use this player.</summary>
        public bool HasVictim;
        public (float x, float z) Victim;
        public string? VictimName;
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
                    if (t.Taken) continue;
                    if (current.HasValue && current.Value.Kind == t.Kind && current.Value.Id == t.Id)
                        return new ThreatChoice { Found = true, Threat = t, Reason = "continues guarding" };
                    if (!t.Wanted && !(t.ShotSlime && t.Rescuer)) continue;
                    float distance = Dist(slime, t.Pos);
                    if (distance >= nearest) continue;
                    nearest = distance;
                    choice = new ThreatChoice { Found = true, Threat = t, Reason = t.Wanted ? "a job slime waits on it" : "a slime is being shot" };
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
            // A turret that shoots a slime goes first when no player is in its reach. A chasing monster still wins.
            int ri = -1;
            float rd = float.PositiveInfinity;
            bool chaser = false;
            for (int i = 0; i < threats.Count; i++)
            {
                var t = threats[i];
                if (t.Taken) continue;
                float d = Dist(player.pos, t.Pos);
                if (t.Kind == ThreatKind.Monster && t.ChasesPlayer) chaser = true;
                if (t.Kind == ThreatKind.Turret && t.ShotSlime && t.Rescuer && !AnyPlayerNear(players, t.Pos))
                {
                    float sd = Dist(slime, t.Pos);
                    if (sd < rd) { rd = sd; ri = i; }
                }
                if (d < bd) { bd = d; bi = i; }
            }
            if (bi < 0) return none;
            string reason = "nearest threat";
            // A monster that attacks a player beats every turret. The nearest one to its victim goes first.
            int ai = -1;
            float ad = float.PositiveInfinity;
            for (int i = 0; i < threats.Count; i++)
            {
                var t = threats[i];
                if (t.Taken || t.Kind != ThreatKind.Monster || !t.ChasesPlayer) continue;
                float d = Dist(t.HasVictim ? t.Victim : player.pos, t.Pos);
                if (d < ad) { ad = d; ai = i; }
            }
            if (ai >= 0 && threats[ai].HasVictim)
            {
                var vp = threats[ai];
                return new ThreatChoice { Found = true, Threat = vp, Player = vp.Victim, PlayerName = vp.VictimName ?? "", DistanceToPlayer = ad, Reason = "a player is under attack" };
            }
            if (ri >= 0 && !(threats[bi].Kind == ThreatKind.Monster && threats[bi].ChasesPlayer) && !chaser)
            {
                bi = ri; bd = Dist(player.pos, threats[ri].Pos); reason = "a slime is being shot";
            }
            var pick = threats[bi];
            if (current.HasValue && !(current.Value.Kind == pick.Kind && current.Value.Id == pick.Id))
            {
                foreach (var t in threats)
                    if (t.Kind == ThreatKind.Turret && t.Id == current.Value.Id && current.Value.Kind == ThreatKind.Turret && t.Protects && !t.Taken)
                        return new ThreatChoice { Found = true, Threat = t, Player = player.pos, PlayerName = player.name, DistanceToPlayer = Dist(player.pos, t.Pos), Reason = "keeps the turret: a slime is in its fire" };
            }
            if (current.HasValue && !(current.Value.Kind == pick.Kind && current.Value.Id == pick.Id))
            {
                int ci = -1;
                for (int i = 0; i < threats.Count; i++)
                    if (threats[i].Kind == current.Value.Kind && threats[i].Id == current.Value.Id) { ci = i; break; }
                if (ci >= 0 && !threats[ci].Taken)
                {
                    float cd = Dist(player.pos, threats[ci].Pos);
                    var cur = threats[ci];
                    bool stays = cur.Kind == ThreatKind.Turret && !cur.Taken && (cur.FiredRecently || cur.ShotSlime)
                        && pick.Kind == ThreatKind.Monster && !pick.ChasesPlayer && !pick.NearWorker;
                    if (stays)
                    {
                        pick = cur; bd = cd; reason = "keeps the turret: the monster threatens nobody";
                    }
                    else if ((pick.Kind == ThreatKind.Turret && threats[ci].Held)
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

        private static bool AnyPlayerNear(IReadOnlyList<((float x, float z) pos, string name)> players, (float x, float z) p)
        {
            foreach (var pl in players) if (Dist(pl.pos, p) <= TurretCone.FireMeters) return true;
            return false;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
