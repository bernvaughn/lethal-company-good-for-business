using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum EatKind { Food, Monster, Refuse }

    /// <summary>A sound cue the eat show raises once. There is no gulp: a chew is a crunch.</summary>
    public enum EatCue { Chew, BigChew, No }

    /// <summary>What the slime looks like at one moment of an eat show. All values are view only.</summary>
    public struct EatPose
    {
        public bool Active;
        public bool MouthOpen;
        /// <summary>0..1 along the flight of the item into the mouth. -1 when no item flies.</summary>
        public float ItemT;
        public float ItemScale;
        /// <summary>Vertical stretch. 1 means none.</summary>
        public float Squash;
        /// <summary>0 at the mouth, 1 at the bottom. -1 when there is no bulge.</summary>
        public float BulgeT;
        public float BulgeAmp;
        public float Lunge;
        public float ShakeDegrees;
    }

    /// <summary>Pure timeline of the eating, monster-eating and refusing shows. No game types.</summary>
    public static class EatShow
    {
        public const float FoodSeconds = 1.5f;
        public const float MonsterSeconds = 2.5f;
        public const float RefuseSeconds = 0.6f;

        public static float Duration(EatKind kind)
            => kind == EatKind.Food ? FoodSeconds : kind == EatKind.Monster ? MonsterSeconds : RefuseSeconds;

        private static EatPose Idle => new EatPose { ItemT = -1f, ItemScale = 1f, Squash = 1f, BulgeT = -1f };

        private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        /// <summary>Three chews between a and b. Zero at both ends.</summary>
        private static float Chew(float t, float a, float b, float amp)
        {
            if (t < a || t > b) return 1f;
            return 1f - amp * (float)Math.Abs(Math.Sin((t - a) / (b - a) * 3f * Math.PI));
        }

        public static EatPose Sample(EatKind kind, float t)
        {
            var p = Idle;
            if (float.IsNaN(t) || t < 0f || t >= Duration(kind)) return p;
            p.Active = true;
            switch (kind)
            {
                case EatKind.Food:
                    p.MouthOpen = t < 0.65f;
                    if (t < 0.65f)
                    {
                        p.ItemT = Clamp01((t - 0.15f) / 0.5f);
                        p.ItemScale = 1f - 0.9f * p.ItemT;
                    }
                    p.Squash = Chew(t, 0.70f, 1.15f, 0.14f);
                    if (t >= 1.10f && t <= 1.45f)
                    {
                        float k = (t - 1.10f) / 0.35f;
                        p.BulgeT = k;
                        p.BulgeAmp = 0.22f * (float)Math.Sin(Math.PI * k);
                    }
                    break;
                case EatKind.Monster:
                    p.MouthOpen = t < 1.3f;
                    if (t < 1.2f) { p.ItemT = t / 1.2f; p.ItemScale = 1f - p.ItemT; }
                    p.Lunge = t < 0.4f ? t / 0.4f : t < 1.3f ? 1f : t < 1.6f ? 1f - (t - 1.3f) / 0.3f : 0f;
                    p.Squash = Chew(t, 1.3f, 2.0f, 0.22f);
                    if (t >= 1.9f)
                    {
                        float k = (t - 1.9f) / 0.6f;
                        p.BulgeT = k;
                        p.BulgeAmp = 0.4f * (float)Math.Sin(Math.PI * k);
                    }
                    break;
                default:
                    p.ShakeDegrees = 20f * (float)Math.Sin(2.0 * Math.PI * t / RefuseSeconds);
                    break;
            }
            return p;
        }

        private static readonly (float T, EatCue Cue)[] FoodCues = { (0.70f, EatCue.Chew), (0.85f, EatCue.Chew), (1.00f, EatCue.Chew) };
        private static readonly (float T, EatCue Cue)[] MonsterCues = { (1.3f, EatCue.BigChew), (1.55f, EatCue.BigChew), (1.8f, EatCue.BigChew) };
        private static readonly (float T, EatCue Cue)[] RefuseCues = { (0f, EatCue.No) };

        internal static (float T, EatCue Cue)[] CueTable(EatKind kind)
            => kind == EatKind.Food ? FoodCues : kind == EatKind.Monster ? MonsterCues : RefuseCues;

        /// <summary>False for Hurt, Scared and Dead: those faces win over the open mouth, as in SlimeEmotions.</summary>
        public static bool OpenMouthShown(SlimeEmotion current, bool mouthOpen)
            => mouthOpen && current != SlimeEmotion.Hurt && current != SlimeEmotion.Scared && current != SlimeEmotion.Dead;

        /// <summary>True when a refused item gets the head shake. Nothing held and a baby in hand show no prompt.</summary>
        public static bool ShakeFor(FeedVerdict v, bool babyInHand)
            => v != FeedVerdict.Ok && v != FeedVerdict.NothingHeld && !babyInHand;

        /// <summary>Seconds left in the show. The grow dance starts after it.</summary>
        public static float DanceStartDelay(EatShowState state, float now) => state.Remaining(now);
    }

    /// <summary>The running show of one slime. It never touches feed state. A new show restarts the old one.</summary>
    public sealed class EatShowState
    {
        private EatKind _kind;
        private float _start = float.NegativeInfinity;
        private bool _running;

        public EatKind Kind => _kind;

        public bool IsActive(float now) => _running && now - _start < EatShow.Duration(_kind);

        /// <summary>Start a show. Returns true when it cut a running show short.</summary>
        public bool Begin(EatKind kind, float now)
        {
            bool cut = IsActive(now);
            _kind = kind;
            _start = now;
            _running = true;
            return cut;
        }

        public void Cancel() => _running = false;

        public EatPose Sample(float now)
        {
            if (!IsActive(now)) return EatShow.Sample(_kind, -1f);
            return EatShow.Sample(_kind, now - _start);
        }

        public float Remaining(float now) => IsActive(now) ? EatShow.Duration(_kind) - (now - _start) : 0f;

        /// <summary>The cues crossed between prevNow (exclusive) and now (inclusive). Each fires once. Pass negative infinity as prevNow on the first frame.</summary>
        public List<EatCue> Cues(float prevNow, float now)
        {
            var list = new List<EatCue>();
            if (!_running) return list;
            float a = prevNow - _start, b = now - _start;
            if (b > EatShow.Duration(_kind)) b = EatShow.Duration(_kind);
            foreach (var (t, cue) in EatShow.CueTable(_kind))
                if (t > a && t <= b) list.Add(cue);
            return list;
        }
    }
}
