using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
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

        var failure = Failure( result.Failure );
        var notice = failure == PreviewTextRecognitionFailure.LanguageUnavailable ? new MacTextLanguageNotice( languages ) : null;

        return new( result.Text, failure, notice );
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

/// <summary>Apple Vision's account of languages it cannot recognize.</summary>
internal sealed record MacTextLanguageNotice( string Languages ) : WorkerNotice
{
    public override string Format( UiText text ) =>
        $"Apple Vision cannot recognize the configured languages ({Languages}). Choose supported Text languages in Settings.";
}
