using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// <c>slime &lt;kind&gt;</c> is answered here, before the game's start-of-word store matching and before other
    /// mods (an emote mod matched <c>scout</c>). The postfix runs last and sets the result again.
    /// </summary>
    [HarmonyPatch(typeof(Terminal), "ParsePlayerSentence")]
    internal static class TerminalSlimeCommandPatch
    {
        internal static string? Typed(Terminal terminal)
        {
            var text = terminal.screenText != null ? terminal.screenText.text : null;
            if (text == null || terminal.textAdded < 0 || terminal.textAdded > text.Length) return null;
            return text.Substring(text.Length - terminal.textAdded);
        }

        /// <summary>The node a slime command opens, or null when the line is not ours.</summary>
        internal static TerminalNode? Resolve(string? typed, Terminal? terminal = null)
        {
            var egg = ResolveEgg(typed, terminal);
            if (egg != null) return egg;
            var cmd = SlimeCommand.Parse(typed);
            if (cmd == null) return null;
            TerminalNode? node = cmd.Value.Kind != null ? SlimeBestiary.NodeFor(cmd.Value.Kind.Value) : null;
            return node ?? SlimeBestiary.ListNode;
        }

        private static TerminalNode? NounNode(CompatibleNoun[]? nouns)
            => nouns?.FirstOrDefault(n => n.noun != null && n.noun.word == SlimeEggStore.Noun)?.result;

        /// <summary>The store egg's buy or info node. The game's start-of-word matching can pick the mod's own slimes word first, so we answer.</summary>
        internal static TerminalNode? ResolveEgg(string? typed, Terminal? terminal)
        {
            if (terminal == null || !Egg.SlimeEggRegistration.ShopRegistered) return null;
            var cmd = SlimeEggStore.ParseCommand(typed);
            if (cmd == null || terminal.terminalNodes == null) return null;
            string verb = cmd.Value.Kind == EggCommandKind.Info ? "info" : "buy";
            var keyword = terminal.terminalNodes.allKeywords?.FirstOrDefault(k => k != null && k.word == verb);
            var node = NounNode(keyword?.compatibleNouns);
            if (node == null) return null;
            if (cmd.Value.Kind == EggCommandKind.Buy) terminal.playerDefinedAmount = cmd.Value.Amount;
            return node;
        }

        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Terminal __instance, ref TerminalNode __result)
        {
            try
            {
                try
                {
                    var node = Resolve(Typed(__instance), __instance);
                    if (node == null) return true;
                    __result = node;
                    return false;
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not read the slime command: " + e.Message);
                    return true;
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalSlimeCommandPatch.Prefix", faultEx);
                return true;
            }
        }

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Terminal __instance, ref TerminalNode __result)
        {
            try
            {
                try
                {
                    var node = Resolve(Typed(__instance), __instance);
                    if (node != null) __result = node;
                }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not read the slime command: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalSlimeCommandPatch.Postfix", faultEx);
            }
        }
    }

    /// <summary>
    /// One frame after the terminal starts, runs every slime command through the patched parser (no purchase:
    /// only <c>LoadNewNode</c> buys) and warns about any that opens something else.
    /// </summary>
    [HarmonyPatch(typeof(Terminal), "Start")]
    internal static class TerminalSlimeCommandCheck
    {
        [HarmonyPostfix]
        private static void Postfix(Terminal __instance)
        {
            try
            {
                try { __instance.StartCoroutine(Run(__instance)); }
                catch (System.Exception e)
                {
                    ModLog.WarnEvery("Could not start the terminal command check: " + e.Message);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TerminalSlimeCommandCheck.Postfix", faultEx);
            }
        }

        private static IEnumerator Run(Terminal terminal)
        {
            yield return null;
            try { Check(terminal); }
            catch (System.Exception e)
            {
                ModLog.WarnEvery("Terminal command check failed: " + e.Message);
            }
        }

        private static void Check(Terminal terminal)
        {
            if (terminal == null || terminal.screenText == null) return;
            var parse = AccessTools.Method(typeof(Terminal), "ParsePlayerSentence");
            if (parse == null) return;
            var cases = new List<KeyValuePair<string, TerminalNode?>>();
            foreach (var pair in SlimeBestiary.Nodes.OrderBy(p => SlimeBestiary.FileId(p.Value.Kind)))
            {
                cases.Add(new KeyValuePair<string, TerminalNode?>(SlimeCommand.For(pair.Value), pair.Key));
                cases.Add(new KeyValuePair<string, TerminalNode?>("info " + SlimeCommand.For(pair.Value), pair.Key));
            }
            cases.Add(new KeyValuePair<string, TerminalNode?>(SlimeCommand.Word, SlimeBestiary.ListNode));
            if (Egg.SlimeEggRegistration.ShopRegistered)
            {
                cases.Add(new KeyValuePair<string, TerminalNode?>("buy slime egg", TerminalSlimeCommandPatch.ResolveEgg("buy slime egg", terminal)));
                cases.Add(new KeyValuePair<string, TerminalNode?>("info slime egg", TerminalSlimeCommandPatch.ResolveEgg("info slime egg", terminal)));
            }

            var oldText = terminal.screenText.text;
            var oldAdded = terminal.textAdded;
            var oldNode = terminal.currentNode;
            int good = 0;
            try
            {
                foreach (var c in cases)
                {
                    terminal.screenText.SetTextWithoutNotify("\n\n" + c.Key);
                    terminal.textAdded = c.Key.Length;
                    var got = parse.Invoke(terminal, null) as TerminalNode;
                    if (got != null && got == c.Value) { good++; continue; }
                    ModLog.Warn("Terminal command '" + c.Key + "' opens " + Describe(got)
                        + " instead of the slime entry. Another mod takes it.");
                }
            }
            finally
            {
                terminal.screenText.SetTextWithoutNotify(oldText);
                terminal.textAdded = oldAdded;
                terminal.currentNode = oldNode;
            }
            ModLog.Debug("Terminal commands checked: " + good + " of " + cases.Count + " open their slime entries.");
        }

        private static string Describe(TerminalNode? node)
        {
            if (node == null) return "nothing";
            if (!string.IsNullOrEmpty(node.name)) return "'" + node.name + "'";
            if (!string.IsNullOrEmpty(node.creatureName)) return "'" + node.creatureName + "'";
            var first = (node.displayText ?? "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0);
            return first != null ? "'" + first.Trim() + "'" : "nothing";
        }
    }
}
