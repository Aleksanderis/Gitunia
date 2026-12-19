using Gitunia.Core.Config.Models;
using Gitunia.Platform.Terminal;
using Terminal.Gui.Drawing;

namespace Gitunia.Tui.Views.Theme;

// The 24-bit scheme built from the terminal's own colours: its palette for the accents, blends of its foreground and
// background for the muted text and the tints, and every text colour moved until it reads where it is drawn. The page
// and the body text stay the terminal's default, unless the settings say to paint them.
public sealed partial class PaletteTable
{
    // Palette indexes. The normal colours are used on light and dark alike: several themes put greys on the bright ones.
    private const int AnsiRed = 1;
    private const int AnsiGreen = 2;
    private const int AnsiYellow = 3;
    private const int AnsiBlue = 4;
    private const int AnsiMagenta = 5;
    private const int AnsiCyan = 6;
    private const int AnsiBrightOffset = 8;

    // How far (as a contrast ratio against the page) each tint stands out, on a dark and on a light background.
    private static readonly TintRatios DarkTints = new(1.75, 1.2, 1.12, 1.1, 1.35);
    private static readonly TintRatios LightTints = new(1.4, 1.15, 1.1, 1.08, 1.25);

    private const double TintStep = 0.02;
    private const double MaximumTintShare = 0.6;

    // A range stands out more than the selected row by this factor.
    private const double RangeContrastFactor = 1.12;

    // A tint stops before black or white text would drop below this on it, so that text stays possible.
    private const double TintHeadroom = 5.5;

    // Text dimmer than this (or than the level's own ratio, if lower) is no colour to mix tints from.
    private const double TintTextContrast = 3.0;

    // Under this contrast of the terminal's own text the terminal level draws weaker tints, down to the share below.
    private const double FullStrengthContrast = 7.0;
    private const double WeakestTintStrength = 0.5;

    private static PaletteTable FromTerminal(TerminalColors terminal, bool paintsBase, ContrastLevel level)
    {
        var targets = ContrastTargets.For(level);
        var page = Rgb(terminal.Background);
        var text = Rgb(terminal.Foreground);
        var isLight = LuminanceOf(page) >= LightnessMiddle;
        var extreme = isLight ? Rgb(0x000000) : Rgb(0xffffff);
        var towards = ContrastOf(text, page) >= Math.Min(TintTextContrast, targets.Text) ? text : extreme;
        var blue = Rgb(terminal.Ansi[AnsiBlue]);
        var tints = isLight ? LightTints : DarkTints;
        if (level == ContrastLevel.Terminal)
        {
            tints = Dimmed(tints, ContrastOf(text, page));
        }

        var accentTint = Blend(towards, blue, 0.35);

        var selection = Tint(page, accentTint, extreme, tints.Selection);
        var dim = Tint(page, towards, extreme, tints.Dim);
        var group = Tint(page, towards, extreme, tints.Group);
        var bar = Tint(page, towards, extreme, tints.Bar);
        var button = Tint(page, towards, extreme, tints.Button);
        var rangeRatio = ContrastOf(selection, page) * RangeContrastFactor;
        var range = Tint(page, Blend(towards, blue, 0.5), extreme, rangeRatio);
        // At the terminal level a colour is judged on the page alone; what a tint would hide is raised as it is drawn.
        Color[] surfaces = [page, dim, group, bar];
        Color[] filled = [.. surfaces, button];
        Color[] texts = [.. surfaces, selection, range, button];
        if (targets.JudgesThePageOnly)
        {
            surfaces = [page];
            filled = [page];
            texts = [page];
        }

        var accent = Accent24(blue, extreme, filled, selection, targets);
        var good = Accent24(Rgb(terminal.Ansi[AnsiGreen]), extreme, filled, selection, targets);
        var bad = Accent24(Rgb(terminal.Ansi[AnsiRed]), extreme, filled, selection, targets);
        var warn = Accent24(Rgb(terminal.Ansi[AnsiYellow]), extreme, filled, selection, targets);
        var added = Blend(page, good, 0.16);
        var removed = Blend(page, bad, 0.16);
        if (!targets.JudgesThePageOnly)
        {
            good = Nudge(good, extreme, targets.Text, added);
            bad = Nudge(bad, extreme, targets.Text, removed);
            texts = [.. texts, added, removed];
        }

        var muted = Nudge(Blend(towards, page, 0.3), extreme, targets.Muted, surfaces);
        var mutedOnSelection = Nudge(muted, extreme, targets.Muted, selection);
        var subtle = Nudge(Blend(muted, page, 0.55), extreme, targets.Subtle, page, group);
        var subtleOnSelection = Nudge(
            Blend(mutedOnSelection, selection, 0.3),
            extreme,
            targets.Subtle,
            selection,
            dim,
            added,
            removed);
        var body = Nudge(text, extreme, targets.Text, texts);
        var lanes = TerminalLanes(terminal, extreme, surfaces, selection, targets);

        return new PaletteTable
        {
            Accent = accent,
            Good = good,
            Bad = bad,
            Remote = Accent24(Rgb(terminal.Ansi[AnsiMagenta]), extreme, filled, selection, targets),
            Warn = warn,
            Info = Accent24(Rgb(terminal.Ansi[AnsiCyan]), extreme, filled, selection, targets),
            Muted = muted,
            MutedOnSelection = mutedOnSelection,
            Subtle = subtle,
            SubtleOnSelection = subtleOnSelection,
            AddedWord = added,
            RemovedWord = removed,
            Border = Nudge(Blend(page, towards, 0.4), extreme, targets.Divider, page, group),
            BarBackground = bar,
            SelectionFocused = selection,
            SelectionDim = dim,
            GroupBackground = group,
            TabButtonBackground = button,
            SelectedTabBackground = button,
            // Black or white, whichever reads better on each fill: the page colour is dark on a dim blue (#1563).
            ChipForeground = ReadableOn(accent, Color.None),
            GoodChipForeground = ReadableOn(good, Color.None),
            WarnChipForeground = ReadableOn(warn, Color.None),
            BadChipForeground = ReadableOn(bad, Color.None),
            ChipBackground = accent,
            MatchForeground = ReadableOn(warn, Color.None),
            MatchBackground = warn,

            // Default text is the terminal's own unless that does not read on the page or on a tinted row.
            BaseForeground = body == text && !paintsBase ? Color.None : body,
            BaseBackground = paintsBase ? page : Color.None,
            RangeBackground = range,
            Lanes = lanes,
            // Nothing else can beat both black and white on a fill (#1561).
            LaneLabelForegrounds = ReadableOn(lanes, Color.None),
            SelectionFocusedStyle = TextStyle.Bold,
            TextContrast = targets.Text,
            MarkContrast = targets.Mark,
            TintContrast = targets.OnTint,
            TerminalText = body,
        };
    }

    // A terminal with dim text gets tints that are as much weaker.
    private static TintRatios Dimmed(TintRatios tints, double textContrast)
    {
        var strength = Math.Clamp(textContrast / FullStrengthContrast, WeakestTintStrength, 1.0);

        return new TintRatios(
            Dimmed(tints.Selection, strength),
            Dimmed(tints.Dim, strength),
            Dimmed(tints.Group, strength),
            Dimmed(tints.Bar, strength),
            Dimmed(tints.Button, strength));
    }

    private static double Dimmed(double ratio, double strength) => 1 + ((ratio - 1) * strength);

    // The farthest step from the page towards the colour that does not pass the wanted ratio, and leaves room for text.
    private static Color Tint(Color page, Color towards, Color extreme, double ratio)
    {
        var tint = Blend(page, towards, TintStep);
        for (var share = TintStep * 2; share <= MaximumTintShare; share += TintStep)
        {
            var candidate = Blend(page, towards, share);
            if (ContrastOf(tint, page) >= ratio || ContrastOf(extreme, candidate) < TintHeadroom)
            {
                break;
            }

            tint = candidate;
        }

        return tint;
    }

    // An accent reads at the text ratio on the surfaces, and at the lower one on the selection.
    private static Color Accent24(
        Color color,
        Color extreme,
        Color[] surfaces,
        Color selection,
        ContrastTargets targets)
    {
        var readable = Nudge(color, extreme, targets.Text, surfaces);

        return Nudge(readable, extreme, targets.AccentOnSelection, selection);
    }

    // The colour moved towards black or white until it has the wanted contrast on every background.
    private static Color Nudge(Color color, Color extreme, double minimum, params Color[] backgrounds)
    {
        var candidate = color;
        for (var share = ReadableStep; share < 1.0; share += ReadableStep)
        {
            if (ReadsOnAll(candidate, backgrounds, minimum))
            {
                return candidate;
            }

            candidate = Blend(color, extreme, share);
        }

        return extreme;
    }

    private static bool ReadsOnAll(Color color, Color[] backgrounds, double minimum) =>
        backgrounds.All(background => ContrastOf(color, background) >= minimum);

    // The six colours of the palette, then the bright ones that differ from them.
    private static Color[] TerminalLanes(
        TerminalColors terminal,
        Color extreme,
        Color[] surfaces,
        Color selection,
        ContrastTargets targets)
    {
        int[] indexes = [AnsiBlue, AnsiGreen, AnsiYellow, AnsiMagenta, AnsiRed, AnsiCyan];
        var colors = indexes.Concat(indexes.Select(index => index + AnsiBrightOffset));

        return
        [
            .. colors
                .Select(index => Nudge(Rgb(terminal.Ansi[index]), extreme, targets.Text, surfaces))
                .Select(color => Nudge(color, extreme, targets.AccentOnSelection, selection))
                .Distinct(),
        ];
    }
}
