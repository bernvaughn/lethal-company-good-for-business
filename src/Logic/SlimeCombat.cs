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
        /// <summary>Monsters that leave slimes alone, by the game's enemyName. Every other monster attacks a slime it meets.</summary>
        public const string DefaultIgnored = "Flowerman,Girl,Masked,Manticoil,Docile Locust Bees,Hoarding bug,Blob,Puffer,Tulip Snake";
        /// <summary>Creatures that can never hurt a slime. A slime never turns back, flees or looks scared for them.</summary>
        public const string DefaultHarmless = "Manticoil, Docile Locust Bees, Tulip Snake";
        /// <summary>A slime always turns back for this monster, even if a user puts it on an ignore list.</summary>
        public const string AlwaysFeared = "Stegosaurus";
        /// <summary>Monsters that hurt whatever is near without targeting it. A slime always goes around them.</summary>
        public const string DefaultAlwaysKeepClear = "Stegosaurus,Red Locust Bees,Turret";
        public const string TurretName = "Turret";
        public static readonly string[] PreviousAlwaysKeepClear = { "Stegosaurus,Red Locust Bees" };
        public const string RedLocustBees = "Red Locust Bees";
        /// <summary>Hung to Dry spiders. The Jumping Spider is left out: the crew can adopt it as a pet.</summary>
        public const string HungToDrySpiders = "Old Tarantula,Orb Weaver,Ogre-faced Spider,Trapdoor Spider,Tarantula Wolf Spider";
        /// <summary>Monsters that attack a door-size grown slime but never a too-big one.</summary>
        public const string DefaultIgnoredTooBig = "Raptor,Bunker Spider,Centipede,Baboon hawk," + HungToDrySpiders + ",Jumping Spider," + RedLocustBees;
        /// <summary>Earlier defaults of the three lists. A config that still holds one is unedited and moves to the new default.</summary>
        public static readonly string[] PreviousIgnored =
        {
            "Flowerman,Girl,Masked,Manticoil,Docile Locust Bees,Hoarding bug,Blob,Puffer",
            "Flowerman,Girl,Masked,Manticoil,Docile Locust Bees,Hoarding bug,Blob",
        };
        public static readonly string[] PreviousHarmless = { "Manticoil, Docile Locust Bees" };
        public static readonly string[] PreviousIgnoredTooBig =
        {
            "Raptor,Bunker Spider,Centipede,Baboon hawk," + HungToDrySpiders + ",Jumping Spider",
            "Raptor,Bunker Spider,Centipede,Baboon hawk,Puffer," + HungToDrySpiders + ",Jumping Spider",
        };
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

        /// <summary>
        /// True when the monster attacks a slime of this kind. Every monster does, modded ones too, except those on the
        /// ignore list. Red Locust Bees spare a Bee Lover Slime. A slime never attacks a slime.
        /// </summary>
        public static bool Attacks(string? enemyName, SlimeType kind, ISet<string> ignored)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            var name = enemyName!.Trim();
            if (ignored.Contains(name)) return false;
            if (kind == SlimeType.BeeLover && string.Equals(name, RedLocustBees, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        /// <summary>True when the slime is too big and the monster is on the too-big ignore list.</summary>
        public static bool LeavesTooBigAlone(string? enemyName, bool tooBig, ISet<string> ignoredTooBig)
        {
            if (!tooBig || string.IsNullOrEmpty(enemyName)) return false;
            return ignoredTooBig.Contains(enemyName!.Trim());
        }

        /// <summary>Like the 3-argument rule, and a too-big slime is also spared by the too-big ignore list.</summary>
        public static bool Attacks(string? enemyName, SlimeType kind, bool tooBig, ISet<string> ignored, ISet<string> ignoredTooBig)
        {
            return Attacks(enemyName, kind, ignored) && !LeavesTooBigAlone(enemyName, tooBig, ignoredTooBig);
        }

        /// <summary>True when the name is on the harmless list (trimmed, case-insensitive set).</summary>
        public static bool IsHarmless(string? enemyName, ISet<string> harmless)
            => !string.IsNullOrEmpty(enemyName) && harmless.Contains(enemyName!.Trim());

        /// <summary>Like the 5-argument rule, and a harmless creature never attacks.</summary>
        public static bool Attacks(string? enemyName, SlimeType kind, bool tooBig, ISet<string> ignored, ISet<string> ignoredTooBig, ISet<string> harmless)
            => !IsHarmless(enemyName, harmless) && Attacks(enemyName, kind, tooBig, ignored, ignoredTooBig);

        /// <summary>
        /// True when the creature makes a slime turn back, flee or look scared. A harmless creature never does. The Stegosaurus
        /// always does. Any other creature does only when it can hurt this slime.
        /// </summary>
        public static bool Threatens(string? enemyName, SlimeType kind, bool tooBig, ISet<string> ignored, ISet<string> ignoredTooBig, ISet<string> harmless)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            if (IsHarmless(enemyName, harmless)) return false;
            if (string.Equals(enemyName!.Trim(), AlwaysFeared, StringComparison.OrdinalIgnoreCase)) return true;
            return Attacks(enemyName, kind, tooBig, ignored, ignoredTooBig);
        }

        /// <summary>
        /// True when a slime keeps clear of this monster by going around it, targeted or not. The monster must be on the keep-clear list.
        /// A harmless creature and an ignore-list monster are not kept clear of. The too-big ignore list does not count here.
        /// A Bee Lover Slime is never kept clear of bees.
        /// </summary>
        public static bool KeepsClearOf(string? enemyName, SlimeType kind, bool tooBig, ISet<string> keepClear, ISet<string> ignored, ISet<string> ignoredTooBig, ISet<string> harmless)
        {
            if (string.IsNullOrEmpty(enemyName) || enemyName == GooNames.EnemyName) return false;
            var name = enemyName!.Trim();
            if (!keepClear.Contains(name)) return false;
            if (IsHarmless(name, harmless) || ignored.Contains(name)) return false;
            // The too-big ignore list does not cancel keep-clear: a danger that hurts anything near it is kept clear of at any size.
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
