using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal sealed partial class CaptureCoordinator
{
    /// <summary>Copy text from screen: the text goes from Tesseract to the clipboard inside the worker, and only a count comes back.</summary>
    private void ReadText( RecognizeText request )
    {
        if ( _frozenAsset is not { } frozen || frozen.Id != request.Screen )
        {
            _host.ApplyCompletion( request.Operation, request.Fail( WorkerNoticeId.FrozenScreenMissing ) );

            return;
        }

        // It reads the frozen desktop this overlay holds, under the page's redactions, so it never reads what they hide.
        var source = new ScreenTextSource( _controller.State.Session, _controller.State.Viewport, frozen.Id );

        // A raw freeze's PNG may still be encoding; the worker waits for it while its token allows.
        _workers.Start( request, async stop => frozen.Png( stop ) is { } png
            ? TextCompletion( await new ScreenTextService( _logger, _time )
                .CopyAsync( source.Covered( png, stop ), request.Region, request.Viewport, request.Languages, stop )
                .ConfigureAwait( false ), request.Languages )
            : new OperationFailure( WorkerNoticeId.FrozenScreenUnreadable ) );
    }

    private static OperationCompletion<TextRecognized> TextCompletion( ScreenTextResult result, string languages ) => result.Outcome switch
    {
        ScreenTextOutcome.Copied => new TextRecognized( result.Characters, result.Unreadable ),
        ScreenTextOutcome.Empty => new TextRecognized( 0, false ),
        ScreenTextOutcome.NoPixels => new OperationFailure( WorkerNoticeId.RecognitionNoPixels ),
        ScreenTextOutcome.EngineMissing => new OperationFailure( WorkerNoticeId.RecognitionEngineMissing ),
        ScreenTextOutcome.LanguageMissing => new OperationFailure( new RecognitionLanguageMissingNotice( languages ) ),
        ScreenTextOutcome.TimedOut => new OperationFailure( WorkerNoticeId.RecognitionTimeout ),
        ScreenTextOutcome.TooMuchText => new OperationFailure( WorkerNoticeId.RecognitionTooMuchText ),
        ScreenTextOutcome.ClipboardFailed => new OperationFailure( result.Feedback ?? new FixedWorkerNotice( WorkerNoticeId.RecognitionClipboardFailed ) ),
        _ => new OperationFailure( WorkerNoticeId.RecognitionFailed )
    };
}
