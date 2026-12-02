using SharpMarker.Config;
using SharpMarker.Services.Import;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class WayscriberImportTests
{
    /// <summary>The files Wayscriber 0.9 keeps in the folders this app's config and sessions now share with it.</summary>
    private static readonly string[] RustFiles =
    [
        "config/wayscriber/config.toml", "config/wayscriber/config.toml.lock", "data/wayscriber/session-wayland.json",
        "data/wayscriber/sessions.json", "data/wayscriber/runtime-ui.toml", "data/wayscriber/onboarding/state.toml",
        "data/wayscriber/logs/wayscriber.log"
    ];

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ImportIntoFoldersSharedWithWayscriberWritesOnlyThisAppsOwnFiles( )
    {
        var paths = new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );
        WriteRustFiles( );
        var before = RustSnapshot( );
        var config = WayscriberSources.ConfigFile( _root, Path.Combine( _root, "config" ) );
        var roots = WayscriberSources.Discover( _root, Path.Combine( _root, "config" ), Path.Combine( _root, "data" ) );

        var report = WayscriberImport.Run( paths, config, roots, dryRun: false );

        Assert.Equal( 1, report.ImportedSessions );
        Assert.Equal( 7.5f, new ConfigurationStore( paths ).Load( ).Config.Drawing.DefaultThickness );
        Assert.Single( Directory.GetFiles( paths.SessionsDirectory, "*.wayscriber" ) );
        Assert.Equal( Path.Combine( _root, "config", "wayscriber" ), Path.GetDirectoryName( paths.Config ) );
        Assert.Equal( Path.Combine( _root, "data", "wayscriber", "sessions" ), paths.SessionsDirectory );
        Assert.Equal( before, RustSnapshot( ) );
    }

    /// <summary>
    /// A state folder that is the data folder puts this app's recent-session list beside Wayscriber 0.9's own sessions.json, under a name of
    /// its own, so an import there writes only this app's files.
    /// </summary>
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void ImportIntoAStateFolderThatIsTheDataFolderLeavesWayscribersSessionsJsonAlone( )
    {
        var data = Path.Combine( _root, "data" );
        var paths = new AppPaths( data, Path.Combine( _root, "config" ), _root, data );
        WriteRustFiles( );
        var before = RustSnapshot( );
        var config = WayscriberSources.ConfigFile( _root, Path.Combine( _root, "config" ) );
        var roots = WayscriberSources.Discover( _root, Path.Combine( _root, "config" ), data );

        var report = WayscriberImport.Run( paths, config, roots, dryRun: false );

        Assert.Equal( Path.Combine( data, "wayscriber", "recent-sessions.json" ), paths.Catalogue );
        Assert.Equal( 1, report.ImportedSessions );
        Assert.Single( new SessionCatalogue( paths.Catalogue ).Load( ).Entries );
        Assert.Equal( before, RustSnapshot( ) );
    }

    /// <summary>
    /// Everyday use in a state folder that is the data folder loads and records the recent-session list without moving, replacing or
    /// rewriting Wayscriber 0.9's own sessions.json, which this app does not read as its own.
    /// </summary>
    [Fact]
    public void TheRecentListInAStateFolderThatIsTheDataFolderNeverMovesOrRewritesWayscribersSessionsJson( )
    {
        var data = Path.Combine( _root, "data" );
        var paths = new AppPaths( data, Path.Combine( _root, "config" ), _root, data );
        WriteRustFiles( );
        var before = RustSnapshot( );
        var catalogue = new SessionCatalogue( paths.Catalogue );
        var named = Path.Combine( paths.SessionsDirectory, "Lesson.wayscriber" );

        var loaded = catalogue.Load( );
        var recorded = catalogue.Record( new CatalogueEntry( Guid.NewGuid( ), "Lesson", named, DateTimeOffset.UnixEpoch, null, null ) );

        Assert.True( loaded.Success );
        Assert.False( loaded.RecoveredFromDamage );
        Assert.Empty( loaded.Entries );
        Assert.True( recorded.Success );
        Assert.Equal( named, Assert.Single( catalogue.Load( ).Entries ).Entry.Path );
        Assert.Equal( before, RustSnapshot( ) );
        Assert.Equal( [Path.Combine( data, "wayscriber", "sessions.json" )], Directory.GetFiles( Path.Combine( data, "wayscriber" ), "sessions.json*" ) );
    }

    /// <summary>
    /// A 0.9 custom session folder written with a trailing slash that is this app's sessions folder imports into it, as new copies beside its
    /// sessions, the same as one written without the slash.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public void ACustomSessionFolderWithATrailingSlashSharedWithTheDestinationImportsNewCopies( )
    {
        var paths = new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );
        var config = WayscriberSources.ConfigFile( _root, Path.Combine( _root, "config" ) );
        Directory.CreateDirectory( Path.GetDirectoryName( config )! );
        File.WriteAllText( config, $"[session]\nstorage = \"custom\"\ncustom_directory = \"{paths.SessionsDirectory}/\"\n" );
        Directory.CreateDirectory( paths.SessionsDirectory );
        var original = Path.Combine( paths.SessionsDirectory, "session-wayland.json" );
        File.WriteAllText( original, Session( 8 ) );
        var roots = WayscriberSources.Discover( _root, Path.Combine( _root, "config" ), Path.Combine( _root, "data" ) );

        var report = WayscriberImport.Run( paths, config, roots, dryRun: false );

        Assert.Contains( paths.SessionsDirectory, roots );
        Assert.True( report.ImportedSessions == 1, string.Join( "\n", report.Entries ) );
        Assert.Single( Directory.GetFiles( paths.SessionsDirectory, "Wayscriber-*.wayscriber" ) );
        Assert.Equal( Session( 8 ), File.ReadAllText( original ) );
    }

    private void WriteRustFiles( )
    {
        foreach ( var file in RustFiles )
        {
            var path = Path.Combine( _root, file );
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, "rust " + file );
        }

        File.WriteAllText( Path.Combine( _root, "config/wayscriber/config.toml" ), "[drawing]\ndefault_thickness = 7.5\n" );
        File.WriteAllText( Path.Combine( _root, "data/wayscriber/session-wayland.json" ), Session( 8 ) );
        File.WriteAllText( Path.Combine( _root, "data/wayscriber/sessions.json" ), "{\"version\":1,\"sessions\":[]}" );
    }

    private string[] RustSnapshot( ) => RustFiles
        .Select( file => file + ":" + Convert.ToHexString( File.ReadAllBytes( Path.Combine( _root, file ) ) ) )
        .ToArray( );
}
