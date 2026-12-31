using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// One real bestiary file per slime lore row. No keyword per entry: see TerminalSlimeCommandPatch. The scan node of a slime gets that file id (see BabySlime),
    /// so the game does the popup, the sync to every client and the save. The text is written when the page opens.
    /// </summary>
    [HarmonyPatch(typeof(Terminal), "Awake")]
    internal static class TerminalLorePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Terminal __instance)
        {
            try
            {
                try
                {
                    SlimeBestiary.Reset();
                    var nodes = __instance.terminalNodes;
                    if (nodes == null || nodes.allKeywords == null) return;
                    var keywords = nodes.allKeywords.Where(k => k != null && (k.name == null || !k.name.StartsWith(SlimeBestiary.NodePrefix))).ToList();
                    var info = keywords.FirstOrDefault(k => k.isVerb && k.word == "info");
                    if (info != null && info.compatibleNouns != null)
                        info.compatibleNouns = info.compatibleNouns.Where(n => n == null || n.noun == null || n.noun.name == null || !n.noun.name.StartsWith(SlimeBestiary.NodePrefix)).ToArray();
                    if (__instance.enemyFiles == null) __instance.enemyFiles = new List<TerminalNode>();
                    __instance.enemyFiles.RemoveAll(n => n != null && n.name != null && n.name.StartsWith(SlimeBestiary.NodePrefix));

                    var shown = new List<SlimeLoreEntry>();
                    foreach (var entry in SlimeLore.All)
                    {
                        var def = SlimeKindTable.All.FirstOrDefault(d => d.Kind == entry.Kind);
                        if (def != null && def.RequiredModGuid != null && !BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(def.RequiredModGuid)) continue;
                        var node = ScriptableObject.CreateInstance<TerminalNode>();
                        node.name = SlimeBestiary.NodePrefix + entry.Keyword;
                        node.displayText = SlimeLore.LockedText(entry);
                        node.clearPreviousText = true;
                        node.maxCharactersToType = 25;
                        node.creatureName = entry.Title;
                        node.creatureFileID = __instance.enemyFiles.Count;
                        __instance.enemyFiles.Add(node);
                        SlimeBestiary.Set(entry.Kind, node.creatureFileID);
                        SlimeBestiary.Nodes[node] = entry;
                        shown.Add(entry);
                    }

                    var list = ScriptableObject.CreateInstance<TerminalNode>();
                    list.name = SlimeBestiary.NodePrefix + "List";
                    list.clearPreviousText = true;
                    list.maxCharactersToType = 25;
                    list.displayText = SlimeLore.ListText(shown, _ => false);
                    SlimeBestiary.ListNode = list;
                    var listWord = ScriptableObject.CreateInstance<TerminalKeyword>();
                    listWord.name = SlimeBestiary.NodePrefix + "Keyword_" + SlimeLore.ListKeyword;
                    listWord.word = SlimeLore.ListKeyword;
                    listWord.specialKeywordResult = list;
                    keywords.Add(listWord);

                    var roster = ScriptableObject.CreateInstance<TerminalNode>();
                    roster.name = SlimeBestiary.NodePrefix + "Roster";
                    roster.clearPreviousText = true;
                    roster.maxCharactersToType = 25;
                    roster.displayText = SlimeRoster.ListText(new SlimeRow[0]);
                    SlimeBestiary.RosterNode = roster;

                    nodes.allKeywords = keywords.ToArray();
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not add the slime lore keywords: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalLorePatch.Postfix", faultEx);
            }
        }
    }

    /// <summary>
    /// Vanilla reads "slimes list" as the word "slimes", so this postfix catches the whole line first.
    /// With Interactive Terminal API installed that mod opens the list instead, so this stays out of its way.
    /// </summary>
    [HarmonyPatch(typeof(Terminal), "ParsePlayerSentence")]
    internal static class TerminalRosterParsePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Terminal __instance, ref TerminalNode __result)
        {
            try
            {
                try
                {
                    if (Compat.InteractiveTerminalBridge.AppRegistered || SlimeBestiary.RosterNode == null) return;
                    var text = __instance.screenText != null ? __instance.screenText.text : null;
                    if (text == null || __instance.textAdded < 0 || __instance.textAdded > text.Length) return;
                    var typed = text.Substring(text.Length - __instance.textAdded);
                    var page = SlimeRoster.ParsePage(typed);
                    if (page != null)
                    {
                        SlimeBestiary.RosterPage = page.Value;
                        __result = SlimeBestiary.RosterNode;
                    }
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not read the slimes list command: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalRosterParsePatch.Postfix", faultEx);
            }
        }
    }

    /// <summary>Writes the page text from the live config when it opens. A terminal mod that skips TextPostProcess still works.</summary>
    [HarmonyPatch(typeof(Terminal), "LoadNewNode")]
    internal static class TerminalLoreLoadPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Terminal __instance, TerminalNode node)
        {
            try
            {
                try
                {
                    if (node == null) return;
                    if (node == SlimeBestiary.ListNode)
                    {
                        var rows = SlimeBestiary.Nodes.Values.OrderBy(e => SlimeBestiary.FileId(e.Kind)).ToList();
                        node.displayText = SlimeLore.ListText(rows, e => SlimeBestiary.IsScanned(__instance, e.Kind));
                        return;
                    }
                    if (node == SlimeBestiary.RosterNode)
                    {
                        var rosterRows = SlimeRosterReader.Read();
                        node.displayText = SlimeRoster.ListText(rosterRows, SlimeRoster.ClampPage(SlimeBestiary.RosterPage, rosterRows.Count));
                        return;
                    }
                    if (!SlimeBestiary.Nodes.TryGetValue(node, out var entry)) return;
                    node.displayText = SlimeBestiary.IsScanned(__instance, entry.Kind)
                        ? entry.Text(SlimeBestiary.Values(GoodForBusinessPlugin.ModConfig), GoodForBusinessPlugin.ModConfig.ClassicLooks.Value)
                        : SlimeLore.LockedText(entry);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not fill a slime lore page: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalLoreLoadPatch.Prefix", faultEx);
            }
        }
    }

    /// <summary>The host keeps the scanned kinds by name, so a shifted bestiary index cannot lose them.</summary>
    /// <remarks>
    /// A joiner needs no extra message. On first terminal use vanilla calls SyncTerminalValuesServerRpc, and the host
    /// replies with SyncTerminalValuesClientRpc carrying scannedEnemyIDs, which includes the ids added here.
    /// Not play-tested yet. See MULTIPLAYER_TESTING.md, section 2.
    /// </remarks>
    [HarmonyPatch(typeof(Terminal), "Start")]
    internal static class TerminalLoreStartPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Terminal __instance)
        {
            try
            {
                try
                {
                    var net = GameNetworkManager.Instance;
                    if (net == null || !net.isHostingGame || __instance.scannedEnemyIDs == null) return;
                    var file = net.currentSaveFileName;
                    if (!ES3.KeyExists(SlimeBestiary.SaveKey, file)) return;
                    foreach (var kind in SlimeLore.ReadScans(ES3.Load<string>(SlimeBestiary.SaveKey, file, "")))
                    {
                        int id = SlimeBestiary.FileId(kind);
                        if (id >= 0 && !__instance.scannedEnemyIDs.Contains(id)) __instance.scannedEnemyIDs.Add(id);
                    }
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not load the slime lore scans: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalLoreStartPatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(GameNetworkManager), "SaveGameValues")]
    internal static class TerminalLoreSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameNetworkManager __instance)
        {
            try
            {
                try
                {
                    if (!__instance.isHostingGame) return;
                    var terminal = Object.FindObjectOfType<Terminal>();
                    if (terminal == null || terminal.scannedEnemyIDs == null) return;
                    var kinds = SlimeBestiary.Nodes.Values.Select(e => e.Kind).Where(k => SlimeBestiary.IsScanned(terminal, k));
                    ES3.Save<string>(SlimeBestiary.SaveKey, SlimeLore.WriteScans(kinds), __instance.currentSaveFileName);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not save the slime lore scans: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalLoreSavePatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(GameNetworkManager), "ResetSavedGameValues")]
    internal static class TerminalLoreResetPatch
    {
        [HarmonyPostfix]
        private static void Postfix(GameNetworkManager __instance)
        {
            try
            {
                try
                {
                    var file = __instance.currentSaveFileName;
                    if (ES3.KeyExists(SlimeBestiary.SaveKey, file)) ES3.DeleteKey(SlimeBestiary.SaveKey, file);
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not clear the slime lore scans: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalLoreResetPatch.Postfix", faultEx);
            }
        }
    }
}
