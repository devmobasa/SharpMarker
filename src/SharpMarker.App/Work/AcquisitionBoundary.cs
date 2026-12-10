using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App;

internal enum AcquisitionBoundaryKind
{
    PixelsAcquired, PortalPurpose, OpenPortal
}

internal sealed record AcquisitionBoundary( OperationId Operation, AcquisitionBoundaryKind Kind ) : OwnerResult
{
    private static readonly TimeSpan PurposeReadingTime = TimeSpan.FromSeconds( 2 );

    internal TaskCompletionSource<bool> Acknowledged { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private bool _transferred;

    internal TaskCompletionSource<bool> TransferAcknowledgement( )
    {
        _transferred = true;

        return Acknowledged;
    }

    internal static async Task OpenPortalAsync( OwnerCompletionQueue<OwnerResult> queue, OperationId operation, TimeProvider time, CancellationToken stop )
    {
        var shown = await SendAsync( queue, operation, AcquisitionBoundaryKind.PortalPurpose, stop )
            .ConfigureAwait( false );

        if ( shown )
        {
            await Task.Delay( PurposeReadingTime, time, stop )
                .ConfigureAwait( false );
        }

        await SendAsync( queue, operation, AcquisitionBoundaryKind.OpenPortal, stop )
            .ConfigureAwait( false );
    }

    internal static Task<bool> SendAsync( OwnerCompletionQueue<OwnerResult> queue, OperationId operation, AcquisitionBoundaryKind kind, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var boundary = new AcquisitionBoundary( operation, kind );
        queue.Post( boundary );

        return boundary.Acknowledged.Task.WaitAsync( stop );
    }

    internal static string PortalPurpose( OperationSlot slot, CaptureText text ) => slot switch
    {
        OperationSlot.ColorSample => text.PortalColorPurpose,
        OperationSlot.RecordingStart => text.PortalRecordingPurpose,
        _ => text.PortalPurpose
    };

    internal void ShowPortalPurpose( InteractionController controller, OperationSlot slot, Action<OperationId, Action<bool>>? restore )
    {
        if ( restore is null )
        {
            Acknowledged.TrySetResult( false );

            return;
        }

        var purpose = PortalPurpose( slot, controller.UiText.Capture );
        if ( slot == OperationSlot.RecordingStart )
        {
            controller.ShowRecordingPortalPurpose( purpose );
        }
        else
        {
            controller.Tell( purpose );
        }

        AfterRestore( restore );
    }

    internal void HideForPortal( WaylandOverlayRuntime? overlay, InteractionController controller, OperationSlot slot, Action unmapping )
    {
        if ( slot == OperationSlot.RecordingStart )
        {
            controller.ClearRecordingPortalPurpose( );
        }

        if ( overlay is null )
        {
            Acknowledged.TrySetResult( false );

            return;
        }

        var acknowledged = TransferAcknowledgement( );
        if ( !overlay.SuppressForCapture( Operation, barrier =>
            {
                if ( barrier == CaptureBarrier.Canceled )
                {
                    acknowledged.TrySetCanceled( );

                    return;
                }

                unmapping( );
                overlay.UnmapForDialog( );
                acknowledged.TrySetResult( true );
            } ) )
        {
            acknowledged.TrySetCanceled( );
        }
    }

    internal void AfterRestore( Action<OperationId, Action<bool>> restore )
    {
        var acknowledged = TransferAcknowledgement( );
        restore( Operation, canceled =>
        {
            if ( canceled )
            {
                acknowledged.TrySetCanceled( );
            }
            else
            {
                acknowledged.TrySetResult( true );
            }
        } );
    }

    public override void Dispose( )
    {
        if ( !_transferred )
        {
            Acknowledged.TrySetCanceled( );
        }
    }
}
