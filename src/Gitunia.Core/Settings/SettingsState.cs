using System.Collections.Immutable;
using System.Globalization;
using Gitunia.Core.Config;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Editing;
using Gitunia.Core.Filtering;
using Gitunia.Core.Lists;
using Gitunia.Core.Settings.Models;
using Gitunia.Core.Text;

namespace Gitunia.Core.Settings;

/// <summary>
/// The open settings screen: the registry it shows, the values read from the file, the cursor in the two columns, the
/// filter and whatever is being edited. Pure; <see cref="SettingsReducer"/> moves it on and the controller carries out
/// the effects (writing the file).
/// </summary>
/// <param name="Definitions">The settings on offer, in registry order.</param>
/// <param name="Values">The value of each setting by id.</param>
/// <param name="Warnings">Why the value in the file of a setting is not valid, by id.</param>
/// <param name="Banner">Why the file cannot be edited; empty when it can.</param>
/// <param name="Column">The column that has the cursor.</param>
/// <param name="CategoryIndex">The selected category, an index into <see cref="Categories"/>.</param>
/// <param name="Cursor">The selected row of the settings column, an index into <see cref="Rows"/>.</param>
/// <param name="IsCollapsed">The screen is too narrow for two columns: one list with category headings.</param>
/// <param name="Matches">The filter: a <see cref="FilterList{T}"/> over every setting row and key line (contains matcher) whose query is the typed text and caret; empty text for none.</param>
/// <param name="IsEditingFilter">The filter box takes typed text.</param>
/// <param name="Choice">The choice whose options are listed, null for none.</param>
/// <param name="Input">The text being typed into a setting, null for none.</param>
/// <param name="Removal">The folder waiting for the answer to the removal question, null for none.</param>
/// <param name="KeyReference">The lines of the key reference, null for none.</param>
/// <param name="InputDraft">The text left in a number or folder box with Esc; it comes back when the same box opens again.</param>
public sealed record SettingsState(
    IReadOnlyList<SettingDefinition> Definitions,
    ImmutableDictionary<string, SettingValue> Values,
    ImmutableDictionary<string, string> Warnings,
    string Banner,
    SettingsColumn Column = SettingsColumn.Categories,
    int CategoryIndex = 0,
    int Cursor = 0,
    bool IsCollapsed = false,
    FilterList<SettingRow>? Matches = null,
    bool IsEditingFilter = false,
    ChoiceEdit? Choice = null,
    SettingsInput? Input = null,
    PendingRemoval? Removal = null,
    IReadOnlyList<KeyReferenceEntry>? KeyReference = null,
    SettingsInput? InputDraft = null)
{
    /// <summary>
    /// The filter list: the settings and key lines holding the typed text (in the screen's order), or every row while
    /// nothing is typed. The cursor stays <see cref="Cursor"/>, so the column keeps one cursor for filtered and plain rows.
    /// </summary>
    public FilterList<SettingRow> Matches { get; init; } = Matches ?? FilterLists.Of(
        FilterRows(Definitions, KeyReference ?? []),
        MatcherKind.Contains,
        UiTexts.NoMatch("setting"));

    /// <summary>What was typed in the filter box and its caret.</summary>
    public TextField FilterField => Matches.Field;

    /// <summary>What was typed in the filter box.</summary>
    public string Filter => Matches.Text;

    /// <summary>The lines of the key reference, in the order they are listed.</summary>
    public IReadOnlyList<KeyReferenceEntry> Reference => KeyReference ?? [];

    /// <summary>The categories that have at least one setting, in display order.</summary>
    public IReadOnlyList<SettingCategory> Categories =>
        [.. Definitions.Select(definition => definition.Category).Distinct().Order()];

    /// <summary>The file cannot be edited (the banner says why).</summary>
    public bool IsReadOnly => Banner.Length > 0;

    /// <summary>A filter is narrowing the list.</summary>
    public bool IsFiltering => Filter.Trim().Length > 0;

    /// <summary>The settings column lists the settings of every category (a filter or the collapsed layout).</summary>
    public bool ListsAllCategories => IsCollapsed || IsFiltering;

    /// <summary>Something is being typed (a number, a folder or the filter): the keymap is in Insert mode.</summary>
    public bool IsTyping => Input is not null || IsEditingFilter;

    /// <summary>The rows of the settings column.</summary>
    public IReadOnlyList<SettingRow> Rows
    {
        get
        {
            if (IsFiltering)
            {
                return Matches.Candidates;
            }

            var rows = new List<SettingRow>();
            foreach (var definition in ScopeDefinitions())
            {
                AddRows(rows, definition);
            }

            return rows;
        }
    }

    /// <summary>The row under the cursor, null when the column is empty.</summary>
    public SettingRow? Selected
    {
        get
        {
            var rows = Rows;
            return rows.Count == 0 ? null : rows[ListViewport.ClampIndex(Cursor, rows.Count)];
        }
    }

    /// <summary>The selected category, null when nothing is on offer.</summary>
    public SettingCategory? CurrentCategory
    {
        get
        {
            var categories = Categories;
            return categories.Count == 0 ? null : categories[ListViewport.ClampIndex(CategoryIndex, categories.Count)];
        }
    }

    /// <summary>The index of the cursor in the column that has it.</summary>
    public int ActiveIndex => Column == SettingsColumn.Categories && !ListsAllCategories ? CategoryIndex : Cursor;

    /// <summary>The number of rows in the column that has the cursor.</summary>
    public int ActiveCount
    {
        get
        {
            if (Column == SettingsColumn.Categories && !ListsAllCategories)
            {
                return Categories.Count;
            }

            return Rows.Count;
        }
    }

    /// <summary>
    /// The theme to show while the theme options are listed and the cursor is on one; null when no theme is being
    /// picked, so the kept theme applies.
    /// </summary>
    public ThemeChoice? PreviewTheme
    {
        get
        {
            if (Choice is { SettingId: SettingsRegistry.ThemeId } && Selected is { Kind: SettingRowKind.Option } row)
            {
                return SettingsValueReader.ThemeOf(row.Definition.Choices[row.Index]);
            }

            return null;
        }
    }

    /// <summary>
    /// The contrast to show while its options are listed and the cursor is on one; null when none is being picked.
    /// </summary>
    public ContrastLevel? PreviewContrast
    {
        get
        {
            if (Choice is { SettingId: SettingsRegistry.ContrastId }
                && Selected is { Kind: SettingRowKind.Option } row
                && ContrastLevels.TryParse(row.Definition.Choices[row.Index], out var level))
            {
                return level;
            }

            return null;
        }
    }

    /// <summary>Builds the state for a freshly read file.</summary>
    /// <param name="definitions">The settings on offer.</param>
    /// <param name="load">The values read from the file.</param>
    /// <param name="keyReference">The lines of the key reference, generated from the keymap.</param>
    public static SettingsState Create(
        IReadOnlyList<SettingDefinition> definitions,
        SettingsLoad load,
        IReadOnlyList<KeyReferenceEntry>? keyReference = null) =>
        new(definitions, load.Values, load.Warnings, load.Banner, KeyReference: keyReference);

    /// <summary>The value of a setting; its default shape when the file read gave none.</summary>
    /// <param name="definition">The setting.</param>
    public SettingValue ValueOf(SettingDefinition definition)
    {
        if (Values.TryGetValue(definition.Id, out var value))
        {
            return value;
        }

        var choice = definition.Choices.Count > 0 ? definition.Choices[0] : string.Empty;

        return new SettingValue(false, choice, definition.Minimum, [], IsDefault: true);
    }

    /// <summary>Moves the cursor of the column that has it to a row (clamped to the column).</summary>
    /// <param name="target">The wanted row.</param>
    public SettingsState MoveTo(int target)
    {
        var count = ActiveCount;
        var clamped = ListViewport.ClampIndex(target, count);
        if (Column == SettingsColumn.Categories && !ListsAllCategories)
        {
            return this with { CategoryIndex = clamped, Cursor = 0 };
        }

        return this with { Cursor = Choice is null ? clamped : WithinOptions(clamped) };
    }

    /// <summary>The state with the cursor back inside the rows after they changed.</summary>
    public SettingsState Clamped()
    {
        var rows = Rows.Count;
        var categories = Categories.Count;
        var cursor = ListViewport.ClampIndex(Cursor, rows);
        var category = ListViewport.ClampIndex(CategoryIndex, categories);

        return this with { Cursor = cursor, CategoryIndex = category };
    }

    /// <summary>
    /// Switches between the two-column and the collapsed layout when the screen width changes; the selected setting
    /// stays selected.
    /// </summary>
    /// <param name="collapsed">The screen is too narrow for two columns.</param>
    public SettingsState WithLayout(bool collapsed)
    {
        if (collapsed == IsCollapsed)
        {
            return this;
        }

        var selected = Selected;
        var changed = this with { IsCollapsed = collapsed, Column = SettingsColumn.Settings };

        if (selected is null)
        {
            return changed.Clamped();
        }

        return changed.Reveal(selected.Definition, selected.Kind, selected.Index);
    }

    /// <summary>Puts the cursor on a setting, a folder or an option, switching category when needed.</summary>
    /// <param name="definition">The setting.</param>
    /// <param name="kind">The kind of row to land on.</param>
    /// <param name="index">The folder or option number for an item or option row.</param>
    public SettingsState Reveal(
        SettingDefinition definition,
        SettingRowKind kind = SettingRowKind.Setting,
        int index = 0)
    {
        var categories = Categories;
        var categoryIndex = Math.Max(0, categories.ToList().IndexOf(definition.Category));
        var moved = this with { CategoryIndex = categoryIndex, Column = SettingsColumn.Settings };
        var rows = moved.Rows.ToList();
        var found = rows.FindIndex(
            row => row.Definition.Id == definition.Id && row.Kind == kind && row.Index == index);
        if (found < 0)
        {
            found = rows.FindIndex(row => row.Definition.Id == definition.Id);
        }

        return moved with { Cursor = Math.Max(0, found) };
    }

    /// <summary>Replaces the values after a write or a reload and drops anything half-edited.</summary>
    /// <param name="load">The values now in the file.</param>
    public SettingsState WithLoad(SettingsLoad load) =>
        (this with
        {
            Values = load.Values,
            Warnings = load.Warnings,
            Banner = load.Banner,
            Choice = null,
            Input = null,
            InputDraft = null,
            Removal = null,
        }).Clamped();

    /// <summary>
    /// Closes the number or folder box with Esc and keeps what was typed as a draft (<see cref="EditorHosts.SettingsInput"/>:
    /// Esc keeps the text), unless it is what the box opened with.
    /// </summary>
    public SettingsState WithInputLeft()
    {
        if (Input is not { } input)
        {
            return this;
        }

        var keeps = EditorHosts.SettingsInput.Escape == DraftPolicy.Keep && input.Text != StartTextOf(input);
        var draft = keeps ? input : null;

        return (this with { Input = null, InputDraft = draft }).Clamped();
    }

    /// <summary>The box as it opens: with the draft left by Esc when it is the same box, else as <paramref name="fresh"/>.</summary>
    /// <param name="fresh">The box with the text it opens with.</param>
    public SettingsInput Resume(SettingsInput fresh) =>
        InputDraft is { } draft
        && draft.Kind == fresh.Kind
        && draft.SettingId == fresh.SettingId
        && draft.ItemIndex == fresh.ItemIndex
            ? draft with { Field = TextField.Of(draft.Text) }
            : fresh;

    /// <summary>The state with other text in the number or folder box.</summary>
    /// <param name="field">The text now typed and its caret.</param>
    public SettingsState WithInputText(TextField field) =>
        Input is null ? this : this with { Input = Input with { Field = field } };

    /// <summary>The state with other text in the filter box; the list starts again at its top.</summary>
    /// <param name="field">The filter now typed and its caret; when only the caret changed, the list stays where it is.</param>
    public SettingsState WithFilterText(TextField field) =>
        field.Text == Filter
            ? this with { Matches = Matches.WithField(field) }
            : this with { Matches = Matches.WithField(field), Cursor = 0, Column = SettingsColumn.Settings };

    // While a choice is open the cursor stays among its options.
    private int WithinOptions(int target)
    {
        var rows = Rows.ToList();
        var first = rows.FindIndex(row => row.Kind == SettingRowKind.Option);
        var last = rows.FindLastIndex(row => row.Kind == SettingRowKind.Option);

        return first < 0 ? target : Math.Clamp(target, first, last);
    }

    private IEnumerable<SettingDefinition> ScopeDefinitions()
    {
        if (IsCollapsed)
        {
            // The long key reference goes last, so the other categories are reachable without passing it.
            return Definitions.OrderBy(definition => definition.Category == SettingCategory.KeyMapping ? 1 : 0)
                .ThenBy(definition => definition.Category);
        }

        var category = CurrentCategory;

        return Definitions.Where(definition => definition.Category == category);
    }

    // Every row the filter can show, in the order of the filtered column (by category): a setting is matched by its name
    // and help (a key reference also by any of its lines, so it stays while one matches), a key line by its title, keys
    // and action id.
    private static ImmutableArray<FilterItem<SettingRow>> FilterRows(
        IReadOnlyList<SettingDefinition> definitions,
        IReadOnlyList<KeyReferenceEntry> reference)
    {
        var items = ImmutableArray.CreateBuilder<FilterItem<SettingRow>>();
        foreach (var definition in definitions.OrderBy(definition => definition.Category))
        {
            var isReference = definition.Control == SettingControl.KeyReference;
            var texts = new List<string> { definition.Name, definition.Help };
            if (isReference)
            {
                texts.AddRange(reference.SelectMany(entry => new[] { entry.Title, entry.Keys, entry.ActionId }));
            }

            items.Add(new FilterItem<SettingRow>(new SettingRow(definition, SettingRowKind.Setting, 0), [.. texts]));
            for (var index = 0; isReference && index < reference.Count; index++)
            {
                var entry = reference[index];
                items.Add(new FilterItem<SettingRow>(
                    new SettingRow(definition, SettingRowKind.Binding, index),
                    [entry.Title, entry.Keys, entry.ActionId]));
            }
        }

        return items.ToImmutable();
    }

    private void AddRows(List<SettingRow> rows, SettingDefinition definition)
    {
        rows.Add(new SettingRow(definition, SettingRowKind.Setting, 0));

        if (definition.Control == SettingControl.PathList)
        {
            var paths = ValueOf(definition).Paths;
            for (var index = 0; index < paths.Length; index++)
            {
                rows.Add(new SettingRow(definition, SettingRowKind.Item, index));
            }

            if (Input is { Kind: SettingsInputKind.PathAdd } add && add.SettingId == definition.Id)
            {
                rows.Add(new SettingRow(definition, SettingRowKind.NewItem, paths.Length));
            }
        }
        else if (definition.Control == SettingControl.KeyReference)
        {
            for (var index = 0; index < Reference.Count; index++)
            {
                rows.Add(new SettingRow(definition, SettingRowKind.Binding, index));
            }
        }
        else if (Choice is { } choice && choice.SettingId == definition.Id)
        {
            for (var index = 0; index < definition.Choices.Count; index++)
            {
                rows.Add(new SettingRow(definition, SettingRowKind.Option, index));
            }
        }
    }

    // The text a box opens with: the number, the folder being changed, or nothing for a new folder.
    private string StartTextOf(SettingsInput input)
    {
        var definition = Definitions.FirstOrDefault(candidate => candidate.Id == input.SettingId);
        if (definition is null)
        {
            return string.Empty;
        }

        var value = ValueOf(definition);

        return input.Kind switch
        {
            SettingsInputKind.Number => value.Number.ToString(CultureInfo.InvariantCulture),
            SettingsInputKind.PathEdit when input.ItemIndex >= 0 && input.ItemIndex < value.Paths.Length =>
                value.Paths[input.ItemIndex],
            _ => string.Empty,
        };
    }
}
