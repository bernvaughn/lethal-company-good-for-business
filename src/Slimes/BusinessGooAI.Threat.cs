using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A slime is a visible threat, so an Old Bird (RadMech) can target it through its own threat system.
    /// The component sits on the root object, as the target RPC needs. The hit box collider is on a child, so
    /// other monsters that call TryGetComponent on a collider do not find this and do not target the slime.
    /// </summary>
    public partial class BusinessGooAI : IVisibleThreat
    {
        // UNPROVEN: the closest non-player type an Old Bird plausibly handles. The owner play test proves it.
        ThreatType IVisibleThreat.type => ThreatType.ForestGiant;

        /// <summary>Always below a player, so a player in sight wins.</summary>
        int IVisibleThreat.GetThreatLevel(Vector3 seenByPosition) => 1;

        int IVisibleThreat.GetInterestLevel() => 0;

        Transform IVisibleThreat.GetThreatLookTransform() => transform;

        Transform IVisibleThreat.GetThreatTransform() => transform;

        Vector3 IVisibleThreat.GetThreatVelocity() => agent != null ? agent.velocity : Vector3.zero;

        float IVisibleThreat.GetVisibility() => ThreatDead() ? 0f : 1f;

        int IVisibleThreat.SendSpecialBehaviour(int id) => 0;

        GrabbableObject IVisibleThreat.GetHeldObject() => null!;

        bool IVisibleThreat.IsThreatDead() => ThreatDead();

        /// <summary>True when an Old Bird must drop this slime: dead, floating, captured, in the facility, or on an ignore list.</summary>
        internal bool ThreatDead()
        {
            if (isEnemyDead || IsFloating || Captured || InFacility) return true;
            var cfg = GoodForBusinessPlugin.ModConfig;
            return !OldBirdAim.Eligible(OldBirdAim.EnemyName, Kind, IsTooBig,
                SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value),
                SlimeCombat.ParseNames(cfg.MonstersThatIgnoreTooBigSlimes.Value))
                || SlimeCombat.IsHarmless(OldBirdAim.EnemyName, SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value));
        }
    }
}
