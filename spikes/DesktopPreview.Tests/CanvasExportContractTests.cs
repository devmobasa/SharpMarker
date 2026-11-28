using Avalonia.Headless.XUnit;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class CanvasExportContractTests
{
    [Theory]
    [InlineData( typeof( ExportCanvas ) )]
    [InlineData( typeof( StartReviewPreparation ) )]
    [InlineData( typeof( DeliverReview ) )]
    [InlineData( typeof( ClipboardWrite ) )]
    [InlineData( typeof( ColorClipboardRead ) )]
    [InlineData( typeof( OpenFolder ) )]
    [InlineData( typeof( OpenCaptureDirectory ) )]
    [InlineData( typeof( LaunchTrayLink ) )]
    [InlineData( typeof( LaunchAbout ) )]
    public void CanvasFeatureHasAnImplementedMacHandler( Type effect )
    {
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[effect].Handler );
    }

    [AvaloniaFact]
    public async Task RegionCutHandlerRejectsInvalidSourceAndReleasesItsOperation( )
    {
        var disposition = PreviewEffectExecutor.Coverage[typeof( PrepareReviewCuts )];
        Assert.Equal( MacEffectHandler.Regions, disposition.Handler );
        Assert.Null( disposition.Pending );

        using var session = new PreviewSession( );
        var policy = session.Controller.State.Operations;
        var admission = policy.Admit( OperationSlot.ReviewCut, UiText.English.Operations );
        Assert.True( admission.Accepted );
        MacFeatureUnavailable? reported = null;
        session.FeatureUnavailable += failure => reported = failure;

        var source = new ReviewImage( ReadOnlyMemory<byte>.Empty, ReadOnlyMemory<byte>.Empty, 1, 1,
            new FixedWorkerNotice( WorkerNoticeId.ReviewCanvasNative ) );

        session.Apply( Outcome.With( new PrepareReviewCuts( admission.Id, source, new( 0, 0, 1, 1 ), [] ) ) );
        await session.CaptureWork;

        Assert.False( policy.IsBusy( OperationSlot.ReviewCut ) );
        Assert.Null( reported );
    }
}
