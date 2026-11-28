using System.Runtime.Versioning;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task ASessionSymlinkCannotClearItsTarget( )
    {
        var target = Path.Combine( Profile( "HOME" ), "outside.wayscriber" );
        SaveSession( target, SavedDrawing( ) );
        var link = Path.Combine( Profile( "HOME" ), "link.wayscriber" );
        File.CreateSymbolicLink( link, target );
        var before = File.ReadAllBytes( target );

        var result = await Run( "--clear-session", "--session", link );

        Assert.Equal( 1, result.ExitCode );
        Assert.Equal( before, File.ReadAllBytes( target ) );
        Assert.NotNull( new FileInfo( link ).LinkTarget );
    }

    [Fact]
    public async Task ClearToolsResetsSavedDefaultsAndPreservesDrawingHistoryAndThePreviousToolBackup( )
    {
        var original = SavedDrawing( );
        SaveSession( _paths.DefaultSession, original );
        WriteConfig( _paths.Config, """
            {"schemaVersion":1,"drawing":{"defaultThickness":17,"fontSize":37,
             "arrowHeadLength":47,"arrowHeadAngle":39,"arrowStyle":"Pointy","arrowHeads":"Start"}}
            """ );

        var result = await Run( "--clear-tool-state" );

        Assert.Equal( 0, result.ExitCode );
        using var store = new SessionStore( _paths.DefaultSession );
        using var saved = store.Load( ).Value;

        Assert.NotNull( saved );
        Assert.Equal( 17, saved.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( 37, saved.Session.Tools.Text.Size );
        Assert.Equal( new ArrowDefaults( ArrowStyle.Pointy, ArrowHeads.Start, HeadLength: 47, HeadAngle: 39 ), saved.Session.Tools.Arrow );
        Assert.Single( saved.Session.Document.Active.Shapes );
        Assert.Single( saved.Session.Histories[saved.Session.Document.ActiveScene].Undo );
        Assert.Empty( saved.Session.RecentColors );
        using var previous = SessionCodec.Decode( File.ReadAllBytes( _paths.DefaultSession + ".bak" ) ).Value;

        Assert.NotNull( previous );
        Assert.Equal( original.Tools.StyleFor( Tool.Pen )
            .Width, previous.Session.Tools.StyleFor( Tool.Pen )
            .Width );
    }

    [Fact]
    public async Task RenameChangesOnlyTheCatalogueDisplayName( )
    {
        SaveSession( _paths.DefaultSession, SavedDrawing( ) );
        var catalogue = new SessionCatalogue( _paths.Catalogue );
        using var store = new SessionStore( _paths.DefaultSession );
        using var saved = store.Load( ).Value!;

        Assert.True( catalogue.Record( new( saved.Session.Info.Id, "Default", store.Path, saved.Session.Info.CreatedUtc, null, null ) )
            .Success );

        var before = File.ReadAllBytes( store.Path );

        var result = await Run( "--rename-session=Meeting notes", "--session-file", store.Path );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "Meeting notes", Assert.Single( catalogue.Load( )
                .Entries )
            .Entry.DisplayName );

        Assert.Equal( before, File.ReadAllBytes( store.Path ) );
        var reopened = new SessionOperations( catalogue: catalogue ).Open( store.Path );
        using var reopenedState = reopened.Active?.Value;
        Assert.True( reopened.Success );
        Assert.Equal( "Meeting notes", Assert.Single( catalogue.Load( )
                .Entries )
            .Entry.DisplayName );

        var resaved = new SessionOperations( catalogue: catalogue ).SaveOrConflict( store, reopenedState! );
        using var resavedState = resaved.Active?.Value;
        Assert.True( resaved.Success );
        Assert.Equal( "Meeting notes", Assert.Single( catalogue.Load( )
                .Entries )
            .Entry.DisplayName );
    }

    [Theory]
    [InlineData( "--resume-session" )]
    [InlineData( "--no-resume-session" )]
    [InlineData( "--exit-after-capture" )]
    [InlineData( "--no-exit-after-capture" )]
    [InlineData( "--freeze" )]
    public async Task LaunchOverridesRefuseARunningDaemonRatherThanSilentlyShowingItsExistingSession( string flag )
    {
        using var daemon = DaemonInstance.TryAcquire( _paths.StateDirectory, daemon: true );
        Assert.NotNull( daemon );
        var requests = new System.Collections.Concurrent.ConcurrentQueue<DaemonControl>( );
        daemon.RegisterControls( requests.Enqueue );

        var result = await Run( "--active", flag );

        Assert.Equal( 75, result.ExitCode );
        Assert.Contains( "Launch overrides cannot change a running instance", result.Error );
        Assert.Empty( requests );
    }

    private static Session SavedDrawing( ) => Scenario
        .Start( )
        .Press( 600, 500 )
        .Move( 700, 530 )
        .Release( ).Session;

    [Fact]
    public async Task NoResumeStartsAndStopsAPrivateHiddenDaemonWithoutReadingOrReplacingItsCorruptSession( )
    {
        WriteConfig( _paths.Config, """{"schemaVersion":1,"overlay":{"preferredOutput":"TEST"}}""" );
        WriteConfig( _paths.DefaultSession, "preserve this corrupt session" );
        var running = Run( "--daemon", "--no-resume-session" );
        var stopped = false;
        while ( !running.IsCompleted )
        {
            await Task.Delay( 25, TestContext.Current.CancellationToken );
            if ( DaemonInstance.RequestControl( _paths.StateDirectory, DaemonControl.Stop ) )
            {
                stopped = true;

                break;
            }
        }

        var result = await running;
        Assert.True( stopped, result.Error );
        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "preserve this corrupt session", File.ReadAllText( _paths.DefaultSession ) );
        Assert.False( File.Exists( _paths.DefaultSession + ".bak" ) );
    }

    [Fact]
    public async Task ResumeForcesRestoreEvenWhenTheConfigurationDisablesIt( )
    {
        WriteConfig( _paths.Config, """{"schemaVersion":1,"overlay":{"preferredOutput":"TEST"},"session":{"save":false,"restoreOnStart":false}}""" );
        WriteConfig( _paths.DefaultSession, "preserve this corrupt session" );

        var result = await Run( "--daemon", "--resume-session" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "Cannot restore session", result.Error );
        Assert.Equal( "preserve this corrupt session", File.ReadAllText( _paths.DefaultSession ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task NoResumeDoesNotRequireAMissingOrInaccessibleSessionTarget( bool inaccessible )
    {
        var parent = Path.Combine( _root.Folder, "unused-session" );
        if ( inaccessible )
        {
            Directory.CreateDirectory( parent );
            File.SetUnixFileMode( parent, UnixFileMode.None );
        }

        var path = Path.Combine( parent, "session.wayscriber" );
        WriteConfig( _paths.Config,
            "{\"schemaVersion\":1,\"overlay\":{\"preferredOutput\":\"TEST\"},\"session\":{\"path\":" +
            System.Text.Json.JsonSerializer.Serialize( path ) +
            "}}" );

        try
        {
            var running = Run( "--daemon", "--no-resume-session" );
            var stopped = false;
            while ( !running.IsCompleted )
            {
                await Task.Delay( 25, TestContext.Current.CancellationToken );
                if ( DaemonInstance.RequestControl( _paths.StateDirectory, DaemonControl.Stop ) )
                {
                    stopped = true;

                    break;
                }
            }

            var result = await running;
            Assert.True( stopped, result.Error );
            Assert.Equal( 0, result.ExitCode );
        }
        finally
        {
            if ( inaccessible )
            {
                File.SetUnixFileMode( parent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            }
        }

        Assert.False( File.Exists( path ) );
        Assert.False( File.Exists( path + ".active.lock" ) );
    }

    private static void SaveSession( string path, Session session, IReadOnlyDictionary<AssetId, byte[]>? assets = null )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        using var store = new SessionStore( path );
        var result = store.Save( session, 0, assets );
        using var saved = result.Value;
        Assert.True( result.Success, result.Error?.ToString( ) );
    }
}
