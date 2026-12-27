using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum AttackStyle { DogLunge, GiantGrab, SpiderStrike, Generic }
    public enum Senses { Hearing, Sight }
    public enum NoticeReason { None, Noise, Sight }
    public enum AttackPhase { Idle, Approach, Windup, Hit, Recover }
    public enum SlimeNoise { None, HopLanding, Spit, Dance, Hurt }

    /// <summary>How one monster kind attacks a slime.</summary>
    public readonly struct MonsterProfile
    {
        public readonly AttackStyle Style;
        public readonly Senses Senses;
        public readonly float NoticeRange;
        public readonly float Reach;
        public readonly float WindupSeconds;
        public readonly float RecoverySeconds;
        public readonly float ApproachTimeout;

        public MonsterProfile(AttackStyle style, Senses senses, float noticeRange, float reach, float windup, float recovery, float timeout = 8f)
        {
            Style = style; Senses = senses; NoticeRange = noticeRange; Reach = reach;
            WindupSeconds = windup; RecoverySeconds = recovery; ApproachTimeout = timeout;
        }
    }

    /// <summary>Pure rules for a monster attack on a slime. Damage lands only at the hit moment of a real attack. No game types.</summary>
    public static class MonsterAttack
    {
        public const float SlimeGraceSeconds = 2f;
        public const float NoiseLifeSeconds = 1.5f;
        public const float DogBiteReach = 2.2f;
        public const float AbortRangeFactor = 1.5f;

        private static readonly MonsterProfile DogProfile = new MonsterProfile(AttackStyle.DogLunge, Senses.Hearing, 14f, 3f, 0.6f, 3f);
        private static readonly MonsterProfile GiantProfile = new MonsterProfile(AttackStyle.GiantGrab, Senses.Sight, 20f, 4f, 1f, 5f);
        private static readonly MonsterProfile SpiderProfile = new MonsterProfile(AttackStyle.SpiderStrike, Senses.Sight, 10f, 2f, 0.4f, 2f);
        private static readonly MonsterProfile GenericProfile = new MonsterProfile(AttackStyle.Generic, Senses.Sight, SlimeCombat.MeetRange, 2f, 0.5f, 2.5f);

        /// <summary>The attack profile by enemyName (case-insensitive). Any other name gets the generic one.</summary>
        public static MonsterProfile ProfileFor(string? enemyName)
        {
            var name = (enemyName ?? "").Trim();
            if (name.Equals("MouthDog", StringComparison.OrdinalIgnoreCase)) return DogProfile;
            if (name.Equals("ForestGiant", StringComparison.OrdinalIgnoreCase)) return GiantProfile;
            if (name.Equals("Bunker Spider", StringComparison.OrdinalIgnoreCase) || SlimeCombat.ParseNames(SlimeCombat.HungToDrySpiders).Contains(name)) return SpiderProfile;
            return GenericProfile;
        }

        /// <summary>A spider strike needs an attack trigger on the animator. Without one the monster uses the generic attack.</summary>
        public static AttackStyle ResolveStyle(AttackStyle style, bool hasAttackTrigger)
            => style == AttackStyle.SpiderStrike && !hasAttackTrigger ? AttackStyle.Generic : style;

        /// <summary>True when the attack shows a short lunge toward the slime and back (generic attack, and the giant, whose reach is not driven).</summary>
        public static bool Lunges(AttackStyle style) => style == AttackStyle.Generic || style == AttackStyle.GiantGrab;

        /// <summary>How far a slime noise carries.</summary>
        public static float HearingRange(SlimeNoise kind)
        {
            switch (kind)
            {
                case SlimeNoise.HopLanding: return 8f;
                case SlimeNoise.Spit: return 10f;
                case SlimeNoise.Dance: return 12f;
                case SlimeNoise.Hurt: return 14f;
                default: return 0f;
            }
        }

        /// <summary>
        /// Why a monster notices a slime. A hearing monster is blind: only a fresh slime noise inside its range counts.
        /// A sighted monster needs line of sight and range.
        /// </summary>
        public static NoticeReason Notice(MonsterProfile p, float distance, bool hasLineOfSight, SlimeNoise noise, float noiseAge)
        {
            if (p.Senses == Senses.Hearing)
            {
                if (noise == SlimeNoise.None || noiseAge < 0f || noiseAge > NoiseLifeSeconds) return NoticeReason.None;
                return distance <= HearingRange(noise) ? NoticeReason.Noise : NoticeReason.None;
            }
            return hasLineOfSight && distance <= p.NoticeRange ? NoticeReason.Sight : NoticeReason.None;
        }

        /// <summary>True when a slime hit within the grace time takes no new hit.</summary>
        public static bool InGrace(float now, float lastHitAt) => lastHitAt >= 0f && now - lastHitAt < SlimeGraceSeconds;

        /// <summary>One step of the attack. Damage happens only when the result has Hit true.</summary>
        public static (AttackPhase Next, bool Hit) Step(MonsterProfile p, AttackPhase phase, float phaseStart, float now, float distance, bool slimeAlive, bool monsterHasPlayerTarget, bool slimeInGrace)
        {
            if (phase == AttackPhase.Idle) return (AttackPhase.Idle, false);
            if (phase == AttackPhase.Recover)
                return now - phaseStart >= p.RecoverySeconds ? (AttackPhase.Idle, false) : (AttackPhase.Recover, false);
            if (!slimeAlive || monsterHasPlayerTarget || distance > p.NoticeRange * AbortRangeFactor) return (AttackPhase.Idle, false);
            switch (phase)
            {
                case AttackPhase.Approach:
                    if (now - phaseStart > p.ApproachTimeout) return (AttackPhase.Idle, false);
                    return distance <= p.Reach ? (AttackPhase.Windup, false) : (AttackPhase.Approach, false);
                case AttackPhase.Windup:
                    return now - phaseStart >= p.WindupSeconds ? (AttackPhase.Hit, false) : (AttackPhase.Windup, false);
                case AttackPhase.Hit:
                    // The hit lands only when the slime is still in reach and has no grace time. Either way the monster recovers.
                    return (AttackPhase.Recover, distance <= p.Reach && !slimeInGrace);
            }
            return (AttackPhase.Idle, false);
        }

        /// <summary>The dog bites at most one slime per lunge: the first one in bite reach.</summary>
        public static int PickDogBite(IReadOnlyList<float> distances, bool alreadyBitThisLunge)
        {
            if (alreadyBitThisLunge) return -1;
            int best = -1;
            float bestD = DogBiteReach;
            for (int i = 0; i < distances.Count; i++)
                if (distances[i] <= bestD) { best = i; bestD = distances[i]; }
            return best;
        }

        public static string LogLine(string monster, string slimeKind, int stage, NoticeReason reason, AttackStyle style, int damage)
            => $"[GoodForBusiness] Monster attack: {monster} ({style}) on {slimeKind} slime, size stage {stage}, noticed by {(reason == NoticeReason.Noise ? "noise" : "sight")}, {damage} damage.";
    }
}
