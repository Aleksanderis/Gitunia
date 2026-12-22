namespace Gitunia.Core.Editing;

/// <summary>A filter that is shown but not being typed; a click on it starts typing there.</summary>
public enum IdleField
{
    /// <summary>The sidebar filter.</summary>
    Sidebar,

    /// <summary>The file filter of the details pane.</summary>
    FileTree,

    /// <summary>The help filter.</summary>
    Help,

    /// <summary>The settings filter.</summary>
    Settings,
}
