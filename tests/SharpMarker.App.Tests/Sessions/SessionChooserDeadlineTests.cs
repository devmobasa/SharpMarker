using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class SessionChooserDeadlineTests
{
    [Fact]
    public async Task ASelectedSessionEndsChoosingBeforeItsFileWorkerRuns( )
    {
        using var bus = PrivateBus.Start( );
        var chosen = Path.Combine( Path.GetTempPath( ), "wayscriber-session-choice-" + Guid.NewGuid( ).ToString( "N" ) + ".session" );
        var response = new FakeBehavior( FakeMode.RespondAfterReply, 0, new Uri( chosen ).AbsoluteUri );
        await using var portal = await Task.Run( ( ) => FakePortal.StartAsync( bus.Address, response ),
            TestContext.Current.CancellationToken );
        var previous = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
        try
        {
            AssertSelectedBoundary( portal );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", previous );
        }
    }

    private static void AssertSelectedBoundary( FakePortal portal )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var operations = daemon.Controller.State.Operations;
        var admission = operations.Admit( OperationSlot.SessionFile, daemon.Controller.UiText.Operations, choosing: true );
        daemon.Dispatch( new SessionFileRequest( admission.Id, SessionFileAction.Open, null, daemon.Controller.State.Session ) );
        var queue = ( OwnerCompletionQueue<OwnerResult> ) daemon.Field( "_completions" )!;
        var acquired = false;
        var until = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( operations.IsBusy( OperationSlot.SessionFile ) && DateTime.UtcNow < until )
        {
            queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
            queue.Drain( result =>
            {
                daemon.Handle( result );
                if ( result is AcquisitionBoundary )
                {
                    acquired = true;
                    Assert.NotNull( operations.NextDeadline );
                    Assert.NotEqual( long.MaxValue, operations.NextDeadline );
                }
            } );
        }

        Assert.True( portal.Call.IsCompletedSuccessfully, "The selected file must come from the private portal." );
        Assert.True( acquired, "The chosen session must cross the owner acquisition boundary before reading the file." );
        Assert.False( operations.IsBusy( OperationSlot.SessionFile ) );
    }
}
