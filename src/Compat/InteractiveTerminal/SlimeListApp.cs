using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using InteractiveTerminalAPI.UI;
using InteractiveTerminalAPI.UI.Application;
using InteractiveTerminalAPI.UI.Cursor;
using InteractiveTerminalAPI.UI.Page;
using InteractiveTerminalAPI.UI.Screen;

namespace GoodForBusiness.Compat.InteractiveTerminal
{
    /// <summary>The slime list as an Interactive Terminal API app. Only compiled when that mod's DLL is present.</summary>
    internal sealed class SlimeListApp : PageApplication<CursorElement>
    {
        public override void Initialization() => ShowList(0);

        /// <summary>Keeps the slime order: the F key would sort by name.</summary>
        protected override void ChangeSorting() { }

        private void ShowList(int pageIndex)
        {
            var rows = SlimeRosterReader.Read();
            var pages = SlimeRoster.Paginate(rows);
            pageIndex = SlimeRoster.ClampPage(pageIndex + 1, rows.Count) - 1;
            var screens = new IScreen[pages.Count];
            var menus = new BaseCursorMenu<CursorElement>[pages.Count];
            for (int p = 0; p < pages.Count; p++)
            {
                var elements = new List<CursorElement>();
                foreach (var row in pages[p])
                {
                    var lines = SlimeRoster.RowLines(row);
                    var captured = row;
                    elements.Add(CursorElement.Create(lines[0], string.Join("\n", lines.Skip(1)), () => ShowDetail(captured)));
                }
                if (elements.Count == 0) elements.Add(CursorElement.Create("Close", "", () => ScreenExit()));
                var menu = CursorMenu<CursorElement>.Create(0, '>', elements.ToArray());
                var info = new List<ITextElement>
                {
                    TextElement.Create(SlimeRoster.PageHeader(p + 1, rows.Count)),
                    TextElement.Create(" "),
                };
                if (rows.Count > 0)
                {
                    info.Add(TextElement.Create("Select a slime to read its entry."));
                    if (pages.Count > 1) info.Add(TextElement.Create("A / D change the page."));
                    info.Add(TextElement.Create(" "));
                }
                info.Add(menu);
                menus[p] = menu;
                screens[p] = BoxedScreen.Create("YOUR SLIMES", info.ToArray());
            }
            initialPage = PageCursorElement<CursorElement>.Create(pageIndex, screens, menus);
            SwitchScreen(initialPage, false);
        }

        private void ShowDetail(SlimeRow row)
        {
            int listPage = currentPage.pageIndex;
            var lore = SlimeLore.ForKind(row.Kind);
            string text = lore == null
                ? ""
                : IsScanned(row.Kind) ? lore.Text(SlimeBestiary.Values(GoodForBusinessPlugin.ModConfig), GoodForBusinessPlugin.ModConfig.ClassicLooks.Value) : SlimeLore.LockedText(lore);
            var menu = CursorMenu<CursorElement>.Create(0, '>', new[] { CursorElement.Create("Back", "", () => ShowList(listPage)) });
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
