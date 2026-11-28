using System.Text.Json;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ReleaseManifestTests
{
    private static readonly ReleaseSource Source = new( PackagingFixtures.Commit, "v1.2.3", Development: false );

    [Fact]
    public void EachRecordedFileIsListedOnceWithItsSizeAndHashAndTheChecksumsCoverTheManifest( )
    {
        using var folder = new Workspace( );
        var identity = PackagingFixtures.Default;
        var archive = folder.Write( "wayscriber-v1.2.3-linux-x86_64.tar.gz", "archive" );
        var deb = folder.Write( "wayscriber_1.2.3-1_amd64.deb", "deb" );

        ReleaseManifest.Record( folder.Root, identity, PackagingFixtures.Version, Source, archive, "archive", "x86_64" );
        ReleaseManifest.Record( folder.Root, identity, PackagingFixtures.Version, Source, deb, "deb", "x86_64" );
        File.WriteAllText( deb, "rebuilt deb" );
        var manifest = ReleaseManifest.Record( folder.Root, identity, PackagingFixtures.Version, Source, deb, "deb", "x86_64" );

        var checksums = File.ReadAllText( Path.Combine( folder.Root, "checksums.txt" ) );
        string[] expected =
        [
            $"{ReleaseChecksums.Hash( Path.Combine( folder.Root, "manifest.json" ) )}  manifest.json",
            $"{ReleaseChecksums.Hash( archive )}  wayscriber-v1.2.3-linux-x86_64.tar.gz",
            $"{ReleaseChecksums.Hash( deb )}  wayscriber_1.2.3-1_amd64.deb"
        ];

        Assert.Equal( ["wayscriber-v1.2.3-linux-x86_64.tar.gz", "wayscriber_1.2.3-1_amd64.deb"], manifest.Files.Select( file => file.Name ) );
        Assert.Equal( 11, manifest.Find( "deb", "x86_64" ).Size );
        Assert.Equal( string.Join( '\n', expected ) + "\n", checksums );
    }

    [Fact]
    public void TheManifestNamesTheIdentityVersionSourceAndFiles( )
    {
        using var folder = new Workspace( );
        var archive = folder.Write( "wayscriber-v1.2.3-linux-x86_64.tar.gz", "archive" );
        ReleaseManifest.Record( folder.Root, PackagingFixtures.Default, PackagingFixtures.Version, Source, archive, "archive", "x86_64" );

        using var json = JsonDocument.Parse( File.ReadAllText( Path.Combine( folder.Root, "manifest.json" ) ) );
        var root = json.RootElement;
        var identity = root.GetProperty( "identity" );
        var source = root.GetProperty( "source" );
        var file = root
            .GetProperty( "files" )
            .EnumerateArray( )
            .Single( );

        Assert.Equal( 1, root.GetProperty( "schemaVersion" ).GetInt32( ) );
        Assert.Equal( "wayscriber", identity.GetProperty( "package" ).GetString( ) );
        Assert.Equal( "wayscriber-configurator", identity.GetProperty( "configuratorBinary" ).GetString( ) );
        Assert.Equal( "1.2.3", root.GetProperty( "version" ).GetString( ) );
        Assert.Equal( PackagingFixtures.Commit, source.GetProperty( "commit" ).GetString( ) );
        Assert.Equal( "v1.2.3", source.GetProperty( "tag" ).GetString( ) );
        Assert.False( source.GetProperty( "development" ).GetBoolean( ) );
        Assert.Equal( "archive", file.GetProperty( "kind" ).GetString( ) );
        Assert.Equal( "x86_64", file.GetProperty( "architecture" ).GetString( ) );
        Assert.Equal( 7, file.GetProperty( "size" ).GetInt64( ) );
        Assert.Equal( ReleaseChecksums.Hash( archive ), file.GetProperty( "sha256" ).GetString( ) );
    }

    [Fact]
    public void AnotherReleaseInTheFolderIsRefused( )
    {
        using var folder = new Workspace( );
        var archive = folder.Write( "wayscriber-v1.2.3-linux-x86_64.tar.gz", "archive" );
        ReleaseManifest.Record( folder.Root, PackagingFixtures.Default, PackagingFixtures.Version, Source, archive, "archive", "x86_64" );

        var development = Source with { Development = true };

        Assert.Throws<InvalidOperationException>( ( ) => ReleaseManifest.Record( folder.Root, PackagingFixtures.Default, PackagingFixtures.Version,
            development, archive, "archive", "x86_64" ) );

        Assert.Throws<InvalidOperationException>( ( ) => ReleaseManifest.Record( folder.Root, PackagingFixtures.Wayscriber, PackagingFixtures.Version,
            Source, archive, "archive", "x86_64" ) );
    }
}
