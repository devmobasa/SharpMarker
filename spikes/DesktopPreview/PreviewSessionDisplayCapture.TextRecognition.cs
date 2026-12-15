using System.Globalization;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewDisplayTextRecognizer
{
    bool HasLanguages( string languages );

    Task<ScreenTextRead> RecognizePngAsync( ReadOnlyMemory<byte> png, string languages, CancellationToken stop );
}

internal sealed partial class PreviewSessionDisplayCapture
{
    internal string DescribeDisplayTextRecognition( )
    {
        var languages = session.Controller.State.Config.Capture.OcrLanguages;
        if ( session.DisplayTextRecognizer is null )
        {
            return "Screen text recognition: Tesseract unavailable";
        }

        return session.DisplayTextRecognizer.HasLanguages( languages )
            ? $"Screen text recognition: {languages} available"
            : $"Screen text recognition: Tesseract language data missing for {languages}";
    }

    private WorkerNoticeId? DisplayTextRefusal( )
    {
        if ( session.DisplayTextRecognizer is not { } engine )
        {
            return WorkerNoticeId.RecognitionEngineMissing;
        }

        if ( !engine.HasLanguages( session.Controller.State.Config.Capture.OcrLanguages ) )
        {
            return WorkerNoticeId.RecognitionLanguageDataUnavailable;
        }

        return HasDisplayRegions ? null : WorkerNoticeId.CaptureRegionAlignmentRequired;
    }

    internal Task RunDisplayTextRecognition( RecognizeText request )
    {
        var controller = session.Controller;
        var geometry = FrozenDisplayGeometry( request.Screen );
        var engine = session.DisplayTextRecognizer;
        var write = session.RecognitionTextRequested;
        var source = new ScreenTextSource( controller.State.Session, controller.State.Viewport, request.Screen );
        var assets = session.CaptureDesktopAssets( session.Snapshot );

        return session.RunRetainedCapture( request, assets, async stop =>
        {
            if ( engine is null )
            {
                return request.Fail( WorkerNoticeId.RecognitionEngineMissing );
            }

            if ( !engine.HasLanguages( request.Languages ) )
            {
                return request.Fail( new RecognitionLanguageMissingNotice( request.Languages ) );
            }

            if ( !RegionGeometryValid( geometry ) || request.Viewport != geometry?.Viewport )
            {
                return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
            }

            var read = await Task.Run( ( ) => ReadDisplayRegionTextAsync( request, assets, source, engine, stop ), stop );
            if ( read.Failure is { } failure )
            {
                return request.Fail( failure );
            }

            stop.ThrowIfCancellationRequested( );
            if ( !session.TrySettleRecognition( controller, request.Operation, stop ) )
            {
                return request.Fail( WorkerNoticeId.OperationCanceled );
            }

            if ( !RegionGeometryValid( geometry ) )
            {
                return request.Fail( WorkerNoticeId.CaptureDisplayChanged );
            }

            if ( read.Text is not { Length: > 0 } text )
            {
                return OperationCompletion.Of( new TextRecognized( 0, false ) );
            }

            return await DeliverDisplayTextAsync( request, write, text, read.Unreadable, stop );
        } );
    }

    private async Task<OperationCompletion<TextRecognized>> DeliverDisplayTextAsync( RecognizeText request,
        Func<string, CancellationToken, Task>? write, string text, bool unreadable, CancellationToken stop )
    {
        if ( write is null )
        {
            return request.Fail( WorkerNoticeId.ClipboardCopyFailed );
        }

        try
        {
            stop.ThrowIfCancellationRequested( );
            await write( text, stop )
                .WaitAsync( TimeSpan.FromSeconds( PreviewSession.RecognitionNames.ClipboardTimeoutSeconds ), time, stop );
        }
        catch ( PreviewClipboardException error )
        {
            return request.Fail( error.Notice );
        }
        catch ( Exception error ) when ( error is not (OutOfMemoryException or OperationCanceledException) )
        {
            return request.Fail( WorkerNoticeId.ClipboardCopyFailed );
        }

        return new TextRecognized( new StringInfo( text ).LengthInTextElements, unreadable );
    }

    /// <summary>Reads the picked region of the frozen desktop under the page's redactions, so text a redaction hides is never read.</summary>
    private static async Task<DisplayTextRead> ReadDisplayRegionTextAsync( RecognizeText request, PreviewCaptureAssets assets, ScreenTextSource source,
        IPreviewDisplayTextRecognizer engine, CancellationToken stop )
    {
        if ( assets.Pixels( request.Screen, stop ) is not { } frozen ||
             ScreenTextService.PixelRegion( request.Region, request.Viewport, frozen.Width, frozen.Height ) is not { } crop )
        {
            return new( null, false, WorkerNoticeId.RecognitionNoPixels );
        }

        if ( ( long ) crop.Width * crop.Height > MaximumRecognitionPixels )
        {
            return new( null, false, WorkerNoticeId.RecognitionRegionTooLarge );
        }

        if ( source.Covered( frozen, stop ) is not { } desktop ||
             CapturePixels.Crop( desktop, crop ) is not { } region ||
             CapturePixels.Png( region ) is not { } png )
        {
            return new( null, false, WorkerNoticeId.RecognitionNoPixels );
        }

        var read = await engine.RecognizePngAsync( png, request.Languages, stop ).ConfigureAwait( false );
        WorkerNotice? failure = read.Failure switch
        {
            null => null,
            ScreenTextOutcome.NoPixels => new FixedWorkerNotice( WorkerNoticeId.RecognitionNoPixels ),
            ScreenTextOutcome.EngineMissing => new FixedWorkerNotice( WorkerNoticeId.RecognitionEngineMissing ),
            ScreenTextOutcome.LanguageMissing => new RecognitionLanguageMissingNotice( request.Languages ),
            ScreenTextOutcome.TimedOut => new FixedWorkerNotice( WorkerNoticeId.RecognitionTimeout ),
            ScreenTextOutcome.TooMuchText => new FixedWorkerNotice( WorkerNoticeId.RecognitionTooMuchText ),
            _ => new FixedWorkerNotice( WorkerNoticeId.RecognitionFailed )
        };

        return new( read.Text, read.Unreadable, failure );
    }

    private const int MaximumRecognitionPixels = 16_000_000;

    private sealed class DisplayTextRead( string? text, bool unreadable, WorkerNotice? failure )
    {
        internal string? Text { get; } = text;

        internal bool Unreadable { get; } = unreadable;

        internal WorkerNotice? Failure { get; } = failure;
    }
}
