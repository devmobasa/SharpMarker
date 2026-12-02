using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal IPreviewTextRecognizer? TextRecognizer { get; set; }

    internal Func<string, CancellationToken, Task>? RecognitionTextRequested { get; set; }

    internal Task RecognitionWork { get; private set; } = Task.CompletedTask;

    private Task RunTextRecognition( RecognizeText request )
    {
        CheckOwner( );

        if ( !HasFrozenAsset( request.Screen ) )
        {
            return RunOperation( request, _ => Task.FromResult<OperationCompletion>( request.Fail( WorkerNoticeId.FrozenScreenMissing ) ) );
        }

        if ( Display.DisplayCapture is not null )
        {
            return Display.RunDisplayTextRecognition( request );
        }

        // Retain adapters and frozen input before the picker's cleanup effects run.
        var controller = Controller;
        var recognizer = TextRecognizer;
        var write = RecognitionTextRequested;
        var assets = CaptureDesktopAssets( Snapshot );

        return RunRetainedCapture( request, assets, async stop =>
        {
            if ( recognizer is null )
            {
                return request.Fail( "Apple Vision text recognition is unavailable on this Mac." );
            }

            var png = await Task.Run( ( ) => CropTextRegion( assets, request, stop ), stop );
            stop.ThrowIfCancellationRequested( );
            if ( png.IsEmpty )
            {
                return request.Fail( WorkerNoticeId.RecognitionNoPixels );
            }

            var result = await RecognizeWithinBudgetAsync( recognizer, png, request.Languages, stop );
            stop.ThrowIfCancellationRequested( );
            if ( !TrySettleRecognition( controller, request.Operation, stop ) )
            {
                return request.Fail( WorkerNoticeId.OperationCanceled );
            }

            return await DeliverRecognizedTextAsync( request, result, write, stop );
        } );
    }

    internal bool TrySettleRecognition( InteractionController controller, OperationId operation, CancellationToken stop )
    {
        if ( !IsOperationCurrent( controller, operation, stop ) )
        {
            return false;
        }

        // A deadline callback may still be queued. Settle shared expiry before an irreversible clipboard write starts.
        Handle( new Tick( Now ) );

        return IsOperationCurrent( controller, operation, stop );
    }

    private async Task<PreviewTextRecognitionResult> RecognizeWithinBudgetAsync( IPreviewTextRecognizer recognizer, ImmutableArray<byte> png,
        string languages, CancellationToken stop )
    {
        using var recognition = CancellationTokenSource.CreateLinkedTokenSource( stop );
        try
        {
            return await recognizer
                .RecognizeAsync( png, languages, recognition.Token )
                .WaitAsync( TimeSpan.FromSeconds( RecognitionNames.TimeoutSeconds ), _time, stop );
        }
        catch ( TimeoutException )
        {
            return new( Failure: PreviewTextRecognitionFailure.TimedOut );
        }
        catch ( Exception error ) when ( error is not (OutOfMemoryException or OperationCanceledException) )
        {
            return new( Failure: PreviewTextRecognitionFailure.Failed );
        }
        finally
        {
            // The native worker retains its own PNG/request until synchronous Vision work actually returns.
            recognition.Cancel( );
        }
    }

    private static ImmutableArray<byte> CropTextRegion( PreviewCaptureAssets assets, RecognizeText request, CancellationToken stop )
    {
        var screen = assets.Read( request.Screen, stop );
        if ( screen is null )
        {
            return [];
        }

        var info = SKBitmap.DecodeBounds( screen.Value.Span );
        var crop = ScreenTextService.PixelRegion( request.Region, request.Viewport, info.Width, info.Height );
        if ( crop is null )
        {
            return [];
        }

        stop.ThrowIfCancellationRequested( );

        return ExportPixels
            .Crop( screen.Value, crop.Value )
            .ToImmutableArray( );
    }

    private async Task<OperationCompletion<TextRecognized>> DeliverRecognizedTextAsync( RecognizeText request, PreviewTextRecognitionResult result,
        Func<string, CancellationToken, Task>? write, CancellationToken stop )
    {
        CheckOwner( );

        if ( RecognitionFailure( request, result ) is { } failure )
        {
            return failure;
        }

        if ( Encoding.UTF8.GetByteCount( result.Text ) > PreviewTextRecognitionLimits.MaximumTextBytes )
        {
            return request.Fail( WorkerNoticeId.RecognitionTooMuchText );
        }

        var text = result.Text.Trim( );
        if ( text.Length == 0 )
        {
            return new TextRecognized( 0, false );
        }

        if ( write is null )
        {
            return request.Fail( WorkerNoticeId.RecognitionClipboardFailed );
        }

        try
        {
            stop.ThrowIfCancellationRequested( );
            await write( text, stop )
                .WaitAsync( TimeSpan.FromSeconds( RecognitionNames.ClipboardTimeoutSeconds ), _time, stop );
        }
        catch ( PreviewClipboardException error )
        {
            return request.Fail( error.Notice );
        }
        catch ( Exception error ) when ( error is not (OutOfMemoryException or OperationCanceledException) )
        {
            return request.Fail( WorkerNoticeId.RecognitionClipboardFailed );
        }

        return new TextRecognized( new StringInfo( text ).LengthInTextElements, false );
    }

    private static OperationCompletion<TextRecognized>? RecognitionFailure( RecognizeText request, PreviewTextRecognitionResult read ) => read.Failure switch
    {
        PreviewTextRecognitionFailure.None => null,
        PreviewTextRecognitionFailure.LanguageUnavailable => request.Fail( new MacTextLanguageNotice( request.Languages ) ),
        PreviewTextRecognitionFailure.TooMuchText => request.Fail( WorkerNoticeId.RecognitionTooMuchText ),
        PreviewTextRecognitionFailure.TimedOut => request.Fail( WorkerNoticeId.RecognitionTimeout ),
        _ => request.Fail( WorkerNoticeId.RecognitionFailed )
    };

    internal static class RecognitionNames
    {
        internal const int TimeoutSeconds = 30;

        internal const int ClipboardTimeoutSeconds = 5;
    }
}

internal sealed record MacTextLanguageNotice( string Languages ) : WorkerNotice
{
    public override string Format( UiText text ) =>
        $"Apple Vision cannot recognize the configured languages ({Languages}). Choose supported Text languages in Settings.";
}
