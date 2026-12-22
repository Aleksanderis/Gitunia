using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Overlays;

/// <summary>
/// The first screen of the help (#1588): about ten keys in four plain groups, enough to start with. The keys come from
/// the keymap (what the user bound wins; <c>Enter</c>, <c>Esc</c> and the <c>&lt;space&gt;</c> leader are fixed text,
/// as their meaning depends on the view), a row whose action has no key is left out, the wording is short on purpose;
/// everything else is behind
/// <see cref="ActionIds.HelpMore"/>. The arrow keys follow the letters they mirror (<see cref="ArrowKeys"/>).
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
        var paneKeys = Grouped(
            table,
            ActionIds.PaneFocusLeft,
            ActionIds.PaneFocusDown,
            ActionIds.PaneFocusUp,
            ActionIds.PaneFocusRight);

        var sections = new List<HelpSection>(
            [
                new HelpSection(
                    "Move and open",
                    [
                        Pair(table, ActionIds.ListDown, ActionIds.ListUp, "Move down and up"),
                        Pair(
                            table,
                            ActionIds.SidebarCollapse,
                            ActionIds.SidebarExpand,
                            "Close or open a folder or section"),
                        Pair(table, ActionIds.ListTop, ActionIds.ListBottom, "Jump to the top and the bottom"),
                        new HelpRow(Enter, "Open the selected item"),
                        new HelpRow(Escape, "Go back, or close what is open"),
                    ]),
                new HelpSection(
                    "Switch pane",
                    [
                        new HelpRow(Main(table, ActionIds.PaneNext), "Next pane", string.Empty, ActionIds.PaneNext),
                        new HelpRow(paneKeys, "The pane left, below, above or right"),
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
                        new HelpRow(
                            Main(table, ActionIds.HelpShow),
                            "Show or close this help",
                            string.Empty,
                            ActionIds.HelpShow),
                        new HelpRow(Main(table, ActionIds.AppQuit), "Quit", string.Empty, ActionIds.AppQuit),
                    ]),
            ]);

        return new HelpTab(Title, WithKeys(sections));
    }

    private static bool IsSign(string key) => key is "←" or "↓" or "↑" or "→";

    // Rows whose action has no key left (unbound by the user) and groups that end up empty are dropped.
    private static List<HelpSection> WithKeys(List<HelpSection> sections) =>
    [
        .. sections
            .Select(section => new HelpSection(section.Title, [.. section.Rows.Where(row => row.Keys.Length > 0)]))
            .Where(section => section.Rows.Count > 0),
    ];

    /// <summary>
    /// The first binding of <paramref name="action"/> in Normal mode as it is shown, empty when it has none.
    /// </summary>
    private static string Main(KeyBindingTable table, ActionId action) =>
        Keys(table, action).FirstOrDefault() ?? string.Empty;

    private static List<string> Keys(KeyBindingTable table, ActionId action) =>
    [
        .. table.Bindings
            .Where(binding => binding.Action == action && binding.Mode == KeyMode.Normal)
            .Select(binding => KeyFormatter.Display(binding.Sequence))
            .Distinct(),
    ];

    // "Ctrl-h", "Ctrl-j" ... as "Ctrl-hjkl/←↓↑→": the shared modifier once, then the keys (arrows have none). Two keys
    // keep the slashes ("Ctrl-d/u").
    private static string Joined(List<string> keys)
    {
        keys = [.. keys.Where(key => key.Length > 0)];
        if (keys.Count == 0)
        {
            return string.Empty;
        }

        var dash = keys[0].LastIndexOf('-');
        var prefix = dash < 0 ? string.Empty : keys[0][..(dash + 1)];
        var shared = keys.Count(key => key.StartsWith(prefix, StringComparison.Ordinal));
        if (prefix.Length == 0 || shared < keys.Count(key => !IsSign(key)))
        {
            return string.Join(PairSeparator, keys);
        }

        var letters = keys.Where(key => !IsSign(key)).Select(key => key[prefix.Length..]).ToList();
        if (letters.Count > 2 && letters.All(letter => letter.Length == 1))
        {
            return Compact(prefix, letters, keys);
        }

        return string.Join(PairSeparator,
            keys.Select((key, index) => index > 0 && !IsSign(key) ? key[prefix.Length..] : key));
    }

    private static string Compact(string prefix, List<string> letters, List<string> keys)
    {
        var shown = $"{prefix}{string.Concat(letters)}";
        var arrows = string.Concat(keys.Where(IsSign));
        if (arrows.Length == 0)
        {
            return shown;
        }

        return $"{shown}{PairSeparator}{arrows}";
    }

    // Opposite actions as one row: "j/k/↓/↑", the letters first, then their arrow twins in the same order.
    private static HelpRow Pair(KeyBindingTable table, ActionId first, ActionId second, string description) =>
        new(Grouped(table, first, second), description, string.Empty, first);

    // The first key of each action joined ("Ctrl-hjkl"), followed by the arrow twins of those keys that are bound.
    private static string Grouped(KeyBindingTable table, params ActionId[] actions)
    {
        var letters = actions.Select(action => Main(table, action)).ToList();
        var arrows = actions.Select(action => Arrow(table, action)).Where(sign => sign.Length > 0);

        return Joined([.. letters, .. arrows]);
    }

    // The arrow sign of the twin of the action's first key, empty when the action has none.
    private static string Arrow(KeyBindingTable table, ActionId action)
    {
        var bound = table.Bindings
            .Where(binding => binding.Action == action && binding.Mode == KeyMode.Normal)
            .Select(binding => binding.Sequence)
            .ToList();
        if (bound.Count == 0 || ArrowKeys.TwinOf(bound[0]) is not { } twin || !bound.Contains(twin))
        {
            return string.Empty;
        }

        return ArrowKeys.SignOf(twin.Keys[^1].Name) ?? string.Empty;
    }
}
