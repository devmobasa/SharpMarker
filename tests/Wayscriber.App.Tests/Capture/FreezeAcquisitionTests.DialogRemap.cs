using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Theory]
    [InlineData( "success" )]
    [InlineData( "refusal" )]
    [InlineData( "timeout" )]
    [InlineData( "cancel" )]
    [InlineData( "late" )]
    public void EveryInteractiveOutcomeRestoresEvenWithoutARemapConfigure( string outcome )
    {
        var clock = ManualTimeProvider.Still( );
        using var f = new FreezeFixture( time: clock );
        f.Server.WithholdRemapConfigure = true;
        var request = f.Request( "zoom" );
        var choosing = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var deliver = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var cyan = ScenePngBuilder.Image( 800, 600, PngColor.Rgba, ( _, _ ) => SKColors.Cyan );
        var zoom = f.Controller.State.Viewport.Zoom;
        var roles = f.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) );

        async Task<OperationCompletion<FrozenCaptured>> Work( CancellationToken stop )
        {
            await f.Acquisition( request.Operation ).InteractiveRequested( stop );
            choosing.SetResult( );
            await deliver.Task;
            if ( outcome == "success" )
            {
                await f.Acquisition( request.Operation ).PixelsAcquired( stop );
            }

            if ( outcome is "success" or "late" )
            {
                // A misbehaving producer may complete after cancellation; the owner must discard its pixels.
                return f.Frozen( request.Scene, cyan, CancellationToken.None );
            }

            if ( outcome == "cancel" )
            {
                stop.ThrowIfCancellationRequested( );
            }

            return new OperationFailure( outcome == "timeout" ? WorkerNoticeId.DesktopBackgroundTimeout : WorkerNoticeId.PortalScreenshotRefused );
        }

        f.Begin( request, Work );
        f.AdvanceTimer( clock, CaptureCoordinator.FallbackSettle );
        f.AdvanceTimer( clock, PurposeReadingTime );
        f.PumpUntil( ( ) => choosing.Task.IsCompleted );
        f.Sync( );
        var commitsBeforeRemap = f.Requests.Count( line => line == "wl_surface.commit" );
        Assert.Null( f.Overlay.ShownPixel( FreezeFixture.Probe ) );
        if ( outcome is "cancel" or "late" )
        {
            f.Cancel( "redaction" );
        }

        deliver.SetResult( );
        f.PumpUntil( ( ) => !f.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) &&
                            f.Requests.Count( line => line == "wl_surface.commit" ) > commitsBeforeRemap );

        Assert.Null( f.Overlay.ShownPixel( FreezeFixture.Probe ) );
        clock.Advance( RemapReplacementWait );
        f.PumpUntil( ( ) => f.Overlay.ShownPixel( FreezeFixture.Probe ) is not null );
        Assert.Equal( roles + 1, f.Requests.Count( line => line.StartsWith( "layer output ", StringComparison.Ordinal ) ) );
        if ( outcome == "success" )
        {
            Assert.NotNull( f.Controller.State.Viewport.Frozen );
            Assert.Equal( zoom, f.Controller.State.Viewport.Zoom );
            Assert.Equal( new Rgba( 0, 255, 255 ), f.Overlay.ShownPixel( FreezeFixture.Probe ) );
        }
        else
        {
            Assert.Null( f.Controller.State.Viewport.Frozen );
            Assert.Equal( new Rgba( 0, 0, 0, 0 ), f.Overlay.ShownPixel( FreezeFixture.Probe ) );
            if ( outcome is "refusal" or "timeout" )
            {
                var notice = outcome == "timeout" ? WorkerNoticeId.DesktopBackgroundTimeout : WorkerNoticeId.PortalScreenshotRefused;
                Assert.Equal( f.Controller.UiText.Workers.Messages[notice], f.Controller.State.Notices.Text );
            }
        }
    }
}
