namespace Gitunia.Core.Editing;

/// <summary>The commands of every text editor.</summary>
public enum TextCommand
{
    /// <summary>Copy the selection (<c>Ctrl-c</c>, <c>y</c>).</summary>
    Copy,

    /// <summary>Copy and delete the selection (<c>Ctrl-x</c>, <c>d</c>).</summary>
    Cut,

    /// <summary>Paste the clipboard (<c>Ctrl-v</c>, <c>p</c>).</summary>
    Paste,

    /// <summary>Paste it before the cursor, whole lines above its line (<c>P</c>).</summary>
    PasteBefore,

    /// <summary>Copy the cursor's line (<c>yy</c>).</summary>
    CopyLine,

    /// <summary>Undo a typing step.</summary>
    Undo,

    /// <summary>Redo it.</summary>
    Redo,

    /// <summary><c>Ctrl-a</c>.</summary>
    SelectAll,

    /// <summary><c>v</c>.</summary>
    ToggleSelect,

    /// <summary><c>V</c>.</summary>
    ToggleSelectLines,

    /// <summary>The line at the cursor (a triple click).</summary>
    SelectLine,

    /// <summary>The word at the cursor (a double click, <c>iw</c>).</summary>
    SelectWord,
}
