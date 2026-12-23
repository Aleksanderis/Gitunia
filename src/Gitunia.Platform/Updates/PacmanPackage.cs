namespace Gitunia.Platform.Updates;

/// <summary>
/// Which pacman package put the binary there, told by the files the package installs next to it under <c>share/</c>.
/// </summary>
public enum PacmanPackage
{
    /// <summary>None of the known layouts (someone's own packaging, or not a pacman install).</summary>
    Unknown,

    /// <summary>The community AUR package <c>gitunia</c>, built from source.</summary>
    AurSource,

    /// <summary>The community AUR package <c>gitunia-bin</c>, the release binary.</summary>
    AurBinary,

    /// <summary>The <c>gitunia</c> package our releases shipped before the AUR ones took over (#1612).</summary>
    OldRelease,
}
