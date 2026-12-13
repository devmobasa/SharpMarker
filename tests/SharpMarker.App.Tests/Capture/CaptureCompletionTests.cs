using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class CaptureCompletionTests
{
    [Theory]
    [InlineData( true, true, WorkerNoticeId.DirectCaptureUnavailable, true )]
    [InlineData( true, false, WorkerNoticeId.DirectCaptureUnavailable, false )]
    [InlineData( false, true, WorkerNoticeId.DirectCaptureUnavailable, false )]
    [InlineData( true, true, WorkerNoticeId.CaptureCanceled, false )]
    [InlineData( true, true, WorkerNoticeId.ScreenshotIncomplete, false )]
    public void PortalAdviceOnlyAppliesToEligibleDirectFailures( bool annotated, bool fallback, WorkerNoticeId kind, bool advice )
    {
        var result = new CaptureDeliveryResult( false, false, kind );

        using var completion = CaptureCompletion.Screenshot( result, annotated, fallback );

        WorkerNotice expected = advice ? new CaptureNeedsDirectNotice( result.Feedback ) : result.Feedback;
        Assert.Equal( expected, completion.Failure?.Feedback );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void OnlyConfirmedPublicationOffersAPathAfterFailure( bool confirmed )
    {
        WorkerNotice file = confirmed ? new CaptureSavedNotice( "shot.png" ) : new ScreenshotDurabilityUnconfirmedNotice( "flush" );
        var feedback = new CaptureDeliveredNotice( file, true, false ) { ClipboardFailure = WorkerNoticeId.ClipboardHelperMissing };
        var result = new CaptureDeliveryResult( false, false, feedback, confirmed ? "shot.png" : null );

        using var completion = CaptureCompletion.Screenshot( result, annotated: true, allowPortalFallback: true );

        Assert.Same( feedback, completion.Failure?.Feedback );
        Assert.Equal( result.SavedPath, completion.Failure?.SavedPath );
        Assert.False( completion.TryGetValue( out _ ) );
    }

    [Fact]
    public void SuccessfulExportUsesTheCallersExitAndResolutionMessage( )
    {
        var result = new CaptureDeliveryResult( true, false, new CaptureSavedNotice( "shot.png" ), "shot.png" );
        var warning = new BufferResolutionFallbackNotice( result.Feedback );

        using var completion = CaptureCompletion.From( result, true, warning );

        Assert.True( completion.TryGetValue( out var message ) );
        Assert.True( message.Exit );
        Assert.Equal( result.SavedPath, message.SavedPath );
        Assert.Same( warning, message.Feedback );
    }

    [Theory]
    [InlineData( OperationSlot.Export )]
    [InlineData( OperationSlot.Review )]
    [InlineData( OperationSlot.ReviewDelivery )]
    public void ExportWorkersExpireOnTheirOperationClock( OperationSlot slot )
    {
        var time = new ManualTimeProvider( timers: ManualTimeProvider.TimerScheduling.Manual );
        using var deadline = CaptureCoordinator.StartDeadline( slot, time, TestContext.Current.CancellationToken );

        time.Advance( OperationSpecs.For( slot ).Deadline!.Value - TimeSpan.FromMilliseconds( 1 ) );
        Assert.False( deadline.Token.IsCancellationRequested );

        time.Advance( TimeSpan.FromMilliseconds( 1 ) );
        Assert.True( deadline.HasExpired );
    }
}
