namespace Gitunia.Core.Editing;

/// <summary>What a change does, to group typing into undo steps.</summary>
public enum TextChangeKind
{
    /// <summary>Not a change that joins with the next one.</summary>
    None,

    /// <summary>Typing the letters of a word.</summary>
    Word,

    /// <summary>Typing blanks and line breaks after a word.</summary>
    Gap,

    /// <summary>Deleting.</summary>
    Delete,

    /// <summary>A paste, a cut or typing over a selection: always a step of its own.</summary>
    Replace,
}
