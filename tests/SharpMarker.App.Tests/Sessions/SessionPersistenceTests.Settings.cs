using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>Wayscriber's session file settings as the owner's persistence applies them: autosave timing, then what each save writes.</summary>
public sealed partial class SessionPersistenceTests
{
    [Fact]
    public void TheIdleWaitAndTheRetryWaitFollowTheSettingsInForce( )
    {
        using var directory = new TestDirectory( );
        var time = new ManualTimeProvider( timestamp: 0, frequency: 1, utcNow: ClockOrigin );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, time, result => queue.Post( result ) );
        owner.Settings = new( ) { AutosaveSeconds = 60, AutosaveIdleMs = 2000, AutosaveFailureBackoffMs = 8000 };
        var session = Session.Create( );
        owner.Start( session );
        session = session with { Info = session.Info with { Name = "Edited" } };
        owner.Observe( session );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.False( owner.Due( false ) );
        Assert.Equal( TimeSpan.FromSeconds( 1 ), owner.NextDelay( false ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.True( owner.Due( false ) );

        Directory.CreateDirectory( directory.Path );
        owner.Save( session );
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.NotNull( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
            }
        } );

        time.Advance( TimeSpan.FromSeconds( 7 ) );
        Assert.False( owner.Due( false ) );
        Assert.Equal( TimeSpan.FromSeconds( 1 ), owner.NextDelay( false ) );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        Assert.True( owner.Due( false ) );
        owner.Settings = owner.Settings with { AutosaveSeconds = 0 };
        Assert.Null( owner.NextDelay( false ) );
    }

    [Fact]
    public void ASaveWritesWhatTheSettingsInForceAsk( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) );
        owner.Settings = new( ) { PersistHistory = false, Compress = SessionCompression.On, BackupRetention = 0 };
        var drawn = Scenario
            .Start( )
            .Press( 600, 500 )
            .Move( 700, 530 )
            .Release( )
            .Session;

        owner.Start( drawn );
        foreach ( var name in new[] { "First", "Second" } )
        {
            var named = drawn with { Info = drawn.Info with { Name = name } };
            owner.Observe( named );
            owner.Save( named );
            owner.Wait( );
            queue.Drain( result =>
            {
                using ( result )
                {
                    Assert.Null( owner.Accept( Assert.IsType<SaveCompleted>( result ) ) );
                }
            } );
        }

        Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( directory.Path )[..2] );
        Assert.False( File.Exists( directory.Path + ".bak" ) );
        using var store = new SessionStore( directory.Path );
        using var loaded = store.Load( )
            .Value!;

        Assert.Equal( "Second", loaded.Session.Info.Name );
        Assert.Single( loaded.Session.Document.Active.Shapes );
        Assert.All( loaded.Session.Histories.Values, history => Assert.True( history is { Undo.IsEmpty: true, Redo.IsEmpty: true } ) );
    }

    [Fact]
    public void WithoutRestoredToolsStartupUsesTheConfiguredDefaultsAndKeepsTheDrawing( )
    {
        var drawn = Scenario
            .Start( )
            .Press( 600, 500 )
            .Move( 700, 530 )
            .Release( )
            .Session;

        var saved = drawn with { Tools = drawn.Tools with { CurrentTool = Tool.Highlighter }, RecentColors = [new Rgba( 1, 2, 3 )] };
        using var stored = new StoredSession( saved, 1, "Current.assets", DateTimeOffset.UtcNow );
        var restored = new LoadResult( stored, null );
        var config = new AppConfig( );

        Assert.Same( saved, SessionCoordinator.RestoredSession( restored, config ) );
        var defaults = SessionCoordinator.RestoredSession( restored, config with { Session = new( ) { RestoreToolState = false } } )!;
        Assert.Equal( Tool.Pen, defaults.Tools.CurrentTool );
        Assert.Empty( defaults.RecentColors );
        Assert.Same( saved.Document, defaults.Document );
        Assert.Null( SessionCoordinator.RestoredSession( new LoadResult( null, LoadError.NotFound ), config ) );
    }
}
