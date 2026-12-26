using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Screen;

namespace GoodForBusiness.Compat.InteractiveTerminal
{
    /// <summary>The slime list as an Interactive Terminal API app. Only compiled when that mod's DLL is present.</summary>
    internal sealed class SlimeListApp : InteractiveTerminalApplication<CursorElement>
    {
        public override void Initialization() => ShowList();

        private void ShowList()
        {
            var rows = SlimeRosterReader.Read();
            var elements = new List<CursorElement>();
            foreach (var row in rows)
            {
                var lines = SlimeRoster.RowLines(row);
                var captured = row;
                elements.Add(CursorElement.Create(lines[0], string.Join("\n", lines.Skip(1)), () => ShowDetail(captured)));
            }
            var info = new List<ITextElement>();
            if (rows.Count == 0) info.Add(TextElement.Create("No slimes yet."));
            else info.Add(TextElement.Create("Select a slime to read its entry."));
            info.Add(TextElement.Create(" "));
            CursorMenu<CursorElement>? menu = null;
            if (elements.Count > 0)
            {
                menu = CursorMenu<CursorElement>.Create(0, '>', elements.ToArray());
                info.Add(menu);
            }
            else
            {
                menu = CursorMenu<CursorElement>.Create(0, '>', new[] { CursorElement.Create("Close", "", () => ScreenExit()) });
                info.Add(menu);
            }
            SwitchScreen(BoxedScreen.Create("YOUR SLIMES", info.ToArray()), menu, false);
        }

        private void ShowDetail(SlimeRow row)
        {
            var lore = SlimeLore.ForKind(row.Kind);
            string text = lore == null
                ? ""
                : IsScanned(row.Kind) ? lore.Text(SlimeBestiary.Values(GoodForBusinessPlugin.ModConfig)) : SlimeLore.LockedText(lore);
            var menu = CursorMenu<CursorElement>.Create(0, '>', new[] { CursorElement.Create("Back", "", ShowList) });
            var elements = new ITextElement[] { TextElement.Create(SlimeRoster.DetailText(row, text).TrimEnd()), TextElement.Create(" "), menu };
            SwitchScreen(BoxedScreen.Create(SlimeRoster.NameOf(row.Kind).ToUpperInvariant(), elements), menu, false);
        }

        private bool IsScanned(Core.SlimeType kind) => SlimeBestiary.IsScanned(terminal, kind);
    }

    internal static class InteractiveTerminalRegistration
    {
        public static void Register()
        {
            InteractiveTerminalManager.RegisterApplication<SlimeListApp>(new[] { SlimeRoster.Command }, false);
            InteractiveTerminalBridge.AppRegistered = true;
        }
    }
}
