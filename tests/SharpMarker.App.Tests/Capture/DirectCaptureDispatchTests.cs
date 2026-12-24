using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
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

        var reads = Dispatch( request );

        Assert.Equal( 0, reads );
    }

    /// <summary>The control: a request its worker still waits for asks for the overlay, and is told it is hidden when none shows.</summary>
    [Fact]
    public async Task ARequestItsWorkerWaitsForReachesTheOverlay( )
    {
        var request = new DirectCaptureRequest( TimeSpan.FromMilliseconds( 1500 ), TestContext.Current.CancellationToken );

        var reads = Dispatch( request );

        Assert.Equal( 1, reads );
        Assert.Equal( WorkerNoticeId.DirectOverlayHidden, Assert.IsType<FixedWorkerNotice>( (await request.Result).Failure ).Kind );
    }

    /// <summary>Posts the request to an owner queue and drains it through a capture coordinator whose setup shows no overlay.</summary>
    private static int Dispatch( DirectCaptureRequest request )
    {
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var overlayReads = 0;
        Func<WaylandOverlayRuntime?> overlay = ( ) =>
        {
            overlayReads++;

            return null;
        };

        var host = new UnusedHost( );
        var context = new OwnerContext( null!, result => queue.Post( result ), null!, null!, NullLogger.Instance, TimeProvider.System, null!, null!,
            host );
        using var coordinator = new CaptureCoordinator( context, new( null!, null!, null!, null!, overlay ) );

        Assert.True( queue.Post( request ) );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.True( coordinator.TryHandle( result ) );
            }
        } );

        return overlayReads;
    }

    /// <summary>A host whose members are unused by direct capture dispatch.</summary>
    private sealed class UnusedHost : IOwnerHost
    {
        public bool HasOverlay => throw new NotSupportedException( );

        public bool OverlayActivated => throw new NotSupportedException( );

        public float OverlayScale => throw new NotSupportedException( );

        public object? OverlayIdentity => throw new NotSupportedException( );

        public bool Stopped => false;

        public AppConfig Config => throw new NotSupportedException( );

        public ConfigLoadResult Loaded => throw new NotSupportedException( );

        public ApplicationText LanguageText => throw new NotSupportedException( );

        public ClipboardService Clipboard => throw new NotSupportedException( );

        public void RequestFrame( ) => throw new NotSupportedException( );

        public void RefreshAssets( AssetId? asset = null ) => throw new NotSupportedException( );

        public void YieldKeyboardForWindow( ) => throw new NotSupportedException( );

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
