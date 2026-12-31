using GoodForBusiness.Logic;

namespace GoodForBusiness.Core
{
    /// <summary>
    /// Shows each first-hour tip once for the local player. The host keeps its record in the save file.
    /// A client keeps its own record in its own file, one key for each host.
    /// </summary>
    internal static class FirstTips
    {
        public const string HostKey = "GoodForBusiness_FirstTips";
        public const string ClientFile = "GoodForBusiness_ClientTips";

        private static FirstTipRecord? _record;
        private static StartOfRound? _round;
        private static string _clientKey = "lan";

        public static void Show(FirstTip tip, SlimeType kind = SlimeType.None)
        {
            try
            {
                var config = GoodForBusinessPlugin.ModConfig;
                var record = Load();
                bool shown = record.Decide(tip, config != null && config.ShowFirstTimeTips.Value, out var reason);
                ModLog.Debug(FirstTipText.LogLine(tip, shown, reason));
                if (!shown) return;
                ModTips.Show(FirstTipText.Header(tip), FirstTipText.Body(tip, kind));
                var net = GameNetworkManager.Instance;
                if (net != null && !net.isHostingGame) ES3.Save<string>(_clientKey, record.Write(), ClientFile);
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery("Could not show a first-time tip: " + e.Message);
            }
        }

        /// <summary>Called after the game saves. The host writes its record into the save file.</summary>
        public static void SaveHost(GameNetworkManager net)
        {
            if (!net.isHostingGame || _record == null) return;
            ES3.Save<string>(HostKey, _record.Write(), net.currentSaveFileName);
        }

        private static FirstTipRecord Load()
        {
            var round = StartOfRound.Instance;
            if (_record != null && round == _round) return _record;
            _round = round;
            _record = new FirstTipRecord();
            var net = GameNetworkManager.Instance;
            if (net == null) return _record;
            if (net.isHostingGame)
            {
                var file = net.currentSaveFileName;
                if (ES3.KeyExists(HostKey, file)) _record = FirstTipRecord.Read(ES3.Load<string>(HostKey, file, ""));
            }
            else
            {
                _clientKey = ClientKeyFor(net);
                if (ES3.KeyExists(_clientKey, ClientFile)) _record = FirstTipRecord.Read(ES3.Load<string>(_clientKey, ClientFile, ""));
            }
            return _record;
        }

        private static string ClientKeyFor(GameNetworkManager net)
        {
            try
            {
                var lobby = net.currentLobby;
                if (lobby.HasValue) return "host_" + lobby.Value.Owner.Id.Value;
            }
            catch (System.Exception e) { ModLog.WarnEvery("Could not read the lobby owner: " + e.Message); }
            return "lan";
        }
    }
}
