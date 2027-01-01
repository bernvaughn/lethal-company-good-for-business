using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Every peer, host too. The local view camera for the detail level of each slime: the active camera (the spectate camera while the local
    /// player is dead), read once per frame. A switch of the camera or a jump of more than 5 m makes every slime check its level in that frame.
    /// </summary>
    internal static class SlimeDetail
    {
        private static int _frame = -1;
        private static Vector3 _pos;
        private static Camera? _cam;

        /// <summary>True when a view camera is known this frame. Without one every slime keeps full detail.</summary>
        public static bool Known { get; private set; }
        /// <summary>True for the frame where the camera switched or jumped.</summary>
        public static bool Jumped { get; private set; }
        /// <summary>The viewed player (the local one, or the spectated one while dead) is in the ship.</summary>
        public static bool ViewAboard { get; private set; }

        public static void Refresh()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            var round = StartOfRound.Instance;
            var cam = round != null ? round.activeCamera : null;
            if (cam == null) { Known = false; Jumped = false; _cam = null; return; }
            var now = cam.transform.position;
            bool changed = cam != _cam;
            Jumped = Known && DetailRules.CameraJumped(_pos.x, _pos.y, _pos.z, now.x, now.y, now.z, changed);
            if (!Known) Jumped = true;
            _cam = cam;
            _pos = now;
            Known = true;
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            var viewed = local != null && local.isPlayerDead && local.spectatedPlayerScript != null ? local.spectatedPlayerScript : local;
            ViewAboard = viewed != null && viewed.isInHangarShipRoom;
        }

        public static float DistanceTo(Vector3 p) => Vector3.Distance(_pos, p);
    }
}
