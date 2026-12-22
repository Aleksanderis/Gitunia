namespace Gitunia.Core.Editing;

/// <summary>Data a host keeps in step with the text (where the conflicts sit), restored with an undo step.</summary>
public interface IEditorCompanion
{
    /// <summary>The data as it is now, never changed afterwards.</summary>
    object Capture();

    /// <summary>Takes captured data back; the text is already restored.</summary>
    /// <param name="captured">What <see cref="Capture"/> returned.</param>
    void Restore(object captured);
}
