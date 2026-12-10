namespace SharpMarker.Tooling;

/// <summary>
/// The folders of a release archive's <c>/usr</c> tree that the staging, the deb and rpm builds and the install checks agree on. Each
/// is relative to the archive's top directory, which a package installs as <c>/usr</c>.
/// </summary>
public static class ArchivePaths
{
    public const string Bin = "bin";

    public const string Lib = "lib";

    public const string Share = "share";

    public const string UserUnits = "lib/systemd/user";

    public const string Applications = "share/applications";

    public const string Hicolor = "share/icons/hicolor";

    public const string Pixmaps = "share/pixmaps";

    public const string Licences = "share/licenses";

    public const string Documentation = "share/doc";

    /// <summary>The Configurator's payload folder beside the overlay in <c>lib/&lt;package&gt;</c>, where the overlay looks for it.</summary>
    public const string ConfiguratorFolder = "configurator";

    /// <summary>The folders of the archive's <c>/usr</c> tree, which is all a package installs from it.</summary>
    public static IReadOnlyList<string> UsrTree { get; } = [Bin, Lib, Share];

    internal const string BashCompletions = "share/bash-completion/completions";

    internal const string ZshCompletions = "share/zsh/site-functions";

    internal const string FishCompletions = "share/fish/vendor_completions.d";

    public static IReadOnlyList<(string Shell, string Destination)> Completions( PackageIdentity identity ) =>
    [
        ("bash", $"{BashCompletions}/{identity.Binary}"),
        ("zsh", $"{ZshCompletions}/_{identity.Binary}"),
        ("fish", $"{FishCompletions}/{identity.Binary}.fish")
    ];

    public static string Library( PackageIdentity identity ) => $"{Lib}/{identity.Package}";
}
