using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Capture;

/// <summary>
/// The eyedropper's fallback where the compositor offers no direct capture: the portal's own colour picker, which chooses its point
/// anew, so its colour stands alone.
/// </summary>
public sealed class ScreenColorService( ILogger logger, TimeProvider time, string? bus = null )
{
    public async Task<OperationCompletion<Rgba>> PickAsync( bool allowPortal, CancellationToken stop, AcquisitionLifecycle? lifecycle = null )
    {
        stop.ThrowIfCancellationRequested( );
        if ( !allowPortal )
        {
            return OperationCompletion<Rgba>.Failed( WorkerNoticeId.ScreenColorUnavailable );
        }

        if ( lifecycle is not null )
        {
            await lifecycle
                .InteractiveRequested( stop )
                .ConfigureAwait( false );
        }

        var picked = await new PortalColorPicker( logger, time, bus )
            .PickAsync( stop )
            .ConfigureAwait( false );

        if ( lifecycle is not null )
        {
            await lifecycle
                .PixelsAcquired( stop )
                .ConfigureAwait( false );
        }

        return picked;
    }
}
