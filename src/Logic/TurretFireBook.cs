using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// When each turret last fired and last hit a slime. The fire age does not grow while the aura holds the turret,
    /// because a held turret cannot fire: a long hold must not make the turret look quiet. No game types.
    /// </summary>
    public sealed class TurretFireBook
    {
        public const float RecentFireSeconds = 30f;
        public const float SlimeShotSeconds = 5f;

        private readonly Dictionary<ulong, float> _age = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, float> _seen = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, float> _shot = new Dictionary<ulong, float>();

        /// <summary>Call every scan. A firing turret resets its age; the age grows only while the turret is neither firing nor held.</summary>
        public void Update(ulong id, float now, bool firing, bool held)
        {
            float dt = _seen.TryGetValue(id, out var last) ? System.Math.Max(0f, now - last) : 0f;
            _seen[id] = now;
            if (firing) _age[id] = 0f;
            else if (!held && _age.TryGetValue(id, out var age)) _age[id] = age + dt;
        }

        public void NoteSlimeShot(ulong id, float now) => _shot[id] = now;

        public bool FiredRecently(ulong id) => _age.TryGetValue(id, out var a) && a < RecentFireSeconds;

        public bool ShootsSlime(ulong id, float now) => _shot.TryGetValue(id, out var t) && now - t <= SlimeShotSeconds;

        public void Clear() { _age.Clear(); _seen.Clear(); _shot.Clear(); }
    }
}
