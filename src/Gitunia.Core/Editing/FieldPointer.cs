namespace Gitunia.Core.Editing;

/// <summary>What the mouse does in a one-line field.</summary>
public enum FieldPointerKind
{
    /// <summary>A click: the caret goes there and the selection ends.</summary>
    Place,

    /// <summary>A drag or a Shift-click: the selection reaches from the caret's old place to the pointer.</summary>
    Extend,

    /// <summary>A double-click: the word there is selected.</summary>
    Word,
}

/// <summary>
/// A pointer action in a one-line field, sent to the field like a key
/// (<see cref="Keymap.Models.KeyEvent.FieldPointer"/>).
/// </summary>
/// <param name="Kind">What it does.</param>
/// <param name="Index">The index into the field's text under the pointer.</param>
/// <param name="First">The first index the field showed, so that it keeps showing the same part.</param>
public readonly record struct FieldPointer(FieldPointerKind Kind, int Index, int First = 0);
