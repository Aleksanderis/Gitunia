using System.Collections.Immutable;
using System.Text.Json;
using Gitunia.Core.Config;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Keymap;
using Gitunia.Core.Settings.Models;

namespace Gitunia.Core.Settings;

/// <summary>
/// Turns the text of <c>config.json</c> into the values the settings screen shows, the options the running app uses and
/// the reasons a value in the file is not valid. Pure: the folder check is injected.
/// </summary>
public static class SettingsValueReader
{
    private const string NotEditable = "config.json cannot be edited";

    /// <summary>Reads the settings from a snapshot of the file.</summary>
    /// <param name="snapshot">The file as read by the config writer.</param>
    /// <param name="homeDirectory">What a leading <c>~</c> in a scan root stands for.</param>
    /// <param name="directoryExists">Whether a folder exists (injected so this stays pure).</param>
    /// <param name="themeNames">The names of the theme files that exist; null for the built-in ones only.</param>
    /// <param name="defaultLabelCaps">What the label caps are when the file does not set them.</param>
    public static SettingsLoad Read(
        ConfigSnapshot snapshot,
        string homeDirectory,
        Func<string, bool> directoryExists,
        IReadOnlyCollection<string>? themeNames = null,
        LabelCapStyle defaultLabelCaps = LabelCapStyle.Rounded)
    {
        var problems = new List<ConfigProblem>();
        var banner = snapshot.Error is { } error ? $"{NotEditable}: {error}" : string.Empty;
        var document = new ConfigDocument();
        if (banner.Length == 0 && snapshot.Text.Trim().Length > 0)
        {
            document = ConfigLoader.Parse(snapshot.Text, problems);
            if (problems.Count > 0)
            {
                banner = $"{NotEditable}: {problems[0]}";
                problems.Clear();
            }
        }

        var theme = ThemeConfigurator.Parse(document.Theme, problems, themeNames);
        var options = OptionsConfigurator.Read(document, homeDirectory, directoryExists, problems, defaultLabelCaps);
        var values = ImmutableDictionary.CreateBuilder<string, SettingValue>();
        values[SettingsRegistry.ThemeId] = SettingValue.OfChoice(ThemeName(theme));
        values[SettingsRegistry.ContrastId] = SettingValue.OfChoice(ContrastLevels.NameOf(options.Contrast));
        values[SettingsRegistry.LabelCapsId] = SettingValue.OfChoice(LabelCapName(options.LabelCaps));
        values[SettingsRegistry.LaneStyleId] = SettingValue.OfChoice(LaneStyleName(options.LaneStyle));
        values[SettingsRegistry.UncommittedRowId] = SettingValue.OfFlag(options.ShowUncommittedRow);
        values[SettingsRegistry.WhichKeyId] = SettingValue.OfChoice(options.WhichKeyPopup ? "on" : "off");
        values[SettingsRegistry.StatusBarHintsId] = SettingValue.OfChoice(StatusBarHintName(options.StatusBarHints));
        values[SettingsRegistry.CommandLevelId] = SettingValue.OfChoice(CommandLevels.NameOf(options.CommandLevel));
        values[SettingsRegistry.CopyOnSelectId] = SettingValue.OfFlag(options.CopyOnSelect);
        values[SettingsRegistry.UpdateCheckId] = SettingValue.OfFlag(options.UpdateCheck);
        values[SettingsRegistry.ReloadSessionId] = SettingValue.OfFlag(options.ReloadSession);
        values[SettingsRegistry.OpenCurrentDirectoryId] = SettingValue.OfFlag(options.OpenCurrentDirectory);
        values[SettingsRegistry.AutoFetchId] = SettingValue.OfFlag(options.AutoFetch);
        values[SettingsRegistry.AutoFetchMinutesId] = SettingValue.OfNumber(options.AutoFetchMinutes);
        values[SettingsRegistry.DiffWrapId] = SettingValue.OfFlag(options.DiffView.Wrap);
        values[SettingsRegistry.DiffSplitId] = SettingValue.OfFlag(options.DiffView.Split);
        values[SettingsRegistry.DiffIgnoreWhitespaceId] = SettingValue.OfFlag(options.DiffView.Options.IgnoreWhitespace);
        values[SettingsRegistry.DiffShowWhitespaceId] = SettingValue.OfFlag(options.DiffView.ShowWhitespace);
        values[SettingsRegistry.DiffContextId] = SettingValue.OfNumber(options.DiffView.Options.ContextLines);
        values[SettingsRegistry.ShowBranchId] = SettingValue.OfFlag(options.ShowBranchInTab);
        values[SettingsRegistry.ScanRootsId] = ReadScanRoots(document.ScanRoots);

        return new SettingsLoad(values.ToImmutable(), WarningsOf(problems), banner, options, theme);
    }

    /// <summary>The option a theme shows as; the old dark and light values show as their Catppuccin themes.</summary>
    /// <param name="theme">The theme.</param>
    public static string ThemeName(ThemeChoice theme) => theme.Name switch
    {
        ThemeChoice.DarkName => ThemeChoice.MochaName,
        ThemeChoice.LightName => ThemeChoice.LatteName,
        _ => theme.Name,
    };

    /// <summary>The option a label cap style shows as (and is written as).</summary>
    /// <param name="style">The style.</param>
    public static string LabelCapName(LabelCapStyle style) => style switch
    {
        LabelCapStyle.Rounded => "rounded",
        LabelCapStyle.Angled => "angled",
        _ => "none",
    };

    /// <summary>The option a graph line style shows as (and is written as).</summary>
    /// <param name="style">The style.</param>
    public static string LaneStyleName(LaneStyle style) => style switch
    {
        LaneStyle.Heavy => "heavy",
        _ => "light",
    };

    /// <summary>The option a status bar hint mode shows as (and is written as).</summary>
    /// <param name="mode">The mode.</param>
    public static string StatusBarHintName(StatusBarHintMode mode) => mode switch
    {
        StatusBarHintMode.Minimal => "minimal",
        StatusBarHintMode.Off => "off",
        _ => "full",
    };

    /// <summary>The theme a choice option stands for.</summary>
    /// <param name="text">The option text.</param>
    public static ThemeChoice ThemeOf(string text) => ThemeChoice.FromText(text);

    // The list as written, so editing it never rewrites an entry the user typed (a leading ~ stays one).
    private static SettingValue ReadScanRoots(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Array } array)
        {
            return SettingValue.OfPaths([], isDefault: true);
        }

        var entries = array.EnumerateArray()
            .Where(entry => entry.ValueKind == JsonValueKind.String)
            .Select(entry => entry.GetString() ?? string.Empty);

        return SettingValue.OfPaths(entries);
    }

    private static ImmutableDictionary<string, string> WarningsOf(IReadOnlyList<ConfigProblem> problems)
    {
        var warnings = ImmutableDictionary.CreateBuilder<string, string>();
        foreach (var definition in SettingsRegistry.All)
        {
            var match = problems.FirstOrDefault(problem => Concerns(problem.Path, definition.ConfigKey));
            if (match is not null)
            {
                warnings[definition.Id] = match.Message;
            }
        }

        return warnings.ToImmutable();
    }

    // The problem path is the key, a parent of it (tabs for tabs.showBranch) or an entry of it (scanRoots[2]).
    private static bool Concerns(string problemPath, string key)
    {
        if (problemPath.Length == 0 || key.Length == 0)
        {
            return false;
        }

        return problemPath == key
            || key.StartsWith($"{problemPath}.", StringComparison.Ordinal)
            || problemPath.StartsWith($"{key}[", StringComparison.Ordinal)
            || problemPath.StartsWith($"{key}.", StringComparison.Ordinal);
    }
}
