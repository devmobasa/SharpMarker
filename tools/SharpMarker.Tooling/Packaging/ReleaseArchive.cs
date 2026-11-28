namespace SharpMarker.Tooling;

/// <summary>One architecture's archive in a recipe, with its SHA-256 from <c>checksums.txt</c>, or null while the recipe is unpinned.</summary>
public sealed record ArchiveSource( string Architecture, string? Sha256 )
{
    /// <summary>The committed recipes before a release exists: x86_64 only, with no checksum yet.</summary>
    public static IReadOnlyList<ArchiveSource> Unpinned { get; } = [new( ReleaseArchive.X8664, null )];

    /// <summary>Every architecture whose archive <c>checksums.txt</c> lists, which must include x86_64.</summary>
    public static IReadOnlyList<ArchiveSource> Pinned( ReleaseChecksums checksums, PackageIdentity identity, string version )
    {
        var sources = ReleaseArchive.Architectures
            .Select( architecture => Listed( checksums, identity, version, architecture ) )
            .Where( source => source.Sha256 is not null )
            .ToArray( );

        var required = ReleaseArchive.FileName( identity, version, ReleaseArchive.X8664 );
        if ( !sources.Any( source => source.Architecture == ReleaseArchive.X8664 ) )
        {
            throw new InvalidDataException( ReleaseArchive.ChecksumsFile + " does not list " + required );
        }

        return sources;
    }

    private static ArchiveSource Listed( ReleaseChecksums checksums, PackageIdentity identity, string version, string architecture ) =>
        new( architecture, checksums.Find( ReleaseArchive.FileName( identity, version, architecture ) ) );
}

/// <summary>
/// The release archive's names from the packaging contract: <c>&lt;package&gt;-v&lt;version&gt;-linux-&lt;arch&gt;.tar.gz</c> with one top
/// directory of the same name, published with <c>checksums.txt</c> and <c>manifest.json</c> beside it on the identity's release page.
/// </summary>
public static class ReleaseArchive
{
    public const string ChecksumsFile = "checksums.txt";

    public const string ManifestFile = "manifest.json";

    public const string X8664 = "x86_64";

    public const string Aarch64 = "aarch64";

    private const string ArchiveExtension = ".tar.gz";

    /// <summary>Every architecture a release may publish, in the order recipes list them. x86_64 ships first; aarch64 follows later.</summary>
    public static IReadOnlyList<string> Architectures { get; } = [X8664, Aarch64];

    public static string TopDirectory( PackageIdentity identity, string version, string architecture ) =>
        TopDirectory( identity.Package, version, architecture );

    /// <summary>The top directory from plain parts, which a recipe may give as its own variables.</summary>
    public static string TopDirectory( string package, string version, string architecture ) => $"{package}-v{version}-linux-{architecture}";

    public static string FileName( PackageIdentity identity, string version, string architecture ) =>
        FileName( identity.Package, version, architecture );

    public static string FileName( string package, string version, string architecture ) => TopDirectory( package, version, architecture ) + ArchiveExtension;

    public static string DownloadUrl( PackageIdentity identity, string version, string architecture ) =>
        DownloadUrl( identity.Releases, identity.Package, version, architecture );

    /// <summary>The archive's address on the release page, from plain parts, which a recipe may give as its own variables.</summary>
    public static string DownloadUrl( string releases, string package, string version, string architecture ) =>
        $"{releases}/download/v{version}/{FileName( package, version, architecture )}";

    /// <summary>The architecture whose archive name this is, or null when the name is not one of this release's archives.</summary>
    public static string? ArchitectureOf( PackageIdentity identity, string version, string fileName ) => Architectures
        .FirstOrDefault( architecture => FileName( identity, version, architecture ) == fileName );
}
