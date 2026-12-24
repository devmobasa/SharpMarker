namespace SharpMarker.Tooling;

/// <summary>
/// SHA256SUMS: one sha256sum line for every file of a release, Linux, Windows and macOS alike, written once every platform's files are
/// in one folder. The folder must hold exactly one release's files first: those its Linux <c>checksums.txt</c> lists, which include the
/// x86_64 archive, with <c>checksums.txt</c> and <c>manifest.json</c>; the Windows setup installer and archive; one macOS archive,
/// notarized or unsigned; and each Windows and macOS download's SHA-256 file. A missing, unknown or changed file is refused.
/// </summary>
public static class ReleaseSums
{
    public const string FileName = "SHA256SUMS";

    /// <summary>Writes <c>SHA256SUMS</c> into <paramref name="folder"/> after checking it holds this release's files, and returns its path.</summary>
    public static string Write( string folder, PackageIdentity identity, string version )
    {
        var problems = Problems( folder, identity, version );
        if ( problems.Count > 0 )
        {
            throw new InvalidDataException( $"The release folder does not hold {identity.Package} {version}'s files:\n" + string.Join( '\n', problems ) );
        }

        var lines = Files( folder )
            .Select( name => ReleaseAssets.ChecksumLine( ReleaseChecksums.Hash( Path.Combine( folder, name ) ), name ) );
        var path = Path.Combine( folder, FileName );
        File.WriteAllText( path, string.Concat( lines ) );

        return path;
    }

    /// <summary>What keeps the folder from being exactly one release's files, or nothing.</summary>
    public static IReadOnlyList<string> Problems( string folder, PackageIdentity identity, string version )
    {
        var problems = Directory
            .EnumerateDirectories( folder )
            .Select( directory => $"{Path.GetFileName( directory )} is a folder; a release publishes files only" )
            .ToList( );

        var present = Files( folder ).ToHashSet( StringComparer.Ordinal );
        var listing = Path.Combine( folder, ReleaseArchive.ChecksumsFile );
        var checksums = File.Exists( listing ) ? ReleaseChecksums.Load( listing ) : null;
        string[] mac = [ReleaseAssets.MacArchive( version, notarized: true ), ReleaseAssets.MacArchive( version, notarized: false )];
        var macArchives = mac
            .Where( present.Contains )
            .ToArray( );

        if ( macArchives.Length != 1 )
        {
            problems.Add( $"A release has one macOS archive, {mac[0]} or {mac[1]}; this folder has {macArchives.Length}" );
        }

        string[] archives = [ReleaseAssets.WindowsInstaller( identity, version ), ReleaseAssets.WindowsArchive( identity, version ), .. macArchives];
        var expected = Expected( checksums, archives );
        if ( checksums is not null )
        {
            problems.AddRange( LinuxProblems( folder, checksums, ReleaseArchive.FileName( identity, version, ReleaseArchive.X8664 ), present ) );
        }

        problems.AddRange( archives
            .Where( archive => present.Contains( archive ) && present.Contains( archive + ReleaseAssets.ChecksumSuffix ) )
            .Where( archive => !HoldsChecksum( folder, archive ) )
            .Select( archive => $"{archive}{ReleaseAssets.ChecksumSuffix} does not hold {archive}'s checksum" ) );

        problems.AddRange( present
            .Where( name => !expected.Contains( name ) )
            .Order( StringComparer.Ordinal )
            .Select( name => $"{name} is not one of {identity.Package} {version}'s files" ) );

        problems.AddRange( expected
            .Where( name => !present.Contains( name ) )
            .Order( StringComparer.Ordinal )
            .Select( name => $"{name} is missing" ) );

        return problems;
    }

    /// <summary>Every file the release must hold: the Linux listing and what it lists, and each archive with its SHA-256 file.</summary>
    private static HashSet<string> Expected( ReleaseChecksums? checksums, IEnumerable<string> archives )
    {
        var expected = new HashSet<string>( StringComparer.Ordinal ) { ReleaseArchive.ChecksumsFile, ReleaseArchive.ManifestFile };
        expected.UnionWith( checksums?.Names ?? [] );
        foreach ( var archive in archives )
        {
            expected.Add( archive );
            expected.Add( archive + ReleaseAssets.ChecksumSuffix );
        }

        return expected;
    }

    /// <summary>The Linux files: the listing names the x86_64 archive, and every listed file that is present matches its checksum.</summary>
    private static IEnumerable<string> LinuxProblems( string folder, ReleaseChecksums checksums, string archive, HashSet<string> present )
    {
        if ( checksums.Find( archive ) is null )
        {
            yield return $"{ReleaseArchive.ChecksumsFile} does not list {archive}";
        }

        foreach ( var name in checksums.Names.Where( present.Contains ) )
        {
            if ( ReleaseChecksums.Hash( Path.Combine( folder, name ) ) != checksums.Require( name ) )
            {
                yield return $"{name} differs from the checksum {ReleaseArchive.ChecksumsFile} lists";
            }
        }
    }

    private static bool HoldsChecksum( string folder, string archive ) =>
        File.ReadAllText( Path.Combine( folder, archive + ReleaseAssets.ChecksumSuffix ) ) ==
        ReleaseAssets.ChecksumLine( ReleaseChecksums.Hash( Path.Combine( folder, archive ) ), archive );

    /// <summary>The names of the folder's files in name order, SHA256SUMS itself excepted.</summary>
    private static IEnumerable<string> Files( string folder ) => Directory
        .EnumerateFiles( folder )
        .Select( path => Path.GetFileName( path ) )
        .Where( name => name != FileName )
        .Order( StringComparer.Ordinal );
}
