using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The pure rules of the Distraction Slime's mini beam: which targets get one, how it fades, where a wall cuts it,
    /// how wide it is and how it pulses. The scene code only draws what these say.
    /// </summary>
    public static class DistractBeamRules
    {
        /// <summary>The Distraction band colour of the slime's beacon light.</summary>
        public static readonly (float r, float g, float b) Cyan = (0.2f, 0.95f, 1f);
        public enum BeamEnd { Aim, Centre, Body }

        public static BeamEnd EndPoint(bool turret, bool hasAim, bool hasCentre)
        {
            if (turret && hasAim) return BeamEnd.Aim;
            if (turret && hasCentre) return BeamEnd.Centre;
            return BeamEnd.Body;
        }

        public const float FadeSeconds = 0.3f;
        public const int MaxTurrets = 4;
        public const float BaseWidth = 0.04f;
        public const float GlowMeters = 0.25f;
        /// <summary>A wall hit this close to the target is the target's own body, not a wall.</summary>
        public const float WallMargin = 0.5f;
        public const float RecastSeconds = 0.1f;

        /// <summary>The ids of up to <see cref="MaxTurrets"/> turrets, nearest first. A tie goes to the lower id. 0 is no turret.</summary>
        public static List<ulong> PickTurrets(IList<(ulong id, float meters)> turrets)
        {
            var list = new List<(ulong id, float meters)>();
            if (turrets != null)
                foreach (var t in turrets)
                    if (t.id != 0UL && !list.Exists(x => x.id == t.id)) list.Add(t);
            list.Sort((a, b) => a.meters != b.meters ? a.meters.CompareTo(b.meters) : a.id.CompareTo(b.id));
            var ids = new List<ulong>();
            for (int i = 0; i < list.Count && i < MaxTurrets; i++) ids.Add(list[i].id);
            return ids;
        }

        /// <summary>Every id that gets a beam: the held monster first (if any), then the turrets.</summary>
        public static List<ulong> Pick(ulong monsterId, IList<(ulong id, float meters)> turrets)
        {
            var ids = PickTurrets(turrets);
            if (monsterId != 0UL) { ids.RemoveAll(x => x == monsterId); ids.Insert(0, monsterId); }
            return ids;
        }

        /// <summary>The beam level after dt seconds: full at once while on, linear to 0 over <see cref="FadeSeconds"/> when off.</summary>
        public static float Fade(float level, bool on, float dt)
        {
            if (on) return 1f;
            if (dt < 0f) dt = 0f;
            float next = level - dt / FadeSeconds;
            return next < 0f ? 0f : next;
        }

        /// <summary>
        /// The wall rule: the beam stops at the wall. A hit nearer than the target by more than the margin cuts the beam
        /// there. A hit within the margin of the target, or none, leaves the full length.
        /// </summary>
        public static float Length(float targetMeters, bool hit, float hitMeters)
        {
            if (targetMeters < 0f) targetMeters = 0f;
            if (hit && hitMeters >= 0f && hitMeters < targetMeters - WallMargin) return hitMeters;
            return targetMeters;
        }

        public static bool Blocked(float targetMeters, float length) => length < targetMeters - 0.001f;

        /// <summary>Width scale for a slime of this world scale: grows a little (0.2 per unit of scale), 1 to 2.</summary>
        public static float WidthFactor(float lossyScale)
        {
            float f = 1f + 0.2f * (lossyScale - 1f);
            return f < 1f ? 1f : f > 2f ? 2f : f;
        }

        public static float Width(float lossyScale) => BaseWidth * WidthFactor(lossyScale);

        /// <summary>One pulse during the call, then a slower pulse until the next call.</summary>
        public static float Pulse(float sinceCall)
        {
            float t = Math.Max(0f, sinceCall) % DistractCall.RepeatSeconds;
            float phase = t < DistractCall.Seconds
                ? t / DistractCall.Seconds
                : (t - DistractCall.Seconds) / (DistractCall.RepeatSeconds - DistractCall.Seconds);
            return 0.7f + 0.3f * (float)Math.Cos(2.0 * Math.PI * phase);
        }

        public static string StartLog(string target) => $"Distraction Slime beam: starts on {target}";
        public static string EndLog(string target) => $"Distraction Slime beam: ends on {target}";
    }
}
