using GoodForBusiness.Core;

namespace GoodForBusiness
{
    /// <summary>
    /// The public API for other mods. This half holds the version and the public enums.
    /// The numbers in the enums are a promise. New values are only added at the end.
    /// </summary>
    public static partial class GoodForBusinessAPI
    {
        /// <summary>Goes up by one when a later version adds to the API. A property, so a calling mod reads the installed value.</summary>
        public static int ApiVersion => 3;

        /// <summary>The kind of a slime. None (0) means the object is not a slime.</summary>
        public enum SlimeKind
        {
            None = 0,
            Equipment = 1,
            BeeLover = 2,
            Medic = 3,
            Lantern = 4,
            Scout = 5,
            // 6 was Banana. 7 was Prospector. 8 was Battery. They are retired. Never reuse them.
            Rescue = 9,
            Porter = 10,
            Scavenger = 11,
            Casino = 12,
            Distraction = 13,
            Cooking = 14,
            Forager = 15
        }

        /// <summary>Why a slime did the happy dance. The numbers are a promise.</summary>
        public enum DanceReason
        {
            ItemMade = 0,
            // 1 was ProspectorDone. Never reuse it.
            MedicBite = 2,
            ScoutReachedMain = 3,
            BeehiveFound = 4,
            LanternInside = 5,
            GrewStage = 6,
            BecameGrown = 7,
            Rescued = 8,
            CasinoJackpot = 9,
            AteFromMedic = 10,
            Distracting = 11,
            LandedOnMoon = 12,
            ScoutUnlockedDoor = 13
        }

        internal static DanceReason ToApi(Logic.DanceReason reason) => (DanceReason)(int)reason;

        /// <summary>The kind of hold on a slime. The numbers are a promise.</summary>
        public enum SlimeHold
        {
            None = 0,
            Hostile = 1,
            Friendly = 2
        }

        internal static SlimeHold ToApi(Logic.HoldKind kind) => (SlimeHold)(int)kind;
        internal static Logic.HoldKind FromApi(SlimeHold kind) => (Logic.HoldKind)(int)kind;

        /// <summary>The face a slime shows.</summary>
        public enum SlimeEmotion
        {
            Happy = 0,
            Excited = 1,
            Sad = 2,
            Scared = 3,
            Hurt = 4,
            Watching = 6
        }

        internal static SlimeKind ToApi(SlimeType kind)
        {
            switch (kind)
            {
                case SlimeType.Equipment: return SlimeKind.Equipment;
                case SlimeType.BeeLover: return SlimeKind.BeeLover;
                case SlimeType.Medic: return SlimeKind.Medic;
                case SlimeType.Lantern: return SlimeKind.Lantern;
                case SlimeType.Scout: return SlimeKind.Scout;
                case SlimeType.Rescue: return SlimeKind.Rescue;
                case SlimeType.Porter: return SlimeKind.Porter;
                case SlimeType.Scavenger: return SlimeKind.Scavenger;
                case SlimeType.Casino: return SlimeKind.Casino;
                case SlimeType.Distraction: return SlimeKind.Distraction;
                case SlimeType.Cooking: return SlimeKind.Cooking;
                case SlimeType.Forager: return SlimeKind.Forager;
                default: return SlimeKind.None;
            }
        }

        internal static SlimeEmotion ToApi(Logic.SlimeEmotion emotion)
        {
            switch (emotion)
            {
                case Logic.SlimeEmotion.Excited: return SlimeEmotion.Excited;
                case Logic.SlimeEmotion.Sad: return SlimeEmotion.Sad;
                case Logic.SlimeEmotion.Scared: return SlimeEmotion.Scared;
                case Logic.SlimeEmotion.Hurt: return SlimeEmotion.Hurt;
                case Logic.SlimeEmotion.Watching: return SlimeEmotion.Watching;
                default: return SlimeEmotion.Happy;
            }
        }

        internal static Logic.SlimeEmotion FromApi(SlimeEmotion emotion)
        {
            switch (emotion)
            {
                case SlimeEmotion.Excited: return Logic.SlimeEmotion.Excited;
                case SlimeEmotion.Sad: return Logic.SlimeEmotion.Sad;
                case SlimeEmotion.Scared: return Logic.SlimeEmotion.Scared;
                case SlimeEmotion.Hurt: return Logic.SlimeEmotion.Hurt;
                case SlimeEmotion.Watching: return Logic.SlimeEmotion.Watching;
                default: return Logic.SlimeEmotion.Happy;
            }
        }
    }
}
