using System.Collections.Immutable;
using Gitunia.App.DiffPane;
using Gitunia.App.Sync;
using Gitunia.App.Tabs;
using Gitunia.Core.Config.Models;
using Gitunia.Tui.App.Config;
using Gitunia.Tui.App.Tabs;
using Gitunia.Tui.Views;

namespace Gitunia.Tui.App.Shell;

/// <summary>Makes the options and the theme of the settings screen take effect in the running app (ux-settings.md, "Settings screen").</summary>
/// <param name="config">The configuration the app follows.</param>
/// <param name="targets">
/// What a change reaches: the overlays, the picker, the terminal, the main view and the graph's binder.
/// </param>
/// <param name="factory">Builds the sessions of new tabs with the current glyphs.</param>
/// <param name="registry">The open tabs, whose graphs are redrawn with new glyphs.</param>
/// <param name="panes">The graph list and the screen to lay out again.</param>
/// <param name="updateChecks">Starts or ends the update hint's check when its option changes.</param>
/// <param name="autoFetch">Takes the background fetch options.</param>
/// <param name="repoViews">Takes the diff defaults, which the next tabs start from.</param>
public sealed class OptionsApplier(
    LiveConfig config,
    OptionTargets targets,
    TerminalTabSessionFactory factory,
    TabSessionRegistry<TerminalTabSession> registry,
    PaneViews panes,
    UpdateCheckStarter updateChecks,
    AutoFetchScheduler autoFetch,
    RepoViewStore repoViews)
{
    /// <summary>The settings screen changed the file: the running app takes the new options at once.</summary>
    /// <param name="options">The options now in the file.</param>
    public void ApplyOptions(ConfigOptions options)
    {
        var updateCheckChanged = config.Options.UpdateCheck != options.UpdateCheck;
        config.ChangeOptions(options);
        if (updateCheckChanged)
        {
            updateChecks.Request();
        }

        repoViews.Defaults = options.DiffView;
        autoFetch.Configure(options.AutoFetch, TimeSpan.FromMinutes(options.AutoFetchMinutes));
        ApplyGlyphs(options);
        targets.Binder.ShowsUncommittedRow = options.ShowUncommittedRow;
        targets.Overlays.OnOptionsChanged();
        if (!SameRoots(targets.Picker.ScanRoots, options.ScanRoots))
        {
            targets.Picker.ChangeScanRoots(options.ScanRoots);
        }

        panes.Chrome.Relayout();
    }

    /// <summary>
    /// The theme on screen changed (previewed, kept or restored by the settings screen): the palette is rebuilt and every
    /// view repainted. An auto theme shows the terminal's colours last seen and asks for them again, so one that was
    /// not asked for at start gets them now.
    /// </summary>
    /// <param name="theme">The theme to show.</param>
    public void ApplyTheme(ThemeChoice theme)
    {
        if (config.Theme == theme)
        {
            return;
        }

        config.ChangeTheme(theme);
        targets.Terminal.ConfigurePalette();
        targets.View.RefreshPalette();
        targets.Colors.Request();
    }

    /// <summary>The contrast of the auto theme on screen changed: the palette is rebuilt and every view repainted.</summary>
    /// <param name="contrast">The contrast to show.</param>
    public void ApplyContrast(ContrastLevel contrast)
    {
        if (config.Contrast == contrast)
        {
            return;
        }

        config.ChangeContrast(contrast);
        targets.Terminal.ConfigurePalette();
        targets.View.RefreshPalette();
    }

    // The caps change the graph labels and the line style the graph lanes: every tab's graph is redrawn with the new set.
    private void ApplyGlyphs(ConfigOptions options)
    {
        if (!config.ChangeGlyphs(options))
        {
            return;
        }

        factory.Glyphs = config.Glyphs;
        foreach (var session in registry.Values)
        {
            session.Source.Glyphs = config.Glyphs;
        }

        panes.Graph.SetNeedsDraw();
    }

    private static bool SameRoots(ImmutableArray<string>? current, ImmutableArray<string>? other)
    {
        if (current is null || other is null)
        {
            return current is null && other is null;
        }

        return current.Value.SequenceEqual(other.Value);
    }
}
