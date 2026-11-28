namespace SharpMarker.Tooling;

/// <summary>One folder, file or link a package installs, as an absolute path such as <c>/usr/bin/wayscriber</c>.</summary>
public sealed record InstalledEntry( string Path, bool Folder );

/// <summary>
/// The <c>/usr</c> tree of a checked release archive, unpacked for a deb or rpm build, with the ELF needs of its files. The packages are
/// built from the archive, never from a second publish, so every channel ships the same bytes.
/// </summary>
public sealed record PackageInput( PackageIdentity Identity, string Version, string Architecture, string Usr, IReadOnlyDictionary<string, ElfNeeds> Elf )
{
    private const string UsrFolder = "usr";

    private const string ArchiveFolder = "archive";

    private const string RootFolder = "root";

    private const int KibiByte = 1024;

    /// <summary>
    /// Checks <paramref name="archive"/> against its listed checksum and the packaging contract, then unpacks its <c>/usr</c> tree into
    /// <paramref name="work"/>/<c>root/usr</c> and reads the ELF needs of every file in it.
    /// </summary>
    public static async Task<PackageInput> Open( PackageIdentity identity, string version, string archive, ReleaseChecksums checksums, string work )
    {
        var name = Path.GetFileName( archive );
        var architecture = ReleaseArchive.ArchitectureOf( identity, version, name );
        if ( architecture is null )
        {
            throw new ArgumentException( $"{name} is not a {identity.Package} {version} release archive name." );
        }

        RequireListed( archive, checksums );
        ReleaseArchiveLayout.Require( archive, identity, version, architecture );

        var unpacked = Path.Combine( work, ArchiveFolder );
        var usr = Path.Combine( work, RootFolder, UsrFolder );
        ReleaseTarball.Extract( archive, unpacked );

        var top = Path.Combine( unpacked, ReleaseArchive.TopDirectory( identity, version, architecture ) );
        Directory.CreateDirectory( usr );
        foreach ( var folder in ArchivePaths.UsrTree )
        {
            Directory.Move( Path.Combine( top, folder ), Path.Combine( usr, folder ) );
        }

        var elf = await ElfNeeds
            .Scan( usr )
            .ConfigureAwait( false );

        return new PackageInput( identity, version, architecture, usr, elf );
    }

    /// <summary>The folder that holds <c>usr</c>, which a package installs at <c>/</c>.</summary>
    public string Root => Path.GetDirectoryName( Usr )!;

    /// <summary>The installed size in KiB, as Debian's <c>Installed-Size</c> counts it.</summary>
    public long InstalledKiB => (FileBytes( ) + KibiByte - 1) / KibiByte;

    /// <summary>Every folder, file and link of the tree as an installed path such as <c>/usr/bin/wayscriber</c>, parents first.</summary>
    public IReadOnlyList<InstalledEntry> Entries( ) => Directory
        .EnumerateFileSystemEntries( Usr, "*", SearchOption.AllDirectories )
        .Prepend( Usr )
        .Select( path => new InstalledEntry( "/" + Path.GetRelativePath( Root, path ), IsFolder( path ) ) )
        .OrderBy( entry => entry.Path, StringComparer.Ordinal )
        .ToArray( );

    private static bool IsFolder( string path ) => Directory.Exists( path ) && new FileInfo( path ).LinkTarget is null;

    private long FileBytes( ) => Directory
        .EnumerateFiles( Usr, "*", SearchOption.AllDirectories )
        .Where( file => new FileInfo( file ).LinkTarget is null )
        .Sum( file => new FileInfo( file ).Length );

    private static void RequireListed( string archive, ReleaseChecksums checksums )
    {
        var listed = checksums.Require( Path.GetFileName( archive ) );
        var actual = ReleaseChecksums.Hash( archive );
        if ( listed != actual )
        {
            throw new InvalidDataException( $"{archive} hashes to {actual}, but {ReleaseArchive.ChecksumsFile} lists {listed}." );
        }
    }

}
