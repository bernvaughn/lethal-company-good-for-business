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
        private static string? _hostFile;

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
            // Write only the record that was loaded from this save file, never one from another save.
            if (!net.isHostingGame || _record == null || _hostFile == null || _hostFile != net.currentSaveFileName) return;
            ES3.Save<string>(HostKey, _record.Write(), net.currentSaveFileName);
        }

        private static FirstTipRecord Load()
        {
            var round = StartOfRound.Instance;
            var net = GameNetworkManager.Instance;
            string? file = net != null && net.isHostingGame ? net.currentSaveFileName : null;
            if (_record != null && round == _round && file == _hostFile) return _record;
            _round = round;
            _hostFile = file;
            _record = new FirstTipRecord();
            if (net == null) return _record;
            if (file != null)
            {
                if (ES3.KeyExists(HostKey, file)) _record = FirstTipRecord.Read(ES3.Load<string>(HostKey, file, ""));
            }
            else
            {
                _clientKey = ClientKeyFor(net);
                if (ES3.KeyExists(_clientKey, ClientFile)) _record = FirstTipRecord.Read(ES3.Load<string>(_clientKey, ClientFile, ""));
            }
            return _record;
        }

        /// <summary>
        /// Reads the Steam lobby owner by reflection. A direct reference would add a hard reference
        /// to the Steamworks assembly, which the DLL check refuses.
        /// </summary>
        private static string ClientKeyFor(GameNetworkManager net)
        {
            try
            {
                object? lobby = Member(net, "currentLobby");
                object? owner = Member(lobby, "Owner");
                object? id = Member(owner, "Id");
                var text = Member(id, "Value")?.ToString();
                if (!string.IsNullOrEmpty(text)) return "host_" + text;
            }
            catch (System.Exception e) { ModLog.WarnEvery("Could not read the lobby owner: " + e.Message); }
            return "lan";
        }

        private static object? Member(object? target, string name)
        {
            if (target == null) return null;
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var type = target.GetType();
            return type.GetProperty(name, all)?.GetValue(target) ?? type.GetField(name, all)?.GetValue(target);
        }
    }
}
