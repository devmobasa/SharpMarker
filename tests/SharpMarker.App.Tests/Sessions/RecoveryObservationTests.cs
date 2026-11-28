using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecoveryObservationTests
{
    [Fact]
    public async Task RapidOpeningsCoalesceRecoveryObservationsAndJoinTheirWork( )
    {
        var directory = Directory.CreateTempSubdirectory( "sm-recovery-refresh-" );
        var startup = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var notices = new RecoveryNotices( startup.Task, NullLogger.Instance );
        var completions = new ConcurrentQueue<RecoveriesFound>( );
        var catalogue = new SessionCatalogue( Path.Combine( directory.FullName, "catalogue.json" ) );
        try
        {
            for ( var opening = 0; opening < 20; opening++ )
            {
                notices.Refresh( catalogue, directory.FullName, directory.FullName, completions.Enqueue );
            }

            Assert.False( notices.Work.IsCompleted );
            startup.SetResult( );
            await notices.Work.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            var first = Assert.Single( completions );
            Assert.True( completions.TryDequeue( out _ ) );
            Assert.False( notices.Found( first.Entries!.Value, first.Revision ) );

            await notices.Work.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            var latest = Assert.Single( completions );
            Assert.True( notices.Found( latest.Entries!.Value, latest.Revision ) );
        }
        finally
        {
            startup.TrySetResult( );
            notices.Close( );
            await notices.Work.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            directory.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DisablingStorageRejectsAPendingObservationWithOrWithoutAnotherOpening( bool reopen )
    {
        AppPaths? profile = null;
        ConfigurationStore? store = null;
        using var daemon = new DaemonControlTests.Daemon( save: true, prepare: ( paths, configuration ) =>
        {
            profile = paths;
            store = configuration;
        } );
        DrainRefresh( daemon );
        var gate = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var recoveries = new RecoveryNotices( gate.Task, NullLogger.Instance );
        typeof( SessionCoordinator ).GetField( "<Recoveries>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance )!
            .SetValue( daemon.Sessions, recoveries );
        var path = Path.Combine( profile!.StateDirectory, "Drawing.recovery-0123456789abcdef0123456789abcdef.wayscriber" );
        using var snapshot = new StoredSession( Session.Create( ), 0, "unused.assets", DateTimeOffset.UtcNow );
        var result = new SessionOperations( ).SaveRecovery( snapshot, path );
        using var saved = result.Active?.Value;
        Assert.True( result.Success );

        daemon.Sessions.RefreshRecoveryConditions( );
        var config = store!.Load( ).Config;
        Assert.True( store.Save( config with { Session = config.Session with { Save = false, RestoreOnStart = false } } ).Success );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        if ( reopen )
        {
            daemon.Sessions.RefreshRecoveryConditions( );
        }

        gate.SetResult( );
        DrainRefresh( daemon );

        Assert.Empty( recoveries.Entries );
        Assert.DoesNotContain( daemon.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Open sessions" } );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFailedOpeningObservationKeepsTheRecoveryAndWaitingCount( bool catalogueLocked )
    {
        string recovery = "";
        string catalogue = "";
        using var daemon = new DaemonControlTests.Daemon( save: true, prepare: ( paths, _ ) =>
        {
            catalogue = paths.Catalogue;
            recovery = Path.Combine( paths.StateDirectory, "Drawing.recovery-0123456789abcdef0123456789abcdef.wayscriber" );
            using var snapshot = new StoredSession( Session.Create( ), 0, "unused.assets", DateTimeOffset.UtcNow );
            var result = new SessionOperations( ).SaveRecovery( snapshot, recovery );
            using var saved = result.Active?.Value;
            Assert.True( result.Success );
            var other = Path.Combine( paths.StateDirectory, "Other.recovery-1123456789abcdef0123456789abcdef.wayscriber" );
            var second = new SessionOperations( ).SaveRecovery( snapshot, other );
            using var secondSaved = second.Active?.Value;
            Assert.True( second.Success );
        } );
        daemon.DrainUntil( ( ) => daemon.Sessions.Recoveries.Entries.Count == 2 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        DrainRefresh( daemon );
        daemon.Controller.Execute( CommandNames.ShowWaitingMessages );
        daemon.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
        daemon.Hide( );

        using var lease = catalogueLocked ? NativeFiles.TryLock( catalogue + PathNames.Lock ) : null;
        if ( catalogueLocked )
        {
            Assert.NotNull( lease );
        }
        else
        {
            // Reading an acknowledgment directory as a regular file fails even when tests run as root.
            Directory.CreateDirectory( recovery + ".seen" );
        }

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        DrainRefresh( daemon );

        Assert.Equal( 2, daemon.Sessions.Recoveries.Entries.Count );
        Assert.True( File.Exists( recovery ) );
        Assert.Contains( daemon.Controller.Build( ), node => node.Payload is StatusVisual status &&
            status.Parts.Any( part => part.Segment.Action == StatusAction.WaitingMessages && part.Segment.Label == "1 waiting" ) );
    }

    private static void DrainRefresh( DaemonControlTests.Daemon daemon )
    {
        Assert.True( daemon.Sessions.Recoveries.Work.Wait( TimeSpan.FromSeconds( 10 ) ) );
        var queue = ( OwnerCompletionQueue<OwnerResult> ) daemon.Field( "_completions" )!;
        queue.Drain( daemon.Handle );
    }
}
