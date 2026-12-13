using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Import;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class WayscriberImportTests : IDisposable
{
    private readonly string _root = Path.Combine( Path.GetTempPath( ), "wayscriber-import-" + Guid.NewGuid( ) );

    private AppPaths Destination => AppPaths.ForProfile( Path.Combine( _root, "destination" ) );

    private string Source => Path.Combine( _root, "source" );

    public WayscriberImportTests( ) => Directory.CreateDirectory( Source );

    [Fact]
    public void CatalogueLabelFitsThePrefixAndWholeSourceCharacters( )
    {
        var stem = new string( 'a', 51 );
        File.WriteAllText( Path.Combine( Source, $"{stem}😀.wayscriber-session" ), Session( 8 ) );

        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], dryRun: false );

        Assert.Equal( 1, result.ImportedSessions );
        var catalogue = new SessionCatalogue( Destination.Catalogue );

        Assert.Equal( $"Wayscriber: {stem}", Assert.Single( catalogue.Load( ).Entries ).Entry.DisplayName );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void DryRunThenImportBacksUpConfigAndRepeatingImportWritesNothing( )
    {
        var configPath = Path.Combine( Source, "config.toml" );
        File.WriteAllText( configPath, "[drawing]\ndefault_thickness = 7.5\n[keybindings]\nselect_pen_tool=['F']\nundo=['Ctrl+Z']\n" );
        var sessionPath = Path.Combine( Source, "lesson.wayscriber-session" );
        File.WriteAllText( sessionPath, Session( 8 ) );
        var sourceBytes = Snapshot( Source );
        var store = new ConfigurationStore( Destination );
        Assert.True( store.Save( new AppConfig { Drawing = new( ) { DefaultThickness = 9 } } ).Success );
        var previous = File.ReadAllBytes( Destination.Config );
        var initial = Snapshot( Destination.StateDirectory );

        var dry = WayscriberImport.Run( Destination, configPath, [Source], dryRun: true );

        Assert.Equal( 1, dry.ImportedSessions );
        Assert.Equal( initial, Snapshot( Destination.StateDirectory ) );

        var result = WayscriberImport.Run( Destination, configPath, [Source], dryRun: false );

        Assert.True( result.ImportedSessions == 1, string.Join( "\n", result.Entries ) );
        Assert.Equal( 1, result.ImportedShapes );
        Assert.Equal( 7.5f, store.Load( ).Config.Drawing.DefaultThickness );
        Assert.Contains( Directory.GetFiles( Destination.StateDirectory, "*", SearchOption.AllDirectories ),
            path => path != Destination.Config && File.ReadAllBytes( path ).SequenceEqual( previous ) );
        var imported = Directory.GetFiles( Destination.SessionsDirectory, "*.wayscriber" );
        Assert.Single( imported );
        using ( var sessionStore = new SessionStore( imported[0] ) )
        {
            var loaded = sessionStore.Load( );
            Assert.True( loaded.Success );
            using var state = loaded.Value!;
            var board = Assert.Single( state.Session.Document.Boards, board => board.Name.Contains( "whiteboard", StringComparison.Ordinal ) );
            var page = Assert.Single( state.Session.Document.PagesOf( board.Id ) );
            var line = Assert.IsType<LineShape>( Assert.Single( page.Shapes ) );
            Assert.Equal( new Point2( 100, 30 ), line.End );
            Assert.Equal( new Rgba( 255, 0, 0 ), line.Style.Stroke );
            Assert.True( line.Locked );
        }

        var after = Snapshot( Destination.StateDirectory );
        var repeat = WayscriberImport.Run( Destination, configPath, [Source], dryRun: false );

        Assert.Equal( 0, repeat.ImportedSessions );
        Assert.Contains( repeat.Entries, entry => entry.Disposition == ImportDisposition.Existing );
        Assert.Equal( after, Snapshot( Destination.StateDirectory ) );
        Assert.Equal( sourceBytes, Snapshot( Source ) );
    }

    [Theory]
    [InlineData( 1, false )]
    [InlineData( 2, true )]
    [InlineData( 3, false )]
    [InlineData( 4, true )]
    [InlineData( 5, false )]
    [InlineData( 6, true )]
    [InlineData( 7, false )]
    [InlineData( 8, true )]
    [Trait( "Category", "MacKnownFailure" )]
    public void ImportsSupportedVersionsPlainOrGzipAndContinuesPastCorruptAndEmptyFiles( int version, bool gzip )
    {
        var path = Path.Combine( Source, "session-wayland-1-DP-1.json" );
        var bytes = Encoding.UTF8.GetBytes( Session( version ) );
        if ( gzip )
        {
            using var file = File.Create( path );
            using var compressed = new GZipStream( file, CompressionMode.Compress );
            compressed.Write( bytes );
        }
        else
        {
            File.WriteAllBytes( path, bytes );
        }

        File.WriteAllText( Path.Combine( Source, "broken.wayscriber-session" ), "broken" );
        File.WriteAllText( Path.Combine( Source, "empty.wayscriber-session" ), "" );
        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], dryRun: false );

        Assert.True( result.ImportedSessions == 1, string.Join( "\n", result.Entries ) );
        Assert.Equal( 1, result.ImportedShapes );
        Assert.Equal( 2, result.Entries.Count( entry => entry.Disposition == ImportDisposition.Invalid ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void InvalidConfigDoesNotReplaceDestinationAndSourceSymlinksAreRefused( )
    {
        var path = Path.Combine( Source, "config.toml" );
        File.WriteAllText( path, "[drawing\ndefault_thickness=2" );
        var valid = Path.Combine( _root, "valid-session.json" );
        File.Copy( ReleaseFixture( "v0.9.25.json" ), valid );
        var linked = Path.Combine( Source, "linked.wayscriber-session" );
        File.CreateSymbolicLink( linked, valid );
        var result = WayscriberImport.Run( Destination, path, [Source], dryRun: false );

        Assert.Contains( result.Entries, entry => entry.Source == path && entry.Disposition == ImportDisposition.Invalid );
        Assert.Contains( result.Entries, entry => entry.Source == linked && entry.Disposition == ImportDisposition.Invalid );
        Assert.Equal( File.ReadAllBytes( ReleaseFixture( "v0.9.25.json" ) ), File.ReadAllBytes( valid ) );
        Assert.False( File.Exists( Destination.Config ) );
        Assert.False( Directory.Exists( Destination.SessionsDirectory ) );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void DestinationSymlinksCannotWriteIntoSourceStorage( )
    {
        Directory.CreateDirectory( Destination.StateDirectory );
        Directory.CreateSymbolicLink( Destination.SessionsDirectory, Source );
        var before = Snapshot( Source );

        Assert.Throws<ArgumentException>( ( ) =>
            WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], false ) );

        Assert.Equal( before, Snapshot( Source ) );
    }

    /// <summary>
    /// Wayscriber 0.9 may keep its sessions in the folder this app saves to. The import adds new copies beside them, under names it never
    /// reads, leaves the 0.9 files as they are, and a second run finds its copies instead of writing again.
    /// </summary>
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ASourceFolderSharedWithTheDestinationImportsNewCopiesBesideItsSessions( )
    {
        var source = Destination.SessionsDirectory;
        Directory.CreateDirectory( source );
        var original = Path.Combine( source, "session-wayland.json" );
        File.WriteAllText( original, Session( 8 ) );

        var first = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [source], false );
        var copies = Directory.GetFiles( source, "Wayscriber-*.wayscriber" );
        var second = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [source], false );

        Assert.Equal( 1, first.ImportedSessions );
        Assert.Single( copies );
        Assert.Equal( Session( 8 ), File.ReadAllText( original ) );
        Assert.Equal( 0, second.ImportedSessions );
        Assert.Contains( second.Entries, entry => entry.Source == original && entry.Disposition == ImportDisposition.Existing );
        Assert.Equal( copies, Directory.GetFiles( source, "Wayscriber-*.wayscriber" ) );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void FutureSessionVersionsAreReportedAndNeverPublished( )
    {
        var source = Path.Combine( Source, "future.wayscriber-session" );
        File.WriteAllText( source, Session( 9 ) );
        var report = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], false );

        Assert.Equal( 0, report.ImportedSessions );
        Assert.Contains( report.Entries, entry => entry.Source == source && entry.Disposition == ImportDisposition.Invalid );
        Assert.False( Directory.Exists( Destination.SessionsDirectory ) );
    }

    [Theory]
    [InlineData( "v0.9.25.json", 1 )]
    [InlineData( "v0.9.25.json.gz", 4 )]
    [Trait( "Category", "MacKnownFailure" )]
    public void ImportsRealReleaseCompatibilityFixtures( string fixture, int expectedShapes )
    {
        File.Copy( ReleaseFixture( fixture ), Path.Combine( Source, "release.wayscriber-session" ) );
        var report = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], false );

        Assert.Equal( 1, report.ImportedSessions );
        Assert.Equal( expectedShapes, report.ImportedShapes );
        Assert.DoesNotContain( report.Entries, entry => entry.Disposition == ImportDisposition.Invalid );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void DiscoveryRespectsXdgCustomStorageAndCataloguedNamedSessions( )
    {
        var configHome = Path.Combine( _root, "config" );
        var dataHome = Path.Combine( _root, "data" );
        var configuration = WayscriberSources.ConfigFile( _root, configHome );
        Directory.CreateDirectory( Path.GetDirectoryName( configuration )! );
        File.WriteAllText( configuration, "[session]\nstorage='custom'\ncustom_directory='" + Source + "'" );
        var data = Path.Combine( dataHome, "wayscriber" );
        Directory.CreateDirectory( data );
        var named = Path.Combine( _root, "outside.wayscriber-session" );
        File.WriteAllText( named, Session( 8 ) );
        File.WriteAllText( Path.Combine( data, "sessions.json" ), "{\"version\":1,\"sessions\":[{\"path\":\"" + named + "\"}]}" );

        var roots = WayscriberSources.Discover( _root, configHome, dataHome );
        var report = WayscriberImport.Run( Destination, configuration, roots, false );

        Assert.Equal( Path.Combine( configHome, "wayscriber", "config.toml" ), configuration );
        Assert.Contains( Source, roots );
        Assert.Contains( data, roots );
        Assert.Equal( 1, report.ImportedSessions );
        Assert.Null( new ConfigurationStore( Destination ).Load( ).Config.Session.Path );
        Assert.Equal( Session( 8 ), File.ReadAllText( named ) );
    }

    private static string ReleaseFixture( string name, [CallerFilePath] string source = "" ) =>
        Path.Combine( Path.GetDirectoryName( source )!, "Fixtures", name );

    private static string Session( int version )
    {
        const string frame = """
                             {"shapes":[{"id":1,"locked":true,"created_at":1,"shape":{"Line":{
                             "x1":0,"y1":0,"x2":100,"y2":30,"color":{"r":1,"g":0,"b":0,"a":1},"thick":2}}}]}
                             """;
        if ( version < 5 )
        {
            return $$"""{"version":{{version}},"whiteboard":{{frame}}} """;
        }

        return $$"""{"version":{{version}},"boards":[{"id":"whiteboard","pages":[{{frame}}],"active_page":0}]}""";
    }

    private static string[] Snapshot( string directory ) => Directory.GetFiles( directory, "*", SearchOption.AllDirectories )
        .Order( StringComparer.Ordinal )
        .Select( path => Path.GetRelativePath( directory, path ) + ":" + Convert.ToHexString( File.ReadAllBytes( path ) ) )
        .ToArray( );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
