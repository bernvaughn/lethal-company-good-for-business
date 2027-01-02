using GameNetcodeStuff;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Client. A Snare Flea blinds its player, so the slime's own prompt is hard to aim at. While a flea is on the local head and a slime
    /// is in reach, a large prompt box in front of the eye offers "Feed the Snare Flea to the slime", whichever way the player looks.
    /// </summary>
    internal static class FleaPrompt
    {
        private static InteractTrigger? _trigger;
        private static Collider? _col;
        private static int _frame = -1;

        /// <summary>Call from any slime's Update. Only the first call in a frame does the work.</summary>
        public static void Tick()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            bool want = false;
            SlimeNetworkSync? near = null;
            if (local != null && local.gameplayCamera != null && ClingerLocal.Find(local, out bool flea) && flea && (near = Nearest(local)) != null) want = true;
            if (want && _trigger == null) Build(local!);
            if (_col != null && _col.enabled != want) _col.enabled = want;
            if (_trigger != null && want)
            {
                bool waits = near != null && near.WaitsForLanding.Value;
                _trigger.interactable = !waits;
                _trigger.hoverTip = _trigger.disabledHoverTip = waits ? SessionGate.Tip : ClingerMeal.Tip(Clinger.SnareFlea);
            }
        }

        private static SlimeNetworkSync? Nearest(PlayerControllerB local)
        {
            SlimeNetworkSync? best = null;
            float bestD = float.MaxValue;
            foreach (var s in SlimeNetworkSync.All)
            {
                if (s == null || !ClingerFeed.SlimeFreeLocal(s) || !ClingerMeal.SizeOk(s.Grown.Value)) continue;
                if (!s.ClingerReach(local, true, out float d, out _)) continue;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        private static void Build(PlayerControllerB local)
        {
            var camGo = local.gameplayCamera.gameObject;
            _trigger = BabySlimeRegistration.AddFeedTrigger(camGo);
            var go = _trigger.gameObject;
            go.name = "FleaFeedTrigger";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var box = go.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, 0.5f);
            box.size = new Vector3(1.2f, 1.2f, 0.1f);
            _col = box;
            _col.enabled = false;
            _trigger.onInteract.AddListener(OnInteract);
        }

        private static void OnInteract(PlayerControllerB player)
        {
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (player != local || local == null) return;
            Nearest(local)?.FeedClingerServerRpc(true);
        }
    }
}
