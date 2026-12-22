using Gitunia.Core.Blame;
using Gitunia.Core.Config.Models;
using Gitunia.Core.FileHistory;
using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Core.Overlays;
using Gitunia.Core.Rebase;
using Gitunia.Core.Reflog;
using Gitunia.Core.Settings;
using Gitunia.Core.Settings.Models;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.History.Models;
using Gitunia.Git.Rebase;
using Gitunia.Git.Reflog.Models;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

// The status bar says nothing over a frame that lists its keys (#1599), so the frame must say every key the bar had,
// at a large and at a small screen.
[Trait("Os", "Independent")]
public class PopupKeysTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string, int, int> Popups()
    {
        var data = new TheoryData<string, int, int>();
        foreach (var popup in (string[])
            [
                "settings", "reflog", "blame", "blame-blaming", "file-history", "rebase", "confirm", "palette",
                "mainline", "prompt",
            ])
        {
            data.Add(popup, 150, 46);
            data.Add(popup, 80, 24);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Popups))]
    public void GivenAPopup_WhenItIsDrawn_ThenItSaysItListsKeysAndShowsEachOne(string popup, int width, int height)
    {
        var (frame, keys) = Draw(popup, width, height);

        var text = string.Join('\n', frame.Lines.Select(line => line.Text));
        Assert.True(frame.ListsKeys);
        Assert.All(keys, key => Assert.Contains(key, text, StringComparison.Ordinal));
    }

    // The keys change with the row under the cursor, so every row of every category is walked.
    [Theory]
    [InlineData(150, 46)]
    [InlineData(80, 24)]
    public void GivenTheSettingsCursorOnAnyRow_WhenTheScreenIsDrawn_ThenItsFooterShowsEveryKey(int width, int height)
    {
        var open = SettingsState.Create(
            [.. SettingsRegistry.All],
            SettingsValueReader.Read(new ConfigSnapshot(true, "{}", "hash"), "home", _ => true));
        var states = Enumerable.Range(0, SettingsRegistry.All.Count).SelectMany(category =>
            Enumerable.Range(0, SettingsRegistry.All.Count).Select(cursor =>
                open with { Column = SettingsColumn.Settings, CategoryIndex = category, Cursor = cursor }))
            .Where(state => state.Selected is not null);

        Assert.All(states, state =>
        {
            var frame = SettingsFrameBuilder.Build(state, width, height, GraphGlyphSet.Unicode)!;
            var footer = frame.Lines[^2].Text;
            Assert.All(
                Words(HintSet.ForSettings(state)),
                hint => Assert.Contains(hint, footer, StringComparison.Ordinal));
        });
    }

    private static (OverlayFrame Frame, IEnumerable<string> Keys) Draw(string popup, int width, int height)
    {
        var glyphs = GraphGlyphSet.Unicode;
        switch (popup)
        {
            case "settings":
                var settings = SettingsState.Create(
                    [.. SettingsRegistry.All],
                    SettingsValueReader.Read(new ConfigSnapshot(true, "{}", "hash"), "home", _ => true));

                var frame = SettingsFrameBuilder.Build(settings, width, height, glyphs)!;

                return (frame, Words(HintSet.ForSettings(settings)));
            case "reflog":
                var reflog = new ReflogState(
                    new TabId(1),
                    "HEAD",
                    "HEAD",
                    [new ReflogEntry(0, new string('a', 40), "commit", "message", Now)]);

                return (
                    ReflogFrameBuilder.Build(reflog, width, height, glyphs, Now)!,
                    [
                        "Enter select", "<space>bx reset", "<space>bc branch", "<space>bs checkout", "/ search",
                        "<space>l ref", "Esc close",
                    ]);
            case "blame":
                var blame = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 2);

                return (BlameFrameBuilder.Build(blame, null, Now, width, height, glyphs)!, BlameRows);
            case "blame-blaming":
                var blaming = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 5000)
                {
                    Cursor = 119,
                    BlamedLines = 2250,
                    IgnoreRevsFile = ".git-blame-ignore-revs",
                };

                return (BlameFrameBuilder.Build(blaming, null, Now, width, height, glyphs)!, BlameRows);
            case "file-history":
                var history = new FileHistoryState(
                    new TabId(1),
                    "a.txt",
                    "HEAD",
                    [
                        new FileHistoryEntry(
                            new string('a', 40),
                            "Ann",
                            "2026-11-02",
                            "commit",
                            "a.txt",
                            null,
                            FileChangeKind.Modified),
                    ]);

                return (
                    FileHistoryFrameBuilder.Build(history, width, height, glyphs)!,
                    ["Enter select commit", "J/K scroll", "Esc close"]);
            case "rebase":
                var todo = RebaseEditorState.Create(
                    new TabId(1),
                    "topic",
                    "main",
                    RebaseBase.OntoCommit("base"),
                    "tip",
                    [new RebaseTodoCommit(new string('a', 40), "subject")]);

                return (
                    RebaseEditorFrameBuilder.Build(todo, width, height, glyphs)!,
                    [
                        "j/k/↓/↑ move", "p pick", "r reword", "s squash", "f fixup", "d drop", "J move down",
                        "K move up", "Enter start", "Esc cancel",
                    ]);
            case "confirm":
                var confirm = new ConfirmPrompt("Delete", ["branch topic"], string.Empty, "Delete");

                return (ConfirmFrameBuilder.Build(confirm, width, height, glyphs)!, ["y  Delete", "n  Cancel"]);
            case "palette":
                var entries = PaletteEntryBuilder.Build(DefaultKeymap.Create(), DefaultKeymap.GraphView);
                var palette = new PaletteState(entries);

                return (PaletteFrameBuilder.Build(palette, width, height, glyphs)!, Words(HintSet.ForPalette()));
            case "mainline":
                return (
                    MainlineFrameBuilder.Build(
                        "Revert merge",
                        ["aaaaaaa main", "bbbbbbb topic"],
                        width,
                        height,
                        glyphs,
                        2)!,
                    Words(HintSet.ForMainline()));
            default:
                var prompt = PromptPopup.ForText("New branch", "Name", "x", "create");

                var popupFrame = PromptPopupFrameBuilder.Build(prompt, width, height, glyphs)!;

                return (popupFrame, prompt.Hints.Select(hint => hint.Text));
        }
    }

    // The chips and the footer, and the view chip of the title row, which stands for the view options.
    private static readonly string[] BlameRows =
    [
        "Enter select", "Alt-p blame parent", "<space>H history", "<space>L line history", "view", "/ search",
        "n/N next/prev", "Esc close",
    ];

    private static IEnumerable<string> Words(IReadOnlyList<KeyHint> hints) =>
        hints.Select(hint => $"{hint.Keys} {hint.Description}");
}
