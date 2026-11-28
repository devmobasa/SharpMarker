using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class CompanionLifecycleTests
{
    [AvaloniaTheory]
    [InlineData( CommandNames.OpenConfigurator, OperationSlot.Configurator )]
    [InlineData( CommandNames.OpenAbout, OperationSlot.About )]
    public async Task CompanionDispatchSuppressesInkAndCompletesThroughTheEngine( string command, OperationSlot slot )
    {
        using var session = new PreviewSession( );
        var pending = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var called = false;
        var leases = 0;
        session.AcquisitionRequested += ( ) =>
        {
            leases++;

            return new Lease( ( ) => leases-- );
        };
        session.CompanionRequested = ( _, _ ) =>
        {
            called = true;

            return pending.Task;
        };

        session.Execute( command );
        Assert.True( called );
        Assert.Equal( 1, leases );
        Assert.True( session.Controller.State.Operations.IsBusy( slot ) );
        pending.SetResult( OperationCompletion.Of( new OperationMessage( "Closed" ) ) );
        await session.CompanionWork;

        Assert.Equal( 0, leases );
        Assert.False( session.Controller.State.Operations.IsBusy( slot ) );
    }

    [AvaloniaTheory]
    [InlineData( CommandNames.OpenConfigurator, false )]
    [InlineData( CommandNames.OpenAbout, false )]
    [InlineData( CommandNames.OpenConfigurator, true )]
    [InlineData( CommandNames.OpenAbout, true )]
    public async Task HideOrReplacementCancelsTheOwnerPipeAndRejectsLateFailure( string command, bool replace )
    {
        using var session = new PreviewSession( );
        var pending = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var token = CancellationToken.None;
        var leases = 0;
        session.AcquisitionRequested += ( ) =>
        {
            leases++;

            return new Lease( ( ) => leases-- );
        };
        session.CompanionRequested = ( _, stop ) =>
        {
            token = stop;

            return pending.Task;
        };

        session.Execute( command );
        Assert.Equal( 1, leases );
        if ( replace )
        {
            session.Restore( session.Snapshot );
        }
        else
        {
            session.Suspend( );
        }

        var notice = session.Controller.State.Notices.Text;
        Assert.True( token.IsCancellationRequested );
        Assert.Equal( 0, leases );
        pending.SetException( new IOException( "Late companion failure" ) );
        await session.CompanionWork;
        Assert.Equal( notice, session.Controller.State.Notices.Text );
    }

    private sealed class Lease( Action release ) : IDisposable
    {
        public void Dispose( ) => release( );
    }
}
