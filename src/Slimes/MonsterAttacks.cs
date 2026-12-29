using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. A monster hurts a slime only through a real attack it chooses and shows: approach, wind-up, hit, recovery.
    /// Contact alone does nothing. The dog uses its own hearing and lunge: it bites one slime per lunge.
    /// </summary>
    public static class MonsterAttacks
    {
        private sealed class State
        {
            public BusinessGooAI Goo = null!;
            public AttackPhase Phase;
            public float PhaseStart;
            public NoticeReason Reason;
            public MonsterProfile Profile;
            public AttackStyle Style;
            public bool Moved;
        }

        private static readonly Dictionary<EnemyAI, State> Active = new Dictionary<EnemyAI, State>();
        private static readonly Dictionary<MouthDogAI, bool> DogBit = new Dictionary<MouthDogAI, bool>();
        private static readonly Dictionary<BusinessGooAI, (MouthDogAI dog, float at)> DogHeard = new Dictionary<BusinessGooAI, (MouthDogAI, float)>();
        private const float DogTargetSeconds = 4f;
        private static readonly List<EnemyAI> Dead = new List<EnemyAI>();
        private static int _lastFrame = -1;

        private static string NameOf(EnemyAI m) => m.enemyType != null ? m.enemyType.enemyName : m.GetType().Name;

        private static bool HasPlayerTarget(EnemyAI m)
        {
            if (m.targetPlayer != null) return true;
            return m is ForestGiantAI g && g.chasingPlayer != null;
        }

        /// <summary>
        /// The monster that is after this slime: it approaches, winds up or hits. A dog counts while it heard this slime in the last 4 s
        /// and is hunting or lunging. Null when none.
        /// </summary>
        public static EnemyAI? TargetOf(BusinessGooAI goo)
        {
            foreach (var pair in Active)
            {
                var m = pair.Key;
                if (m == null || m.isEnemyDead || pair.Value.Goo != goo) continue;
                var ph = pair.Value.Phase;
                if (ph == AttackPhase.Approach || ph == AttackPhase.Windup || ph == AttackPhase.Hit) return m;
            }
            if (DogHeard.TryGetValue(goo, out var heard))
            {
                var dog = heard.dog;
                if (dog != null && !dog.isEnemyDead && Time.time - heard.at < DogTargetSeconds && (dog.currentBehaviourStateIndex >= 1 || dog.inLunge)) return dog;
            }
            return null;
        }

        public static bool IsBusy(EnemyAI monster) => Active.ContainsKey(monster);

        /// <summary>A non-dog monster noticed a slime. An idle monster takes it as its target.</summary>
        public static void Offer(EnemyAI monster, BusinessGooAI goo, NoticeReason reason)
        {
            if (monster is MouthDogAI || monster is RadMechAI) return;
            if (!monster.IsOwner || monster.isEnemyDead || goo.isEnemyDead || goo.Captured || goo.IsFloating) return;
            if (HasPlayerTarget(monster)) return;
            if (Active.ContainsKey(monster)) return;
            Active[monster] = new State { Goo = goo, Phase = AttackPhase.Approach, PhaseStart = Time.time, Reason = reason, Profile = MonsterAttack.ProfileFor(NameOf(monster)) };
            var st = Active[monster];
            st.Style = MonsterAttack.ResolveStyle(st.Profile.Style, st.Profile.Style != AttackStyle.SpiderStrike || FindAttackTrigger(monster) != null);
        }

        /// <summary>A slime made a noise. Each host-owned dog in hearing range that attacks this slime hears it through its own hearing.</summary>
        public static void FeedDogs(BusinessGooAI goo, SlimeNoise kind)
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return;
            var pos = goo.transform.position;
            float range = MonsterAttack.HearingRange(kind);
            foreach (var m in round.SpawnedEnemies)
            {
                var dog = m as MouthDogAI;
                if (dog == null || dog.isEnemyDead || !dog.IsOwner) continue;
                if (dog.currentBehaviourStateIndex > 1 || dog.inLunge || dog.endingLunge) continue;
                if (Vector3.Distance(dog.transform.position, pos) > range) continue;
                if (!AttacksSlime(dog, goo)) continue;
                dog.DetectNoise(pos, 0.6f, 0, 50000 + (int)(goo.NetworkObjectId % 10000));
                DogHeard[goo] = (dog, Time.time);
            }
        }

        private static bool AttacksSlime(EnemyAI monster, BusinessGooAI goo)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            return SlimeCombat.Attacks(NameOf(monster), goo.Kind, goo.IsTooBig, SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value),
                SlimeCombat.ParseNames(cfg.MonstersThatIgnoreTooBigSlimes.Value), SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value));
        }

        /// <summary>Once per frame on the host.</summary>
        public static void Tick()
        {
            if (Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;
            try
            {
                TickDogs();
                TickOthers();
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Monster attack tick problem: {e.Message}"); }
        }

        private static void TickDogs()
        {
            var round = RoundManager.Instance;
            if (round == null || round.SpawnedEnemies == null) return;
            foreach (var m in round.SpawnedEnemies)
            {
                var dog = m as MouthDogAI;
                if (dog == null || dog.isEnemyDead || !dog.IsOwner) continue;
                if (!dog.inLunge) { DogBit.Remove(dog); continue; }
                DogBit.TryGetValue(dog, out bool bit);
                if (bit || dog.mouthGrip == null) continue;
                var mouth = dog.mouthGrip.position;
                BusinessGooAI? best = null;
                float bestD = MonsterAttack.DogBiteReach;
                foreach (var goo in GooSpawner.Live)
                {
                    if (goo == null || goo.isEnemyDead || goo.Captured || goo.IsFloating) continue;
                    float d = Vector3.Distance(goo.transform.position + Vector3.up * 0.3f, mouth);
                    if (d > bestD) continue;
                    if (!AttacksSlime(dog, goo) && !Lures(dog, goo)) continue;
                    best = goo; bestD = d;
                }
                if (best == null) continue;
                DogBit[dog] = true;
                Bite(dog, best);
            }
        }

        private static bool Lures(EnemyAI dog, BusinessGooAI goo)
        {
            if (goo.Kind != SlimeType.Distraction) return false;
            var cfg = GoodForBusinessPlugin.ModConfig;
            return DistractRoute.Draws(NameOf(dog), SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value),
                SlimeCombat.Merge(SlimeCombat.ParseNames(cfg.DistractionNeverDistracts.Value), SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value)))
                && (!goo.IsTooBig || DistractRoute.HoldsTooBig(NameOf(dog), SlimeCombat.ParseNames(cfg.MonstersThatIgnoreTooBigSlimes.Value)));
        }

        private static void Bite(MouthDogAI dog, BusinessGooAI goo)
        {
            goo.ShowMonsterAttack(dog, (int)AttackStyle.DogLunge, (int)AttackPhase.Hit);
            if (goo.Kind == SlimeType.Distraction && goo.IsTooBig && Lures(dog, goo))
            {
                goo.BeginHold(dog); // held, not hurt
                return;
            }
            if (MonsterAttack.InGrace(Time.time, goo.LastMonsterHitAt)) return;
            DealHit(dog, goo, NoticeReason.Noise, AttackStyle.DogLunge);
        }

        private static void DealHit(EnemyAI monster, BusinessGooAI goo, NoticeReason reason, AttackStyle style)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            int dmg = cfg.MonsterHitDamage.Value;
            goo.LastMonsterHitAt = Time.time;
            goo.EndDanceStates("the slime is hit");
            int stage = goo.SizeStage.Value;
            var kind = goo.Kind;
            goo.TakeHit(dmg, monster);
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo(MonsterAttack.LogLine(NameOf(monster), kind.ToString(), stage, reason, style, dmg));
        }

        private static void TickOthers()
        {
            if (Active.Count == 0) return;
            Dead.Clear();
            foreach (var pair in Active)
            {
                var monster = pair.Key;
                var s = pair.Value;
                if (monster == null || monster.isEnemyDead) { Dead.Add(monster!); continue; }
                var goo = s.Goo;
                bool alive = goo != null && !goo.isEnemyDead && !goo.Captured && !goo.IsFloating;
                float dist = alive ? Vector3.Distance(Flat(monster.transform.position), Flat(goo!.transform.position)) : 999f;
                bool grace = alive && MonsterAttack.InGrace(Time.time, goo!.LastMonsterHitAt);
                var (next, hit) = MonsterAttack.Step(s.Profile, s.Phase, s.PhaseStart, Time.time, dist, alive, HasPlayerTarget(monster), grace);
                if (alive && s.Phase != AttackPhase.Recover) Face(monster, goo!.transform.position);
                if (next != s.Phase)
                {
                    OnEnter(monster, s, next, alive ? goo : null);
                    s.Phase = next;
                    s.PhaseStart = Time.time;
                }
                else if (s.Phase == AttackPhase.Approach && alive) SafeDestination(monster, goo!.transform.position);
                if (hit && alive) DealHit(monster, goo!, s.Reason, s.Style);
                if (next == AttackPhase.Idle) { Release(monster); Dead.Add(monster); }
            }
            foreach (var m in Dead) if (m != null) Active.Remove(m); else CleanNulls();
        }

        private static void CleanNulls()
        {
            var gone = new List<EnemyAI>();
            foreach (var k in Active.Keys) if (k == null) gone.Add(k);
            foreach (var k in gone) Active.Remove(k);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private static void SafeDestination(EnemyAI m, Vector3 p)
        {
            try { m.SetDestinationToPosition(p); } catch { /* best effort */ }
        }

        private static void Face(EnemyAI m, Vector3 p)
        {
            var d = p - m.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            m.transform.rotation = Quaternion.Slerp(m.transform.rotation, Quaternion.LookRotation(d), 0.3f);
        }

        private static void OnEnter(EnemyAI monster, State s, AttackPhase next, BusinessGooAI? goo)
        {
            try
            {
                if (next == AttackPhase.Windup && monster.agent != null) monster.agent.isStopped = true;
                if (goo != null && (next == AttackPhase.Windup || next == AttackPhase.Hit))
                    goo.ShowMonsterAttack(monster, (int)s.Style, (int)next);
                if (next == AttackPhase.Hit && MonsterAttack.Lunges(s.Style) && monster.agent != null && goo != null)
                {
                    var d = goo.transform.position - monster.transform.position; d.y = 0f;
                    monster.agent.Move(d.normalized * Mathf.Min(1f, d.magnitude)); // short lunge; the monster's own sync carries it
                    s.Moved = true;
                }
                if (next == AttackPhase.Recover && s.Moved && monster.agent != null)
                {
                    monster.agent.Move(-monster.transform.forward * 0.8f); // and back
                    s.Moved = false;
                }
                if (next == AttackPhase.Recover && s.Style != AttackStyle.GiantGrab && monster.agent != null) monster.agent.isStopped = false;
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Monster attack step problem: {e.Message}"); }
        }

        private static void Release(EnemyAI monster)
        {
            try { if (monster.agent != null) monster.agent.isStopped = false; } catch { /* best effort */ }
        }

        private static string? FindAttackTrigger(EnemyAI monster)
        {
            if (monster.creatureAnimator == null) return null;
            foreach (var p in monster.creatureAnimator.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger && p.name.IndexOf("attack", StringComparison.OrdinalIgnoreCase) >= 0)
                    return p.name;
            return null;
        }

        private static readonly HashSet<string> NoClipLogged = new HashSet<string>();

        private static AudioClip? BiteClip(EnemyAI monster, AttackStyle style)
        {
            if (monster is MouthDogAI dog) return dog.killPlayerSFX;
            if (style == AttackStyle.SpiderStrike && monster is SandSpiderAI spider && spider.attackSFX != null) return spider.attackSFX;
            return monster.enemyType != null ? monster.enemyType.hitBodySFX : null;
        }

        /// <summary>Every peer. Wind-up and bite visuals and sounds.</summary>
        public static void PlayAttackVisual(EnemyAI monster, AttackStyle style, AttackPhase phase)
        {
            if (phase == AttackPhase.Hit)
            {
                var clip = BiteClip(monster, style);
                if (clip != null && monster.creatureSFX != null) monster.creatureSFX.PlayOneShot(clip);
                else if (NoClipLogged.Add(NameOf(monster)))
                    GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] No bite sound found for {NameOf(monster)}.");
                return;
            }
            if (phase == AttackPhase.Windup && style == AttackStyle.SpiderStrike && monster.creatureAnimator != null)
            {
                var trigger = FindAttackTrigger(monster);
                if (trigger != null) monster.creatureAnimator.SetTrigger(trigger);
            }
        }
    }
}
