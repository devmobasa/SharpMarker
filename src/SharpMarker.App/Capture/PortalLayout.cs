using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

/// <summary>Copies portal mapping inputs on the owner thread, including connected outputs that do not show the overlay.</summary>
internal static class PortalLayout
{
    internal static Func<CancellationToken, Task<PortalCaptureLayout?>> Reader( OwnerCompletionQueue<OwnerResult> completions ) => async stop =>
    {
        stop.ThrowIfCancellationRequested( );

        var request = new PortalLayoutRequest( );
        completions.Post( request );

        return await request.Result
            .WaitAsync( stop )
            .ConfigureAwait( false );
    };

    internal static PortalCaptureLayout? Snapshot( WaylandOverlayRuntime? overlay )
    {
        if ( overlay is null )
        {
            return null;
        }

        return new( overlay.CaptureGeometry, overlay.OtherCaptureOutputs, Environment.GetEnvironmentVariable( "XDG_CURRENT_DESKTOP" ) );
    }
}

/// <summary>The worker asks for current geometry after consent. Discarding a late request answers with no layout.</summary>
internal sealed record PortalLayoutRequest : OwnerResult
{
    private readonly TaskCompletionSource<PortalCaptureLayout?> _result = new( TaskCreationOptions.RunContinuationsAsynchronously );

    internal Task<PortalCaptureLayout?> Result => _result.Task;

    internal void Answer( PortalCaptureLayout? layout ) => _result.TrySetResult( layout );

    public override void Dispose( ) => Answer( null );
}
