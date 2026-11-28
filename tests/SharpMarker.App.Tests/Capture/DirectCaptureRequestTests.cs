namespace SharpMarker.App.Tests;

/// <summary>
/// The owner disposes every result once handled. A direct capture request it took must still wait for its capture: answering it on
/// disposal abandoned every freeze and threw the captured frame away.
/// </summary>
public sealed class DirectCaptureRequestTests
{
    [Fact]
    public async Task AnAcceptedRequestIsAnsweredOnlyByItsCapture( )
    {
        var request = new DirectCaptureRequest( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        Assert.True( request.TryAccept( ) );

        request.Dispose( );

        Assert.False( request.Result.IsCompleted );
        request.Answer( new( null, new DiagnosticWorkerNotice( "captured" ) ) );
        Assert.Equal( "captured", (await request.Result).Failure?.Format( UiText.English ) );
    }

    [Fact]
    public async Task ARequestTheOwnerNeverTookIsToldTheOverlayClosed( )
    {
        var request = new DirectCaptureRequest( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );

        request.Dispose( );

        Assert.Equal( "The overlay closed", (await request.Result).Failure?.Format( UiText.English ) );
        request.Answer( new( null, new DiagnosticWorkerNotice( "late" ) ) );
        Assert.Equal( "The overlay closed", (await request.Result).Failure?.Format( UiText.English ) );
    }

    /// <summary>
    /// A request the worker stopped waiting for before the owner reached it starts no read: nothing would take the frame. It once started
    /// one with a fresh allowance, cancelled only when the abandonment queued behind it arrived.
    /// </summary>
    [Fact]
    public void ARequestAbandonedBeforeTheOwnerReachedItStartsNoRead( )
    {
        var request = new DirectCaptureRequest( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );

        request.Abandon( );

        Assert.False( request.TryAccept( ) );
    }

    /// <summary>
    /// The worker's token ends before its abandonment is posted, when its budget ends or its caller cancels: a request whose token has
    /// ended starts no read either, though the abandonment is still on its way.
    /// </summary>
    [Fact]
    public void ARequestWhoseWorkerTokenEndedStartsNoRead( )
    {
        var request = new DirectCaptureRequest( TimeSpan.FromSeconds( 1 ), new CancellationToken( canceled: true ) );

        Assert.False( request.TryAccept( ) );

        request.Dispose( );
        Assert.False( request.Result.IsCompleted );
    }
}
