using GameNetcodeStuff;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Which player a slime faces, and whether that player is emoting (vanilla or TooManyEmotes).</summary>
    internal static class PlayerEmotes
    {
        public static bool IsEmoting(PlayerControllerB p) => p.performingEmote || Compat.TooManyEmotes.IsEmoting(p);

        public static PlayerControllerB? NearestPlayer(StartOfRound round, Vector3 pos)
        {
            PlayerControllerB? best = null;
            float bestSq = float.MaxValue;
            var players = round.allPlayerScripts;
            if (players == null) return null;
            foreach (var p in players)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                float d = (p.transform.position - pos).sqrMagnitude;
                if (d < bestSq) { bestSq = d; best = p; }
            }
            return best;
        }
    }
}
