using System.Collections.Frozen;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Editing;

/// <summary>The keymap actions every text editor takes, as editor commands.</summary>
public static class EditorActions
{
    private static readonly FrozenDictionary<ActionId, TextCommand> Commands = new Dictionary<ActionId, TextCommand>
    {
        [ActionIds.EditorCopy] = TextCommand.Copy,
        [ActionIds.EditorCut] = TextCommand.Cut,
        [ActionIds.EditorPaste] = TextCommand.Paste,
        [ActionIds.EditorUndo] = TextCommand.Undo,
        [ActionIds.EditorRedo] = TextCommand.Redo,
        [ActionIds.EditorSelectAll] = TextCommand.SelectAll,
        [ActionIds.EditorSelect] = TextCommand.ToggleSelect,
        [ActionIds.EditorSelectLines] = TextCommand.ToggleSelectLines,
        [ActionIds.EditorSelectLine] = TextCommand.SelectLine,
        [ActionIds.EditorCopyLine] = TextCommand.CopyLine,
        [ActionIds.WorkingTreeMessageSelectWord] = TextCommand.SelectWord,
    }.ToFrozenDictionary();

    /// <summary>The command of an action, null when it is not an editor action.</summary>
    /// <param name="action">The action.</param>
    public static TextCommand? CommandOf(ActionId action) =>
        Commands.TryGetValue(action, out var command) ? command : null;

    /// <summary>True for the actions of this table.</summary>
    /// <param name="action">The action.</param>
    public static bool Contains(ActionId action) => Commands.ContainsKey(action);
}
