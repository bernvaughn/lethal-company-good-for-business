using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules for the detail level of a slime on one peer. Far from the view camera a hop is a flat slide with no squash and no face work.
    /// The blend is a weight from 0 (plain) to 1 (full). The host's hop (start, end, duration) never changes, so the weight never moves the slime
    /// in x or z: there is no pop. Every number is a code constant: there is no setting.
    /// </summary>
    public static class DetailRules
    {
        public const float BlendSeconds = 0.1f;
        public const float CheckSeconds = 0.25f;
        public const float CameraJumpMeters = 5f;
        public const float FarMeters = FarRules.FarMeters, NearMeters = FarRules.NearMeters;

        /// <summary>True when the slime should draw plain: far from the view camera, and not on the ship with the viewed player aboard.</summary>
        public static bool WantLow(bool wasLow, float cameraMeters, bool slimeAboard, bool viewAboard)
        {
            if (slimeAboard && viewAboard) return false;
            return wasLow ? cameraMeters > NearMeters : cameraMeters > FarMeters;
        }

        /// <summary>The next weight: towards 0 when plain is wanted, towards 1 otherwise, linear over <see cref="BlendSeconds"/>.</summary>
        public static float Weight(float weight, bool wantLow, float dt)
        {
            float step = dt / BlendSeconds;
            weight += wantLow ? -step : step;
            return weight < 0f ? 0f : weight > 1f ? 1f : weight;
        }

        /// <summary>The camera moved a long way in one frame, or changed (a spectate switch): every slime is checked in that frame.</summary>
        public static bool CameraJumped(float prevX, float prevY, float prevZ, float nowX, float nowY, float nowZ, bool cameraChanged)
        {
            if (cameraChanged) return true;
            float dx = nowX - prevX, dy = nowY - prevY, dz = nowZ - prevZ;
            return dx * dx + dy * dy + dz * dz > CameraJumpMeters * CameraJumpMeters;
        }

        /// <summary>True when this slime's check falls in the frame that spans [prev, now). One check per <see cref="CheckSeconds"/>.</summary>
        public static bool Due(ulong id, float prev, float now) => NapWheel.Due(id, prev, now, CheckSeconds);

        /// <summary>Seconds a slime at full detail needs to blend to plain, or the other way: the worst case after a check.</summary>
        public static float WorstSecondsToSwitch => CheckSeconds + BlendSeconds;
    }
}
