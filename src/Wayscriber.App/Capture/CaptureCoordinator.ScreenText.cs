using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Services.Capture;

namespace Wayscriber.App;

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

        // Read directly from raw frozen pixels when held, falling back to PNG only if pixels are unavailable.
        _workers.Start( request, stop => RecognizeFrozenAsync( frozen, source, request, stop ) );
    }

    private async Task<OperationCompletion<TextRecognized>> RecognizeFrozenAsync( FrozenDesktop frozen, ScreenTextSource source, RecognizeText request,
        CancellationToken stop )
    {
        var service = new ScreenTextService( _logger, _time );
        if ( frozen.Pixels( stop ) is { } pixels )
        {
            if ( source.Covered( pixels, stop ) is not { } covered )
            {
                return new OperationFailure( WorkerNoticeId.FrozenScreenUnreadable );
            }

            var pixelResult = await service
                .CopyAsync( covered, request.Region, request.Viewport, request.Languages, stop )
                .ConfigureAwait( false );

            return TextCompletion( pixelResult, request.Languages );
        }

        if ( frozen.Png( stop ) is not { } png )
        {
            return new OperationFailure( WorkerNoticeId.FrozenScreenUnreadable );
        }

        var pngResult = await service
            .CopyAsync( source.Covered( png, stop ), request.Region, request.Viewport, request.Languages, stop )
            .ConfigureAwait( false );

        return TextCompletion( pngResult, request.Languages );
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
