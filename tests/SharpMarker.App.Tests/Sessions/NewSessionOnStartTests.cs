using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>
/// With "Restore on start" off, each launch begins a session of its own. The drawing saved before is neither loaded nor changed and stays in
/// the recent list, and a launch in which nothing is drawn leaves nothing behind.
/// </summary>
public sealed class NewSessionOnStartTests : IDisposable
{
    private const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-new-session-" );

    private readonly AppPaths _paths;

    public NewSessionOnStartTests( )
    {
        _paths = AppPaths.ForProfile( _root.FullName );
        using var store = new SessionStore( _paths.DefaultSession );
        Assert.True( store.Save( Session.Create( "Yesterday" ), 0 ).Success );
    }

    [Fact]
    public void EveryLaunchThatIsDrawnInKeepsASessionOfItsOwn( )
    {
        var before = Snapshot( );

        Run( draw: true );
        Run( draw: true );

        Assert.Equal( before, Snapshot( ) );
        Assert.Empty( _root.GetFiles( "*(conflict*", SearchOption.AllDirectories ) );
        var sessions = SavedSessions( );
        Assert.Equal( 2, sessions.Length );
        Assert.All( sessions, path => Assert.Matches( @"^default \d{4}-\d\d-\d\d \d{6}( \d)?$", Path.GetFileNameWithoutExtension( path ) ) );
        Assert.Equal( [_paths.DefaultSession, .. sessions], Listed( ) );
        foreach ( var path in sessions )
        {
            using var store = new SessionStore( path );
            using var saved = store.Load( ).Value;
            Assert.NotNull( saved );
            Assert.Single( saved.Session.Document.Scenes.SelectMany( page => page.Shapes ) );
            Assert.Equal( Path.GetFileNameWithoutExtension( path ), saved.Session.Info.Name );
        }
    }

    [Fact]
    public void ALaunchInWhichNothingIsDrawnLeavesNoFileAndNoEntry( )
    {
        var before = Snapshot( );

        Run( draw: false );

        Assert.Equal( before, Snapshot( ) );
        Assert.False( Directory.Exists( _paths.SessionsDirectory ) );
        Assert.Equal( [_paths.DefaultSession], Listed( ) );
    }

    [Fact]
    public void TheFirstSavePutsTheNewSessionInThePanel( )
    {
        using var app = Launch( "--daemon" );
        var controller = Field<InteractionController>( app, "_controller" );
        var persistence = Field<SessionPersistence>( app, "_persistence" );
        Assert.True( persistence.StartsNew );
        Draw( controller );

        app.Sessions.Observe( );
        app.Sessions.Finish( TimeSpan.FromSeconds( 20 ), ( _, _ ) => Task.CompletedTask );

        Assert.False( persistence.StartsNew );
        Assert.Contains( RecentSessions( app ), item => item.Token == persistence.ActivePath );
    }

    [Fact]
    public void ASessionNamedAtLaunchThatDoesNotExistIsCreatedUnderThatName( )
    {
        var named = Path.Combine( _root.FullName, "Lecture.wayscriber" );

        using var app = Launch( "--daemon", "--session", named );

        Assert.Equal( named, Field<SessionPersistence>( app, "_persistence" ).ActivePath );
    }

    [Fact]
    public void ALongNameLeavesRoomForTheDate( )
    {
        var path = SessionNames.FreePath( _root.FullName, new string( 'a', 100 ), " 2026-12-22 101500" );

        Assert.True( SessionNames.IsValid( Path.GetFileNameWithoutExtension( path ) ) );
        Assert.EndsWith( " 2026-12-22 101500.wayscriber", path );
    }

    [Theory]
    [InlineData( SessionFileAction.Open )]
    [InlineData( SessionFileAction.Home )]
    [InlineData( SessionFileAction.New )]
    [InlineData( SessionFileAction.SaveAs )]
    [InlineData( SessionFileAction.Rename )]
    public void LeavingAnUnusedSessionSavesNothingForIt( SessionFileAction action )
    {
        var unused = Path.Combine( _paths.SessionsDirectory, "default 2026-12-22 101500.wayscriber" );
        using var state = new StoredSession( Session.Create( "Unused" ), 0, "default 2026-12-22 101500.assets", DateTimeOffset.UnixEpoch );
        var target = action == SessionFileAction.Open ? _paths.DefaultSession : "Next";
        Directory.CreateDirectory( _paths.SessionsDirectory );
        var home = new SessionHome( _paths.DefaultSession, Named: false, Catalogued: true );
        var input = SessionFileWorkTests.Input( _root, action, unused, state, Session.Create( "Next" ), home ) with
        {
            StartsNew = true,
            Unused = true
        };

        using var delivery = SessionFileWork.Run( input with { Request = input.Request with { Target = target } }, TestContext.Current.CancellationToken );

        Assert.True( delivery.Result.Success, delivery.Result.ToString( ) );
        Assert.NotEqual( unused, delivery.Result.Active?.Path );
        Assert.Empty( _root.GetFiles( "default 2026*", SearchOption.AllDirectories ) );
        Assert.DoesNotContain( delivery.Recent, item => item.Token == unused );
    }

    [Theory]
    [InlineData( SessionFileAction.Home )]
    [InlineData( SessionFileAction.New )]
    public void LeavingANewSessionWithADrawingSavesAndListsIt( SessionFileAction action )
    {
        var active = Path.Combine( _paths.SessionsDirectory, "default 2026-12-22 101500.wayscriber" );
        using var state = new StoredSession( Session.Create( "Drawn" ), 0, "default 2026-12-22 101500.assets", DateTimeOffset.UnixEpoch );
        var home = new SessionHome( _paths.DefaultSession, Named: false, Catalogued: true );
        var input = SessionFileWorkTests.Input( _root, action, active, state, Session.Create( "Next" ), home ) with
        {
            StartsNew = true,
            SessionsDirectory = _paths.SessionsDirectory
        };

        using var delivery = SessionFileWork.Run( input with { Request = input.Request with { Target = "Next" } }, TestContext.Current.CancellationToken );

        Assert.True( delivery.Result.Success, delivery.Result.ToString( ) );
        Assert.True( File.Exists( active ) );
        Assert.Contains( delivery.Recent, item => item.Token == active );
    }

    public void Dispose( ) => _root.Delete( true );

    private void Run( bool draw )
    {
        using var app = Launch( "--daemon" );
        Assert.True( app.Sessions.Recoveries.Work.Wait( TimeSpan.FromSeconds( 20 ), TestContext.Current.CancellationToken ) );
        var controller = Field<InteractionController>( app, "_controller" );
        Assert.Empty( controller.State.Scene.Shapes );
        if ( draw )
        {
            Draw( controller );
        }

        app.Sessions.Observe( );
        app.Sessions.Finish( TimeSpan.FromSeconds( 20 ), ( _, _ ) => Task.CompletedTask );
    }

    private ActiveApplication Launch( params string[] arguments )
    {
        var store = new ConfigurationStore( _paths );
        var config = new AppConfig { Daemon = new( ) { Tray = false }, Session = new( ) { Save = true, RestoreOnStart = false } };
        Assert.True( store.Save( config ).Success );

        return TestApplication.Create( LaunchOptions.Parse( arguments ), _paths, store, store.Load( ) );
    }

    private static void Draw( InteractionController controller )
    {
        controller.Handle( new PointerButton( 0, new( 600, 500 ), MouseButton.Left, true, Modifiers.None ) );
        controller.Handle( new PointerMoved( 1, new( 700, 530 ), PointerButtons.Left, Modifiers.None ) );
        controller.Handle( new PointerButton( 2, new( 700, 530 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( controller.State.Scene.Shapes );
    }

    private static System.Collections.Immutable.ImmutableArray<RecentSessionItem> RecentSessions( ActiveApplication app ) =>
        ( System.Collections.Immutable.ImmutableArray<RecentSessionItem> ) typeof( SessionCoordinator ).GetField( "_recentSessions", Hidden )!
            .GetValue( app.Sessions )!;

    private static T Field<T>( ActiveApplication app, string name ) => ( T ) typeof( ActiveApplication ).GetField( name, Hidden )!.GetValue( app )!;

    /// <summary>The old drawing's file as it is on disk.</summary>
    private string Snapshot( ) => Convert.ToHexString( File.ReadAllBytes( _paths.DefaultSession ) );

    private string[] SavedSessions( ) =>
        [.. new DirectoryInfo( _paths.SessionsDirectory ).GetFiles( "*.wayscriber" ).Select( file => file.FullName ).Order( StringComparer.Ordinal )];

    private string[] Listed( ) =>
        [.. new SessionCatalogue( _paths.Catalogue ).Load( ).Entries.Select( item => item.Entry.Path ).Order( StringComparer.Ordinal )];
}
