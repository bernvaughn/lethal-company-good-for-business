using GameNetcodeStuff;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Client helper. What clings to the local player now. Cached for 0.2 s.</summary>
    internal static class ClingerLocal
    {
        private static float _next;
        private static bool _has, _flea;

        /// <summary>True when something clings to the local player. <paramref name="flea"/> is true for a Snare Flea (it wins over snakes).</summary>
        public static bool Find(PlayerControllerB? local, out bool flea)
        {
            if (Time.time >= _next)
            {
                _next = Time.time + 0.2f;
                _has = _flea = false;
                try
                {
                    if (local != null && !local.isPlayerDead)
                    {
                        foreach (var c in ClingerMeal.OrEmpty(CentipedeAI.allCentipedes))
                            if (c != null && !c.isEnemyDead && c.clingingToPlayer == local) { _has = _flea = true; break; }
                        if (!_has)
                            foreach (var s in Object.FindObjectsOfType<FlowerSnakeEnemy>())
                                if (s != null && !s.isEnemyDead && s.clingingToPlayer == local) { _has = true; break; }
                    }
                }
                catch (System.Exception e) { _has = _flea = false; ClingerSafe.Warn("local find", e); }
            }
            flea = _flea;
            return _has;
        }
    }
}
