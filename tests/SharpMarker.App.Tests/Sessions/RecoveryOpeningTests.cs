using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecoveryOpeningTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void OpeningRemovesVanishedRecoveryCardsAndWaitingCounts( bool later, bool acknowledge )
    {
        string recovery = "";
        using var daemon = new DaemonControlTests.Daemon( save: true, prepare: ( paths, _ ) =>
        {
            recovery = Path.Combine( paths.StateDirectory, "Drawing.recovery-0123456789abcdef0123456789abcdef.wayscriber" );
            using var snapshot = new StoredSession( Session.Create( ), 0, "unused.assets", DateTimeOffset.UtcNow );
            var result = new SessionOperations( ).SaveRecovery( snapshot, recovery );
            using var saved = result.Active?.Value;
            Assert.True( result.Success );
        } );
        daemon.DrainUntil( ( ) => daemon.Sessions.Recoveries.Entries.Count == 1 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        if ( later )
        {
            daemon.Controller.Execute( CommandNames.ShowWaitingMessages );
            daemon.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
            Assert.Contains( "1 waiting", WaitingLabels( daemon ) );
        }

        daemon.Hide( );
        if ( acknowledge )
        {
            RecoverySessions.Acknowledge( recovery );
        }
        else
        {
            File.Delete( recovery );
        }

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.DrainUntil( ( ) => daemon.Sessions.Recoveries.Entries.Count == 0 );

        Assert.DoesNotContain( "1 waiting", WaitingLabels( daemon ) );
        Assert.DoesNotContain( daemon.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Open sessions" } );
        Assert.Equal( acknowledge, File.Exists( recovery ) );
    }

    private static IEnumerable<string> WaitingLabels( DaemonControlTests.Daemon daemon ) => daemon.Controller
        .Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .SelectMany( status => status.Parts )
        .Where( part => part.Segment.Action == StatusAction.WaitingMessages )
        .Select( part => part.Segment.Label );
}
