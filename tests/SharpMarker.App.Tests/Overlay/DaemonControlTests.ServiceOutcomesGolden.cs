using System.Text;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>Additional English outcomes captured from unmodified main, through the real owner's completion boundary.</summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public void SessionAndCompositorEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        foreach ( var action in Enum.GetValues<SessionFileAction>( ) )
        {
            SessionSuccess( rows, action );
        }

        foreach ( var error in Enum.GetValues<LoadError>( ) )
        {
            using var daemon = new Daemon( );
            CompleteSession( daemon, new( null, SessionOperationError.LoadFailed ) { LoadError = error }, SessionFileAction.Open );
            rows.AppendLine( $"Load {error} | {daemon.Controller.State.Notices.Text}" );
        }

        foreach ( var error in Enum.GetValues<SaveError>( ) )
        {
            using var daemon = new Daemon( );
            CompleteSession( daemon, new( null, SessionOperationError.SaveFailed ) { SaveError = error }, SessionFileAction.SaveAs );
            rows.AppendLine( $"Save {error} | {daemon.Controller.State.Notices.Text}" );
        }

        Compositor( rows );
        ServiceEnglishGoldenTests.Verify( rows.ToString( ) );
    }

    private static void SessionSuccess( StringBuilder rows, SessionFileAction action )
    {
        using var daemon = new Daemon( );
        var root = Directory.CreateTempSubdirectory( "sm-golden-session-" );
        try
        {
            using var reservations = new SessionReservations( null );
            var operations = new SessionOperations( reserveDestination: reservations.Reserve );
            var result = operations.Create( Path.Combine( root.FullName, "User 语言.wayscriber" ) );
            Assert.True( result.Success );
            CompleteSession( daemon, result, action, reservations );
            rows.AppendLine( $"Session {action} | {daemon.Controller.State.Notices.Text}" );

            foreach ( var flags in new[] { (true, false), (false, true), (true, true) } )
            {
                var failed = new SessionOperationResult( null, SessionOperationError.Io )
                {
                    ConflictPath = flags.Item1 ? "/sessions/Lecture (conflict 2026-10-21 143000).wayscriber" : null,
                    CatalogueDeferred = flags.Item2
                };
                CompleteSession( daemon, failed, action );
                rows.AppendLine( $"Session flags {action} {flags} | {daemon.Controller.State.Notices.Text}" );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void CompleteSession( Daemon daemon, SessionOperationResult result, SessionFileAction action,
        SessionReservations? reservations = null )
    {
        var operation = daemon.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
        Assert.True( operation.Accepted );
        SessionFileDelivery delivery = new( result, [], action ) { Reservations = reservations, RecentRestored = action == SessionFileAction.RestoreRecent };
        daemon.Handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( delivery ) ) );
    }

    private static void Compositor( StringBuilder rows )
    {
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        DesktopCaptureResult? result = null;
        Assert.True( daemon.Overlay!.CaptureDesktop( TimeSpan.FromSeconds( 1 ), value => result = value ) );
        Assert.NotNull( result );
        rows.AppendLine( "Compositor capture | " + result.Error );
        result = null;
        Assert.True( daemon.Overlay.CaptureDesktop( TimeSpan.FromSeconds( 1 ), value => result = value, "missing-output" ) );
        Assert.NotNull( result );
        rows.AppendLine( "Compositor missing output | " + result.Error );
    }
}
