using System;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum ManeaterVerdict { NotManeater, Off, Ok, TooSmall, Full, NotBaby, NotHeld }

    /// <summary>
    /// A grown slime eats the held baby Maneater. Pure logic. The game code fills in the flags.
    /// The vanilla types are found by name, so a game update that renames them turns the feature off.
    /// </summary>
    public static class ManeaterMeal
    {
        public const int FoodDefault = 40;
        public const string FeedTip = "Feed the Maneater: [E]";
        public const string TooSmallTip = "Too small to eat that";
        public const string FullTip = "Fully grown";
        public const string PropType = "CaveDwellerPhysicsProp";
        public const string EnemyType = "CaveDwellerAI";
        public const string PropField = "caveDwellerScript";
        public const string TransformField = "inTransformingAnimation";

        /// <summary>Every vanilla member the feature needs, by name.</summary>
        public static readonly string[] RequiredMembers = { PropType, EnemyType, PropType + "." + PropField, EnemyType + "." + TransformField };

        /// <summary>The first member the game lacks, or null when all are there.</summary>
        public static string? MissingMember(Func<string, bool> has)
        {
            foreach (var m in RequiredMembers) if (!has(m)) return m;
            return null;
        }

        /// <summary>The exact vanilla prop type. A subclass (another mod's creature) is not the vanilla baby.</summary>
        public static bool IsVanillaProp(Type itemType, Type? propType) => propType != null && itemType == propType;

        /// <summary>The baby is state 0, not in its transform animation, and alive. Only a baby a player holds is food.</summary>
        public static ManeaterVerdict Check(bool enabled, bool typesBound, bool isVanillaProp, bool heldByFeeder,
            int behaviourState, bool transforming, bool enemyDead, bool slimeGrown, bool slimeFull)
        {
            if (!isVanillaProp) return ManeaterVerdict.NotManeater;
            if (!enabled || !typesBound) return ManeaterVerdict.Off;
            if (!heldByFeeder) return ManeaterVerdict.NotHeld;
            if (behaviourState != 0 || transforming || enemyDead) return ManeaterVerdict.NotBaby;
            if (!slimeGrown) return ManeaterVerdict.TooSmall;
            if (slimeFull) return ManeaterVerdict.Full;
            return ManeaterVerdict.Ok;
        }

        /// <summary>The food is the setting as written. No food bonus and no Casino roll.</summary>
        public static int Food(int setting) => setting;

        /// <summary>The prompt text for a verdict that shows one. Empty when the prompt goes away.</summary>
        public static string TipFor(ManeaterVerdict v, bool tooBigNext = false)
        {
            switch (v)
            {
                case ManeaterVerdict.Ok: return tooBigNext ? FeedTip + FeedRules.TooBigWarning : FeedTip;
                case ManeaterVerdict.TooSmall: return TooSmallTip;
                case ManeaterVerdict.Full: return FullTip;
                default: return "";
            }
        }

        public static string LogLine(string player, string slimeKind, int food)
            => string.Format(CultureInfo.InvariantCulture, "Slime ate a baby Maneater from {0}: food {1} ({2})", player, food, slimeKind);

        public static string MissingLine(string member)
            => "Baby Maneater feeding is off: the game has no " + member + ".";
    }

    /// <summary>Decides once whether the vanilla members exist. It writes one log line on a miss, however often it is asked.</summary>
    public sealed class ManeaterBinding
    {
        private readonly Func<string, bool> _has;
        private readonly Action<string> _warn;
        private bool? _available;

        public ManeaterBinding(Func<string, bool> has, Action<string> warn) { _has = has; _warn = warn; }

        public bool Available
        {
            get
            {
                if (_available.HasValue) return _available.Value;
                var missing = ManeaterMeal.MissingMember(_has);
                if (missing != null) _warn(ManeaterMeal.MissingLine(missing));
                _available = missing == null;
                return _available.Value;
            }
        }
    }
}
