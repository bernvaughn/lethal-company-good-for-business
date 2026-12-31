using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using GoodForBusiness.Configuration;
using GoodForBusiness.Logic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Core
{
    /// <summary>
    /// The join check. The client sends its version and listed settings to the host. The host logs the result
    /// and answers with its own. The client compares, logs, shows one tip and keeps the host's values in memory.
    /// No setting is changed or saved.
    /// </summary>
    internal static class HostSettingsCheck
    {
        private static bool _registered;
        private static readonly HashSet<ulong> HelloSeen = new HashSet<ulong>();
        private static bool _replySeen;

        private static CustomMessagingManager? Messaging => NetworkManager.Singleton != null ? NetworkManager.Singleton.CustomMessagingManager : null;

        /// <summary>The compared settings as written: "[Section] Key" to the serialized text.</summary>
        public static Dictionary<string, string> LocalValues()
        {
            var values = new Dictionary<string, string>();
            var file = (IDictionary<ConfigDefinition, ConfigEntryBase>)GoodForBusinessPlugin.Instance.Config;
            foreach (var key in SettingsHandshake.ComparedKeys)
                if (file.TryGetValue(new ConfigDefinition(key.Section, key.Key), out var entry)) values[key.Id] = entry.GetSerializedValue();
            return values;
        }

        public static void Register()
        {
            var m = Messaging;
            if (m == null) return;
            Unregister();
            m.RegisterNamedMessageHandler(SettingsHandshake.HelloMessage, OnHello);
            m.RegisterNamedMessageHandler(SettingsHandshake.HostSettingsMessage, OnHostSettings);
            _registered = true;
            HelloSeen.Clear();
            _replySeen = false;
        }

        public static void Unregister()
        {
            var m = Messaging;
            if (_registered && m != null)
            {
                m.UnregisterNamedMessageHandler(SettingsHandshake.HelloMessage);
                m.UnregisterNamedMessageHandler(SettingsHandshake.HostSettingsMessage);
            }
            _registered = false;
            HelloSeen.Clear();
            _replySeen = false;
        }

        /// <summary>Client: send the hello and wait for the host's reply.</summary>
        public static void StartAsClient()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.IsServer) return;
            Register();
            _replySeen = false;
            Send(SettingsHandshake.HelloMessage, NetworkManager.ServerClientId, PlayerName(nm.LocalClientId) ?? "");
            GoodForBusinessPlugin.Instance.StartCoroutine(ClientTimeout());
        }

        /// <summary>Host: a player connected. Log it if no hello comes.</summary>
        public static void OnPlayerConnected(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || clientId == nm.LocalClientId) return;
            GoodForBusinessPlugin.Instance.StartCoroutine(HostTimeout(clientId));
        }

        private static IEnumerator ClientTimeout()
        {
            yield return new WaitForSecondsRealtime(SettingsHandshake.TimeoutSeconds);
            if (_replySeen || !_registered) yield break;
            ModLog.Warn(SettingsHandshake.ClientNoReplyLine());
            ModTips.Show(SettingsHandshake.TipHeader, SettingsHandshake.ClientNoReplyTip(), warning: true);
        }

        private static IEnumerator HostTimeout(ulong clientId)
        {
            yield return new WaitForSecondsRealtime(SettingsHandshake.TimeoutSeconds);
            if (!_registered || HelloSeen.Contains(clientId)) yield break;
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || !nm.ConnectedClients.ContainsKey(clientId)) yield break;
            ModLog.Warn(SettingsHandshake.HostNoHelloLine(PlayerName(clientId) ?? "client " + clientId));
        }

        private static void Send(string message, ulong target, string username)
        {
            var m = Messaging;
            if (m == null) return;
            var values = LocalValues();
            string text = SettingsHandshake.Encode(PluginInfo.Version, username, values);
            using var writer = new FastBufferWriter(1024, Allocator.Temp, 65536);
            writer.WriteValueSafe(SettingsHandshake.Hash(values));
            writer.WriteValueSafe(text);
            m.SendNamedMessage(message, target, writer, NetworkDelivery.ReliableFragmentedSequenced);
        }

        private static bool Read(FastBufferReader reader, out string version, out string username, out Dictionary<string, string> values)
        {
            version = ""; username = ""; values = new Dictionary<string, string>();
            try
            {
                reader.ReadValueSafe(out string hash);
                reader.ReadValueSafe(out string text);
                if (!SettingsHandshake.TryDecode(text, out version, out username, out values)) return false;
                if (hash != SettingsHandshake.Hash(values)) ModLog.Warn("The version check hash does not match its values.");
                return true;
            }
            catch (System.Exception e)
            {
                ModLog.Warn("The version check message could not be read: " + e.Message);
                return false;
            }
        }

        private static void OnHello(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) return;
            if (!Read(reader, out var clientVersion, out var username, out var clientValues)) return;
            HelloSeen.Add(senderId);
            string player = !string.IsNullOrEmpty(username) ? username : PlayerName(senderId) ?? "client " + senderId;
            var result = SettingsHandshake.Compare(clientVersion, clientValues, PluginInfo.Version, LocalValues());
            if (!result.Any) ModLog.Info(SettingsHandshake.HostSameLine(player));
            else foreach (var line in SettingsHandshake.HostLogLines(player, PluginInfo.Version, clientVersion, result)) ModLog.Warn(line);
            Send(SettingsHandshake.HostSettingsMessage, senderId, "");
        }

        private static void OnHostSettings(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.IsServer || senderId != NetworkManager.ServerClientId) return;
            if (!Read(reader, out var hostVersion, out _, out var hostValues)) return;
            _replySeen = true;
            var result = SettingsHandshake.Compare(PluginInfo.Version, LocalValues(), hostVersion, hostValues);
            foreach (var line in SettingsHandshake.ClientLogLines(PluginInfo.Version, hostVersion, result)) ModLog.Warn(line);
            var tip = SettingsHandshake.Tip(PluginInfo.Version, hostVersion, result);
            if (tip != null) ModTips.Show(SettingsHandshake.TipHeader, tip, warning: true);
            SessionSettings.Apply(hostValues);
        }

        private static string? PlayerName(ulong clientId)
        {
            var round = StartOfRound.Instance;
            if (round == null || round.allPlayerScripts == null) return null;
            foreach (var p in round.allPlayerScripts)
                if (p != null && p.actualClientId == clientId && !string.IsNullOrEmpty(p.playerUsername) && p.playerUsername != "Player #" + p.playerClientId)
                    return p.playerUsername;
            return null;
        }
    }
}
