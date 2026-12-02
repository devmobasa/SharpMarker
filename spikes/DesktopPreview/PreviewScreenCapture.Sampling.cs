using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewScreenCapture
{
    public async Task<OperationCompletion<Rgba>> SampleAsync( PreviewCaptureTarget target, PreviewSampleLocation location,
        TimeProvider time, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( !IsUsableLocation( location ) )
        {
            return OperationCompletion<Rgba>.Failed( WorkerNoticeId.ScreenColorUnavailable );
        }

        if ( !capture.HasAccess( ) )
        {
            return OperationCompletion<Rgba>.Failed( new PreviewCaptureNotice( PreviewCaptureFailure.PermissionDenied ) );
        }

        stop.ThrowIfCancellationRequested( );
        var display = PreviewCaptureLayout.Selected( ReadDisplays( ), target, location.Size );
        if ( display is null )
        {
            return OperationCompletion<Rgba>.Failed( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
        }

        // The one-second direct-read budget starts after permission setup, matching Linux's bounded sampling read.
        using var budget = new CancellationTokenSource( TimeSpan.FromSeconds( SamplingNames.ReadBudgetSeconds ), time );
        using var linked = CancellationTokenSource.CreateLinkedTokenSource( stop, budget.Token );
        MacCaptureResult result;
        try
        {
            var composite = target with { IncludeApplication = true, ExpectedDisplay = display };
            result = await capture
                .CaptureAuthorizedAsync( composite.ToMac( ), linked.Token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return OperationCompletion<Rgba>.Failed( WorkerNoticeId.ScreenColorUnavailable );
        }

        stop.ThrowIfCancellationRequested( );
        if ( result.Frame is not { } frame )
        {
            return OperationCompletion<Rgba>.Failed( result.Failure.Notice( ) );
        }

        if ( !ReadAndValidateSampleDisplay( display ) )
        {
            return OperationCompletion<Rgba>.Failed( new PreviewCaptureNotice( PreviewCaptureFailure.DisplayChanged ) );
        }

        return OperationCompletion.Of( SamplePixel( frame, location ) );
    }

    /// <summary>The displays now, without converting the windows the eyedropper never looks at; null when there is no catalog.</summary>
    private ImmutableArray<PreviewCaptureDisplay>? ReadDisplays( )
    {
        if ( catalog is null )
        {
            return null;
        }

        var displays = catalog
            .Read( )
            .Displays;

        return displays.ToPreview( );
    }

    private bool ReadAndValidateSampleDisplay( PreviewCaptureDisplay display )
    {
        if ( catalog is null )
        {
            return true;
        }

        var displays = catalog.Read( ).Displays;

        return displays.Contains( display.ToMac( ) );
    }

    private static bool IsUsableLocation( PreviewSampleLocation location ) => float.IsFinite( location.Point.X ) &&
        float.IsFinite( location.Point.Y ) && float.IsFinite( location.Size.Width ) && float.IsFinite( location.Size.Height ) &&
        location.Size.Width > 0 && location.Size.Height > 0;

    private static Rgba SamplePixel( MacCaptureFrame frame, PreviewSampleLocation location )
    {
        var x = Math.Clamp( ( int ) Math.Floor( location.Point.X * frame.Width / location.Size.Width ), 0, frame.Width - 1 );
        var y = Math.Clamp( ( int ) Math.Floor( location.Point.Y * frame.Height / location.Size.Height ), 0, frame.Height - 1 );
        var offset = (y * frame.Width + x) * PreviewSizes.BytesPerPixel;

        return new( frame.Bgra[offset + 2], frame.Bgra[offset + 1], frame.Bgra[offset], byte.MaxValue );
    }

    private static class SamplingNames
    {
        internal const int ReadBudgetSeconds = 1;
    }
}
