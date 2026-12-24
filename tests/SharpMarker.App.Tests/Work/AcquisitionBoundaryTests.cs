using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Recording;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class AcquisitionBoundaryTests
{
    [Theory]
    [InlineData( false, "Your desktop will ask you to pick a colour for the drawing tools in Wayscriber.",
        "Your desktop will ask to share a screen so Wayscriber can record it." )]
    [InlineData( true, "桌面会请你选取一种颜色，供 Wayscriber 的绘图工具使用。", "桌面会请你共享一个屏幕，供 Wayscriber 录制。" )]
    public void TheEyedropperAndRecordingExplainTheirOwnPurpose( bool chinese, string picking, string recording )
    {
        var text = chinese ? UiText.SimplifiedChinese.Capture : UiText.English.Capture;

        Assert.Equal( picking, AcquisitionBoundary.PortalPurpose( OperationSlot.ColorSample, text ) );
        Assert.Equal( recording, AcquisitionBoundary.PortalPurpose( OperationSlot.RecordingStart, text ) );
    }

    [Fact]
    public async Task ARecordingExplainsScreenSharingInTheFrameBeforeTheChooserStarts( )
    {
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var time = TimeProvider.System;
        var controller = new InteractionController( new( ), time, new TestTextLayout( ), new( 1200, 600 ) );
        var start = StartRecording( controller, time.GetTimestamp( ) );
        var chooser = AcquisitionBoundary.OpenPortalAsync( result => queue.Post( result ), start.Operation, time, stop.Token );
        Assert.Equal( RecordingPhase.Starting, controller.State.Recording );
        Assert.True( queue.Wait( TimeSpan.FromSeconds( 1 ) ) );

        queue.Drain( result =>
        {
            using var boundary = Assert.IsType<AcquisitionBoundary>( result );
            Assert.Equal( AcquisitionBoundaryKind.PortalPurpose, boundary.Kind );
            boundary.ShowPortalPurpose( controller, OperationSlot.RecordingStart, ( _, restored ) =>
            {
                Assert.False( chooser.IsCompleted );
                var status = Assert.Single( controller.Build( ), node => node.Payload is StatusVisual );
                var visual = Assert.IsType<StatusVisual>( status.Payload );
                Assert.Equal( "Your desktop will ask to share a screen so Wayscriber can record it.", visual.Notice );
                Assert.Contains( visual.Parts, part => part.Segment.Label == visual.Notice );
                restored( false );
            } );
        } );

        Assert.True( queue.Wait( TimeSpan.FromSeconds( 4 ) ) );
        queue.Drain( result =>
        {
            using var boundary = Assert.IsType<AcquisitionBoundary>( result );
            Assert.Equal( AcquisitionBoundaryKind.OpenPortal, boundary.Kind );
            CaptureCoordinator.HideForPortal( boundary, null, controller, OperationSlot.RecordingStart, ( ) => { } );
        } );
        await chooser.WaitAsync( TimeSpan.FromSeconds( 1 ), stop.Token );
        Assert.DoesNotContain( controller.Build( ), node => node.Payload is StatusVisual );
    }

    private static StartScreenRecording StartRecording( InteractionController controller, long timestamp )
    {
        controller.Execute( CommandNames.RecordScreen );
        var start = Assert.Single( controller.Build( ), node => node.Payload is WidgetVisual { Label: "Start" } );
        var at = start.Bounds.Center;
        controller.Handle( new PointerButton( timestamp, at, MouseButton.Left, true, Modifiers.None ) );

        return Assert.Single( controller.Handle( new PointerButton( timestamp, at, MouseButton.Left, false, Modifiers.None ) )
            .Effects.OfType<StartScreenRecording>( ) );
    }

    [Fact]
    public async Task CancelingAnUnansweredExplanationDoesNotOpenThePortal( )
    {
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var stop = new CancellationTokenSource( );
        var request = AcquisitionBoundary.OpenPortalAsync( result => queue.Post( result ), new( 1 ), TimeProvider.System, stop.Token );

        stop.Cancel( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => request );
        var explained = 0;
        queue.Drain( result =>
        {
            Assert.Equal( AcquisitionBoundaryKind.PortalPurpose, Assert.IsType<AcquisitionBoundary>( result ).Kind );
            explained++;
            result.Dispose( );
        } );
        Assert.Equal( 1, explained );
    }

    [Fact]
    public async Task APortalRequestWaitsForTheExplanationBeforeOpeningTheSystemDialog( )
    {
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var stop = TestContext.Current.CancellationToken;
        var request = AcquisitionBoundary.OpenPortalAsync( result => queue.Post( result ), new( 1 ), TimeProvider.System, stop );
        AcquisitionBoundary? explanation = null;
        Assert.True( queue.Wait( TimeSpan.FromSeconds( 1 ) ) );
        queue.Drain( result => explanation = Assert.IsType<AcquisitionBoundary>( result ) );
        Assert.Equal( AcquisitionBoundaryKind.PortalPurpose, explanation!.Kind );
        Assert.False( request.IsCompleted );

        explanation.Acknowledged.SetResult( true );

        Assert.False( queue.Wait( TimeSpan.FromMilliseconds( 100 ) ) );
        Assert.True( queue.Wait( TimeSpan.FromSeconds( 4 ) ) );
        queue.Drain( result => explanation = Assert.IsType<AcquisitionBoundary>( result ) );
        Assert.Equal( AcquisitionBoundaryKind.OpenPortal, explanation.Kind );
        explanation.Acknowledged.SetResult( false );
        await request.WaitAsync( TimeSpan.FromSeconds( 1 ), stop );
    }

    [Fact]
    public async Task FrameRestorationOwnsTheAcknowledgementAfterTheQueuePayloadIsDisposed( )
    {
        var boundary = new AcquisitionBoundary( new( 1 ), AcquisitionBoundaryKind.PixelsAcquired );
        var acknowledgement = boundary.TransferAcknowledgement( );
        boundary.Dispose( );
        Assert.False( acknowledgement.Task.IsCompleted );
        acknowledgement.SetResult( true );
        await boundary.Acknowledged.Task.WaitAsync( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        var abandoned = new AcquisitionBoundary( new( 2 ), AcquisitionBoundaryKind.PixelsAcquired );
        abandoned.Dispose( );
        Assert.True( abandoned.Acknowledged.Task.IsCanceled );
    }
}
