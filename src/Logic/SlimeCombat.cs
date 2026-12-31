using System;
using System.Collections.Generic;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum HitReaction { None, Flee, FightBack }

    /// <summary>Settings for the flee or fight-back decision.</summary>
    public class CombatSettings
    {
        public int FightBackMinStage = 2;
        public int FightBackDamage = 1;
        public ISet<SlimeType> FightBackKinds = new HashSet<SlimeType>();
    }

    /// <summary>Pure rules for how a slime reacts to a hit and which monsters attack slimes. No game types.</summary>
    public static class SlimeCombat
    {
        /// <summary>Creatures that do not attack players. The mod treats them as no threat: no fear, no damage to slimes, never drawn by a Distraction Slime.</summary>
        public const string DefaultNotHostile = "Manticoil, Docile Locust Bees, Tulip Snake, Jumping Spider, Crystal Ray, Stingray";
        /// <summary>A slime always turns back for this monster, even if a user puts it on the not-hostile list.</summary>
        public const string AlwaysFeared = "Stegosaurus";
        /// <summary>Monsters that hurt whatever is near without targeting it. A slime always goes around them.</summary>
        public const string DefaultAlwaysKeepClear = "Stegosaurus,Red Locust Bees,Turret";
        public const string TurretName = "Turret";
        public const string RedLocustBees = "Red Locust Bees";
        /// <summary>Hung to Dry spiders. The Jumping Spider is left out: the crew can adopt it as a pet.</summary>
        // "Old Tarantula" is deprecated in Hung to Dry: it is never placed on a moon any more. "Tarantula Wolf Spider" is the
        // one that matters. The name stays for old versions (Hung to Dry author, PR 366, 2026-12-31).
        public const string HungToDrySpiders = "Old Tarantula,Orb Weaver,Ogre-faced Spider,Trapdoor Spider,Tarantula Wolf Spider";
        public const float ScaredRefreshSeconds = 1f;
        public const string DefaultKinds = "Equipment,BeeLover,Lantern,Scout";
        public const float MeetRange = 8f;
        public const float ReachDefault = 2f;
        public const float ReachGiant = 4f;
        public const float ScanSeconds = 0.5f;
        public const float FightBackCooldownSeconds = 1f;
        public const float FleeSeconds = 6f;

        /// <summary>
        /// Small slimes, and kinds that may not fight, flee. A large slime hits back only at a monster.
        /// A large slime hit by a player or an explosion does nothing. It never hurts a player.
        /// </summary>
        public static HitReaction React(int sizeStage, SlimeType kind, bool attackerIsMonster, CombatSettings s)
        {
            bool canFight = sizeStage >= s.FightBackMinStage && s.FightBackDamage > 0 && s.FightBackKinds.Contains(kind);
            if (!canFight) return HitReaction.Flee;
            return attackerIsMonster ? HitReaction.FightBack : HitReaction.None;
        }

        /// <summary>Case-insensitive set of names. Trims and drops empty entries.</summary>
        public static ISet<string> ParseNames(string? text)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (text == null) return set;
            foreach (var part in text.Split(','))
            {
                var t = part.Trim();
                if (t.Length > 0) set.Add(t);
            }
            return set;
        }

        private static readonly Dictionary<string, ISet<string>> NameCache = new Dictionary<string, ISet<string>>();
        private static readonly Dictionary<(string, string), ISet<string>> MergeCache = new Dictionary<(string, string), ISet<string>>();

        /// <summary>
        /// The same set as <see cref="ParseNames"/>, parsed once per distinct text. The caller must not change the set.
        /// For per-frame and per-interval paths: the setting is still read as written each time, only the parse is cached.
        /// </summary>
        public static ISet<string> ParseNamesCached(string? text)
        {
            string key = text ?? "";
            if (NameCache.TryGetValue(key, out var set)) return set;
            if (NameCache.Count >= 64) NameCache.Clear();
            return NameCache[key] = ParseNames(text);
        }

        /// <summary>The merge of two name lists, built once per distinct pair of texts. The caller must not change the set.</summary>
        public static ISet<string> MergeNamesCached(string? a, string? b)
        {
            var key = (a ?? "", b ?? "");
            if (MergeCache.TryGetValue(key, out var set)) return set;
            if (MergeCache.Count >= 64) MergeCache.Clear();
            return MergeCache[key] = Merge(ParseNamesCached(a), ParseNamesCached(b));
        }

        /// <summary>True when the name is on the not-hostile list (trimmed, case-insensitive set).</summary>
        public static bool IsNotHostile(string? enemyName, ISet<string> notHostile)
            => !string.IsNullOrEmpty(enemyName) && notHostile.Contains(enemyName!.Trim());

        /// <summary>
        /// True when the settings permit damage from this monster: it is not on the not-hostile list, and Red Locust Bees
        /// spare a Bee Lover Slime. A slime never attacks a slime.
        /// </summary>
        public static bool Attacks(string? enemyName, SlimeType kind, ISet<string> notHostile)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            var name = enemyName!.Trim();
            if (notHostile.Contains(name)) return false;
            if (kind == SlimeType.BeeLover && string.Equals(name, RedLocustBees, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        /// <summary>True when the monster has an attack the game aims at creatures, and the settings permit it.</summary>
        public static bool CanHurt(string? name, SlimeType kind, ISet<string> notHostile, bool hasAttack)
            => hasAttack && Attacks(name, kind, notHostile);

        /// <summary>
        /// True when the creature makes a slime turn back, flee or look scared. A not-hostile creature never does. The Stegosaurus
        /// always does. Any other creature does only when it can hurt this slime.
        /// </summary>
        public static bool Threatens(string? enemyName, SlimeType kind, ISet<string> notHostile, bool hasAttack)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            if (IsNotHostile(enemyName, notHostile)) return false;
            if (string.Equals(enemyName!.Trim(), AlwaysFeared, StringComparison.OrdinalIgnoreCase)) return true;
            return CanHurt(enemyName, kind, notHostile, hasAttack);
        }

        /// <summary>
        /// True when a slime keeps clear of this monster by going around it, targeted or not. The monster must be on the keep-clear list.
        /// A not-hostile creature is not kept clear of. A Bee Lover Slime is never kept clear of bees.
        /// </summary>
        public static bool KeepsClearOf(string? enemyName, SlimeType kind, ISet<string> keepClear, ISet<string> notHostile)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            var name = enemyName!.Trim();
            if (!keepClear.Contains(name)) return false;
            if (notHostile.Contains(name)) return false;
            if (kind == SlimeType.BeeLover && name.EndsWith("Bees", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        /// <summary>A new set with the names of both.</summary>
        public static ISet<string> Merge(ISet<string> a, ISet<string> b)
        {
            var set = new HashSet<string>(a, StringComparer.OrdinalIgnoreCase);
            set.UnionWith(b);
            return set;
        }

        /// <summary>Slime kinds by name. Unknown names are skipped.</summary>
        public static ISet<SlimeType> ParseKinds(string? text)
        {
            var set = new HashSet<SlimeType>();
            if (text == null) return set;
            foreach (var part in text.Split(','))
                if (SlimeKinds.TryParse(part.Trim(), out var k)) set.Add(k);
            return set;
        }

        /// <summary>True when the monster is on the list. A slime never attacks a slime.</summary>
        public static bool CanAttack(string? enemyName, ISet<string> list)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            return list.Contains(enemyName!);
        }

        /// <summary>How far a monster reaches to hit a slime.</summary>
        public static float Reach(string? enemyName)
        {
            return string.Equals(enemyName, "ForestGiant", StringComparison.OrdinalIgnoreCase) ? ReachGiant : ReachDefault;
        }
    }
}
