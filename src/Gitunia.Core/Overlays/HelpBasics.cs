using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Overlays;

/// <summary>
/// The first screen of the help (#1588): about ten keys in four plain groups, enough to start with. The keys come
/// from the keymap (what the user bound wins), the wording is short on purpose; everything else is behind
/// <see cref="ActionIds.HelpMore"/>. Up and Down are shown as the alternatives of j and k because the keymap binds
/// them there.
/// </summary>
public static class HelpBasics
{
    /// <summary>The title of the page.</summary>
    public const string Title = "Basics";

    /// <summary>The key that opens the which-key popup: the leader, not an action of its own.</summary>
    public const string LeaderKey = "<space>";

    private const string Enter = "Enter";
    private const string Escape = "Esc";
    private const string PairSeparator = "/";

    /// <summary>The page for the bindings in <paramref name="table"/>.</summary>
    /// <param name="table">The bindings.</param>
    public static HelpTab Build(KeyBindingTable table)
    {
        ActionId[] directions =
        [
            ActionIds.PaneFocusLeft,
            ActionIds.PaneFocusDown,
            ActionIds.PaneFocusUp,
            ActionIds.PaneFocusRight,
        ];
        var paneKeys = Joined([.. directions.Select(action => Main(table, action))]);

        return new HelpTab(
            Title,
            [
                new HelpSection(
                    "Move and open",
                    [
                        Pair(table, ActionIds.ListDown, ActionIds.ListUp, "Move down and up"),
                        Pair(table, ActionIds.ListTop, ActionIds.ListBottom, "Jump to the top and the bottom"),
                        new HelpRow(Enter, "Open the selected item"),
                        new HelpRow(Escape, "Go back, or close what is open"),
                    ]),
                new HelpSection(
                    "Switch pane",
                    [
                        new HelpRow(Main(table, ActionIds.PaneNext), "Next pane", string.Empty, ActionIds.PaneNext),
                        new HelpRow(paneKeys, "The pane to the left, below, above or right"),
                    ]),
                new HelpSection(
                    "Commands and search",
                    [
                        new HelpRow(
                            Main(table, ActionIds.PaletteOpen),
                            "Find and run any command by name",
                            string.Empty,
                            ActionIds.PaletteOpen),
                        new HelpRow(LeaderKey, "Menu of commands: press it, then follow the hints"),
                        new HelpRow(
                            Main(table, ActionIds.SearchOpen),
                            "Search or filter the focused list",
                            string.Empty,
                            ActionIds.SearchOpen),
                    ]),
                new HelpSection(
                    "Help and quit",
                    [
                        new HelpRow(Main(table, ActionIds.HelpShow), "Show or close this help", string.Empty, ActionIds.HelpShow),
                        new HelpRow(Main(table, ActionIds.AppQuit), "Quit", string.Empty, ActionIds.AppQuit),
                    ]),
            ]);
    }

    /// <summary>The first binding of <paramref name="action"/> in Normal mode as it is shown, empty when it has none.</summary>
    private static string Main(KeyBindingTable table, ActionId action) => Keys(table, action).FirstOrDefault() ?? string.Empty;

    private static List<string> Keys(KeyBindingTable table, ActionId action) =>
    [
        .. table.Bindings
            .Where(binding => binding.Action == action && binding.Mode == KeyMode.Normal)
            .Select(binding => KeyFormatter.Display(binding.Sequence))
            .Distinct(),
    ];

    // "Ctrl-h", "Ctrl-j" ... as "Ctrl-h/j/k/l": the shared modifier once, then the keys.
    private static string Joined(List<string> keys)
    {
        var dash = keys[0].LastIndexOf('-');
        var prefix = dash < 0 ? string.Empty : keys[0][..(dash + 1)];
        if (prefix.Length == 0 || keys.Any(key => !key.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return string.Join(PairSeparator, keys);
        }

        return prefix + string.Join(PairSeparator, keys.Select(key => key[prefix.Length..]));
    }

    // Two opposite actions as one row: "j/k", with their other keys ("Down/Up") after the description.
    private static HelpRow Pair(KeyBindingTable table, ActionId first, ActionId second, string description)
    {
        var firstKeys = Keys(table, first);
        var secondKeys = Keys(table, second);
        var also = firstKeys.Count > 1 && secondKeys.Count > 1
            ? $"{firstKeys[1]}{PairSeparator}{secondKeys[1]}"
            : string.Empty;

        return new HelpRow($"{Main(table, first)}{PairSeparator}{Main(table, second)}", description, also, first);
    }
}
