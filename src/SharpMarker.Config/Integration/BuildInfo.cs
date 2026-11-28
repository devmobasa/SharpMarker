namespace SharpMarker.Config;

/// <summary>
/// One executable's build snapshot: the product version and, when the embedded metadata names one, the complete source
/// revision. The executable reads its own informational version; this value never queries Git, a checkout or a launcher.
/// </summary>
/// <remarks>
/// A source revision names the commit the build started from. It does not prove that the build had no uncommitted changes.
/// </remarks>
public sealed record BuildInfo
{
    /// <summary>
    /// The product name every platform shows and copies with every snapshot: in titles, menus and messages, and as the Windows launcher,
    /// sign-in shortcut and install folder. Persisted folders have names of their own, so changing this one moves no one's files.
    /// </summary>
    public const string ProductName = "Wayscriber";

    /// <summary>The version shown when the embedded text is missing or is not a usable version.</summary>
    public const string UnknownVersion = "unknown";

    /// <summary>The characters a full Git revision has. A short or decorated revision is not recognized.</summary>
    public const int RevisionLength = 40;

    /// <summary>The characters a short revision shows.</summary>
    public const int ShortRevisionLength = 7;

    private const int MaximumVersionLength = 64;

    private BuildInfo( string version, string? revision )
    {
        Version = version;
        Revision = revision;
    }

    /// <summary>The product version with any pre-release suffix, without build metadata, such as <c>0.1.0</c>.</summary>
    public string Version { get; }

    /// <summary>The complete lowercase 40-character source revision, or null when the build did not embed a recognizable one.</summary>
    public string? Revision { get; }

    /// <summary>The revision's first seven characters, for reading.</summary>
    public string? ShortRevision => Revision?[..ShortRevisionLength];

    /// <summary>
    /// Reads an informational version such as <c>0.1.0+&lt;40 hex&gt;</c>. The version is the text before the first <c>+</c>;
    /// the revision is the last dot-separated identifier of the build metadata when it is 40 hexadecimal characters, so
    /// <c>0.1.0-rc.1+local.&lt;40 hex&gt;</c> also has one. Anything else keeps the usable version and has no revision.
    /// </summary>
    public static BuildInfo Parse( string? informationalVersion )
    {
        var text = informationalVersion?.Trim( ) ?? "";
        var separator = text.IndexOf( '+', StringComparison.Ordinal );
        var version = separator < 0 ? text : text[..separator];
        var metadata = separator < 0 ? "" : text[(separator + 1)..];

        var identifier = metadata[(metadata.LastIndexOf( '.' ) + 1)..];
        var revision = IsRevision( identifier ) ? identifier.ToLowerInvariant( ) : null;

        return new( IsVersion( version ) ? version : UnknownVersion, revision );
    }

    private static bool IsVersion( string version ) => version.Length is > 0 and <= MaximumVersionLength &&
                                                       version.All( character => char.IsAsciiLetterOrDigit( character ) || character is '.' or '-' ) &&
                                                       char.IsAsciiDigit( version[0] );

    private static bool IsRevision( string identifier ) => identifier.Length == RevisionLength && identifier.All( char.IsAsciiHexDigit );
}

/// <summary>Invariant build diagnostics; About supplies its own selected text for display and clipboard content.</summary>
public static class BuildInfoDiagnostics
{
    /// <summary>The commit row's text when the build has no recognizable revision.</summary>
    private const string UnavailableCommit = "Source commit unavailable";

    /// <summary>
    /// Product name, version and complete revision as plain text, one fact per line and no trailing newline, for example
    /// <c>Wayscriber</c>, <c>Version: 0.1.0</c>, <c>Commit: &lt;40 hex&gt;</c>. A build without a revision says <c>Commit: unavailable</c>.
    /// </summary>
    public static string DetailsInvariant( BuildInfo build )
    {
        ArgumentNullException.ThrowIfNull( build );

        return string.Join( '\n', BuildInfo.ProductName, "Version: " + build.Version, "Commit: " + (build.Revision ?? "unavailable") );
    }

    /// <summary>The commit row's reading text: the short revision, or <see cref="UnavailableCommit"/>.</summary>
    public static string CommitInvariant( BuildInfo build )
    {
        ArgumentNullException.ThrowIfNull( build );

        return build.ShortRevision ?? UnavailableCommit;
    }
}
