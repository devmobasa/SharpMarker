using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.App.Tests;

/// <summary>
/// The owner's dispatch of a worker's direct read. A request whose worker no longer waits never reaches the overlay, so no compositor read
/// starts for it; one a worker still waits for does.
/// </summary>
public sealed class DirectCaptureDispatchTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ARequestNobodyWaitsForNeverReachesTheOverlay( bool abandoned )
    {
        using var stop = new CancellationTokenSource( );
        var request = new DirectCaptureRequest( TimeSpan.FromMilliseconds( 1500 ), stop.Token );
        if ( abandoned )
        {
            request.Abandon( );
        }
        else
        {
            stop.Cancel( );
        }

        var host = Dispatch( request );

        Assert.Equal( 0, host.OverlayReads );
    }

    /// <summary>The control: a request its worker still waits for asks for the overlay, and is told it is hidden when none shows.</summary>
    [Fact]
    public async Task ARequestItsWorkerWaitsForReachesTheOverlay( )
    {
        var request = new DirectCaptureRequest( TimeSpan.FromMilliseconds( 1500 ), TestContext.Current.CancellationToken );

        var host = Dispatch( request );

        Assert.Equal( 1, host.OverlayReads );
        Assert.Equal( WorkerNoticeId.DirectOverlayHidden, Assert.IsType<FixedWorkerNotice>( (await request.Result).Failure ).Kind );
    }

    /// <summary>Posts the request to an owner queue and drains it through a capture coordinator whose host shows no overlay.</summary>
    private static OverlayCountingHost Dispatch( DirectCaptureRequest request )
    {
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var host = new OverlayCountingHost( );
        var context = new OwnerContext( null!, result => queue.Post( result ), null!, null!, NullLogger.Instance, TimeProvider.System, null!, null!,
            host );
        using var coordinator = new CaptureCoordinator( context, new( null!, null!, null!, null! ) );

        Assert.True( queue.Post( request ) );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.True( coordinator.TryHandle( result ) );
            }
        } );

        return host;
    }

    /// <summary>A host with no overlay that counts how often the overlay is asked for; nothing else of it is used.</summary>
    private sealed class OverlayCountingHost : IOwnerHost
    {
        internal int OverlayReads { get; private set; }

        public WaylandOverlayRuntime? Overlay
        {
            get
            {
                OverlayReads++;

                return null;
            }
        }

        public bool Stopped => false;

        public AppConfig Config => throw new NotSupportedException( );

        public ConfigLoadResult Loaded => throw new NotSupportedException( );

        public ApplicationText LanguageText => throw new NotSupportedException( );

        public ClipboardService Clipboard => throw new NotSupportedException( );

        public void Effects( Effect effect ) => throw new NotSupportedException( );

        public void Run( Outcome outcome ) => throw new NotSupportedException( );

        public void Handle( OwnerResult result ) => throw new NotSupportedException( );

        public void BeginAcquisition<T>( OperationRequest<T> request, Func<CancellationToken, Task<OperationCompletion<T>>> work,
            IDisposable? owned = null ) where T : notnull => throw new NotSupportedException( );

        public void BeginAcquisition<T>( OperationId operation, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned,
            bool interactive ) where T : notnull => throw new NotSupportedException( );

        public AcquisitionLifecycle Acquisition( OperationId operation ) => throw new NotSupportedException( );

        public void ApplyCompletion( OperationId operation, OperationCompletion completion ) => throw new NotSupportedException( );

        public void QueueSettingsWork( Action work ) => throw new NotSupportedException( );
    }
}
