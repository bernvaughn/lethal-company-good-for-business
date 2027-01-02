using GoodForBusiness.Logic;
using Unity.Netcode;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. Keeps "the ship has landed this session" and answers whether slimes must wait.</summary>
    internal static class SessionGateHost
    {
        private static readonly SessionGateState State = new SessionGateState();

        private static bool IsHost => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        /// <summary>True on the host while the setting is on and no landing came yet. Always false on a client.</summary>
        public static bool Closed => IsHost && SessionGate.Closed(GoodForBusinessPlugin.ModConfig.WaitForFirstLanding.Value, State.Landed);

        public static void StartSession()
        {
            State.StartSession();
        }

        public static void OnShipLanded()
        {
            if (!IsHost) return;
            bool first = !State.Landed;
            State.NoteLanded();
            if (first) ModLog.Info(SessionGate.OpenedLine());
        }
    }
}
