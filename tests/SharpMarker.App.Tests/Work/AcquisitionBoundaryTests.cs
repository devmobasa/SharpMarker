using SharpMarker.App;

namespace SharpMarker.App.Tests;

public sealed class AcquisitionBoundaryTests
{
    [Fact]
    public async Task FrameRestorationOwnsTheAcknowledgementAfterTheQueuePayloadIsDisposed( )
    {
        var boundary = new AcquisitionBoundary( new( 1 ), false );
        var acknowledgement = boundary.TransferAcknowledgement( );
        boundary.Dispose( );
        Assert.False( acknowledgement.Task.IsCompleted );
        acknowledgement.SetResult( );
        await boundary.Acknowledged.Task.WaitAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        var abandoned = new AcquisitionBoundary( new( 2 ), false );
        abandoned.Dispose( );
        Assert.True( abandoned.Acknowledged.Task.IsCanceled );
    }
}
