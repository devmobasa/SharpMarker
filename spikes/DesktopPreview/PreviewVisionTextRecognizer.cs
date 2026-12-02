using System.Collections.Immutable;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview;

/// <summary>Apple Vision's text recognizer in the preview's terms, converted at the edge of the Mac adapter.</summary>
internal sealed class PreviewVisionTextRecognizer( IMacTextRecognizer recognizer ) : IPreviewTextRecognizer
{
    public async Task<PreviewTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop )
    {
        var result = await recognizer
            .RecognizeAsync( png, languages, stop )
            .ConfigureAwait( false );

        return new( result.Text, Failure( result.Failure ) );
    }

    internal static PreviewTextRecognitionFailure Failure( MacTextRecognitionFailure failure ) => failure switch
    {
        MacTextRecognitionFailure.None => PreviewTextRecognitionFailure.None,
        MacTextRecognitionFailure.Unavailable => PreviewTextRecognitionFailure.Unavailable,
        MacTextRecognitionFailure.LanguageUnavailable => PreviewTextRecognitionFailure.LanguageUnavailable,
        MacTextRecognitionFailure.TooMuchText => PreviewTextRecognitionFailure.TooMuchText,
        MacTextRecognitionFailure.TimedOut => PreviewTextRecognitionFailure.TimedOut,
        _ => PreviewTextRecognitionFailure.Failed
    };
}
