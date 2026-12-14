using Gitunia.Core.DiffPane;
using Gitunia.Tui.Views.Lists;

namespace Gitunia.Tui.App.Panes;

/// <summary>Brings the view choices of a diff list in line with the preferences it should start from (#1527).</summary>
public static class DiffViewPrefsApplier
{
    /// <summary>Sets wrap, the whitespace marks and side by side on a list source; the git-side options belong to the stores.</summary>
    /// <param name="source">The list source of one diff.</param>
    /// <param name="prefs">What the diff starts with.</param>
    public static void Apply(DiffListSource source, DiffViewPrefs prefs)
    {
        if (source.IsWrapped != prefs.Wrap)
        {
            source.SetWrapped(prefs.Wrap);
        }

        if (source.ShowsWhitespace != prefs.ShowWhitespace)
        {
            source.SetWhitespace(prefs.ShowWhitespace);
        }

        if (source.IsSideBySide != prefs.Split)
        {
            source.SetSideBySide(prefs.Split);
        }
    }
}
