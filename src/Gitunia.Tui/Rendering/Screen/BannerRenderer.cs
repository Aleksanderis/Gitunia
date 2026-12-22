using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Core.Operations;
using Gitunia.Core.Shell;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Screen;

/// <summary>
/// Draws the in-progress operation banner (ux-workflows.md, workflow 4) on a row of its own between the frame and the
/// status bar, in the status bar's
/// colours, its title a warning chip aligned with the mode badge. Where the banner does not fit (a terminal under
/// <see cref="ScreenLayout.MinimumHeightWithBanner"/> rows) the status bar carries its text instead. The same line is
/// used by the terminal view and the text frame, and its chips are the click targets. The editor hint comes last: its
/// long form, else its short form, else nothing, whichever the chips leave room for; when the chips themselves do not
/// fit beside the step and conflict counts, the counts go (#742).
/// </summary>
public static class BannerRenderer
{
    private const string Gap = "  ";

    // A title is cut for its chips down to this width, never further.
    private const int MinimumTitleColumns = 12;

    /// <summary>The banner as one line of <paramref name="width"/> columns plus the columns each chip
    /// occupies.</summary>
    public static BannerLine Build(OperationBanner banner, int width, GraphGlyphSet glyphs)
    {
        List<KeyHint> hints = [.. banner.Chips.Select(chip => new KeyHint(chip.Keys, chip.Label, [chip.Action]))];
        // A long branch name is cut so that the chips, the mouse path of the operation, stay.
        var titleRoom = Math.Max(MinimumTitleColumns, width - BarRow.Reserved(hints, glyphs) - 2);
        var title = $" {TextWidth.Fit(banner.Title, titleRoom, glyphs.Ellipsis)} ";
        var detail = banner.Detail.Length > 0 ? $"{Gap}{banner.Detail}" : string.Empty;

        // The counts go before the chips, and before the way to resolve: the graph and the file list count too.
        List<KeyHint> wanted = [.. hints];
        if (banner.Hint is { } resolve)
        {
            wanted.Add(new KeyHint(resolve.Keys, resolve.ShortLabel, [resolve.Action]));
        }

        if (TextWidth.Of(title) + TextWidth.Of(detail) + BarRow.Reserved(wanted, glyphs) > width)
        {
            detail = string.Empty;
        }

        AddEditorHint(hints, banner, width - TextWidth.Of(title) - TextWidth.Of(detail), glyphs);

        var left = new LineBuilder(width, glyphs.Ellipsis).Append(title, SegmentRole.StatusOperation);
        if (detail.Length > 0)
        {
            left.Append(detail, SegmentRole.Status);
        }

        var row = BarRow.Build(left.BuildUnfilled(), hints, width, glyphs);
        var areas = HintTargets.Of(row.Hints, row.Spans, 0, 0)
            .Select(target => new BannerChipArea(target.Start, target.End - target.Start, ViewOf(target.Action!.Value)))
            .ToList();

        return new BannerLine(row.Line, areas);
    }

    /// <summary>The row is on screen and has room for its way to resolve.</summary>
    /// <param name="banner">The row.</param>
    /// <param name="screen">The terminal size.</param>
    /// <param name="glyphs">The character set.</param>
    public static bool ShowsHint(OperationBanner banner, ScreenExtent screen, GraphGlyphSet glyphs)
    {
        if (banner.Hint is not { } hint || screen.Height < ScreenLayout.MinimumHeightWithBanner)
        {
            return false;
        }

        var view = ViewOf(hint.Action);

        return Build(banner, screen.Width, glyphs).Chips.Any(chip => chip.View == view);
    }

    // The long form of the editor hint, else its short form, else nothing, whichever the chips leave room for.
    private static void AddEditorHint(List<KeyHint> hints, OperationBanner banner, int free, GraphGlyphSet glyphs)
    {
        if (banner.Hint is not { } hint)
        {
            return;
        }

        foreach (var label in (string[])[hint.Label, hint.ShortLabel])
        {
            var candidate = new KeyHint(hint.Keys, label, [hint.Action]);
            if (BarRow.Reserved([.. hints, candidate], glyphs) <= free)
            {
                hints.Add(candidate);

                return;
            }
        }
    }

    /// <summary>Rows the banner takes between the frame and the status bar: one while an operation shows it and the
    /// terminal is tall enough (<see cref="ScreenLayout.MinimumHeightWithBanner"/>), else none.</summary>
    /// <param name="model">The chrome content.</param>
    /// <param name="height">Terminal rows.</param>
    public static int Rows(ScreenModel model, int height) => ScreenLayout.BannerRows(height, model.Banner is not null);

    /// <summary>The banner's own row; call only where <see cref="Rows"/> is 1.</summary>
    /// <param name="model">The chrome content.</param>
    /// <param name="width">Terminal columns.</param>
    /// <param name="glyphs">The character set.</param>
    public static StyledLine RowLine(ScreenModel model, int width, GraphGlyphSet glyphs) =>
        Build(model.Banner!, width, glyphs).Line;

    /// <summary>The model for the status bar: on a terminal too short for the banner row its text stands in for an
    /// empty message.</summary>
    public static ScreenModel ForStatusBar(ScreenModel model, int height)
    {
        if (model.Banner is { } banner && height < ScreenLayout.MinimumHeightWithBanner && model.Message.Length == 0)
        {
            return model with { Message = banner.PlainText };
        }

        return model;
    }

    /// <summary>The mouse view of the chip that runs <paramref name="action"/>.</summary>
    public static string ViewOf(ActionId action)
    {
        if (action == ActionIds.OperationContinue)
        {
            return DefaultMouseMap.BannerContinueButton;
        }

        if (action == ActionIds.OperationAbort)
        {
            return DefaultMouseMap.BannerAbortButton;
        }

        if (action == ActionIds.ConflictOpen)
        {
            return DefaultMouseMap.BannerResolveButton;
        }

        if (action == ActionIds.ToolMergetool)
        {
            return DefaultMouseMap.BannerMergetoolButton;
        }

        return DefaultMouseMap.BannerSkipButton;
    }
}
