using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Tooling;

/// <summary>One published file in <c>manifest.json</c>: its name, what it is, its architecture, size and SHA-256.</summary>
public sealed record ReleaseFile( string Name, string Kind, string Architecture, long Size, string Sha256 );

/// <summary>Where a release came from: the commit, its release tag if any, and whether it is a marked development build.</summary>
public sealed record ReleaseSource( string Commit, string? Tag, bool Development );

/// <summary>
/// The release's <c>manifest.json</c>: the identity, version and source revision, and every published file with its size and SHA-256.
/// <c>checksums.txt</c> is written from it, plus the manifest itself, so <c>sha256sum --check</c> covers every published file.
/// </summary>
public sealed record ReleaseManifest( int SchemaVersion, PackageIdentity Identity, string Version, ReleaseSource Source, IReadOnlyList<ReleaseFile> Files )
{
    public const int CurrentSchema = 1;

    public const string ArchiveKind = "archive";

    public const string DebianKind = "deb";

    public const string RpmKind = "rpm";

    private static readonly JsonSerializerOptions Json = new( )
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        IndentSize = 2,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public static ReleaseManifest Load( string path )
    {
        var manifest = JsonSerializer.Deserialize<ReleaseManifest>( File.ReadAllText( path ), Json );
        if ( manifest is null )
        {
            throw new InvalidDataException( "The release manifest is empty: " + path );
        }

        return manifest;
    }

    /// <summary>
    /// Adds <paramref name="file"/> to the manifest in <paramref name="folder"/>, replacing an entry of the same name, and rewrites
    /// <c>checksums.txt</c>. A manifest of another identity, version or source revision is refused rather than mixed with this one.
    /// </summary>
    public static ReleaseManifest Record( string folder, PackageIdentity identity, string version, ReleaseSource source, string file, string kind,
        string architecture )
    {
        var existing = RequireFor( folder, identity, version, source );
        var entry = new ReleaseFile( Path.GetFileName( file ), kind, architecture, new FileInfo( file ).Length, ReleaseChecksums.Hash( file ) );
        var files = (existing?.Files ?? [])
            .Where( listed => listed.Name != entry.Name )
            .Append( entry )
            .OrderBy( listed => listed.Name, StringComparer.Ordinal )
            .ToArray( );

        var manifest = new ReleaseManifest( CurrentSchema, identity, version, source, files );
        manifest.Write( folder );

        return manifest;
    }

    /// <summary>
    /// The manifest already in <paramref name="folder"/>, or null when there is none. A manifest of another identity, version or source
    /// revision is refused, so a release never mixes files of two builds.
    /// </summary>
    public static ReleaseManifest? RequireFor( string folder, PackageIdentity identity, string version, ReleaseSource source )
    {
        var path = Path.Combine( folder, ReleaseArchive.ManifestFile );
        var existing = File.Exists( path ) ? Load( path ) : null;
        if ( existing is not null && !existing.Describes( identity, version, source ) )
        {
            throw new InvalidOperationException( $"{path} describes another release ({existing.Identity.Package} {existing.Version} from " +
                                                 $"{existing.Source.Commit}); use a new output folder." );
        }

        return existing;
    }

    /// <summary>The <c>sha256sum</c> lines of the published files and of <c>manifest.json</c>, sorted by name.</summary>
    public static string ChecksumLines( string folder, IEnumerable<string> names ) => string.Concat( names
        .Order( StringComparer.Ordinal )
        .Select( name => $"{ReleaseChecksums.Hash( Path.Combine( folder, name ) )}  {name}\n" ) );

    /// <summary>The source of a manifest built from <paramref name="revision"/>.</summary>
    public static ReleaseSource SourceOf( SourceRevision revision ) => new( revision.Commit, revision.Tag, revision.Development );

    public bool IsFor( PackageIdentity identity, string version ) => Identity == identity && Version == version;

    public bool Describes( PackageIdentity identity, string version, ReleaseSource source ) => IsFor( identity, version ) && Source == source;

    public ReleaseFile Find( string kind, string architecture ) => Files.Single( file => file.Kind == kind && file.Architecture == architecture );

    private void Write( string folder )
    {
        var manifest = Path.Combine( folder, ReleaseArchive.ManifestFile );
        File.WriteAllText( manifest, JsonSerializer.Serialize( this, Json ) + "\n", new UTF8Encoding( false ) );

        var names = Files
            .Select( file => file.Name )
            .Append( ReleaseArchive.ManifestFile );

        File.WriteAllText( Path.Combine( folder, ReleaseArchive.ChecksumsFile ), ChecksumLines( folder, names ), new UTF8Encoding( false ) );
    }
}
