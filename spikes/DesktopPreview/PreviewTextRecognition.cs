using System.Collections.Immutable;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.DesktopPreview;

/// <summary>Why a text recognition produced no text.</summary>
internal enum PreviewTextRecognitionFailure
{
    None, Unavailable, LanguageUnavailable, Failed, TooMuchText, TimedOut
}

/// <summary>
/// Worker-local recognition output. Hosts deliver text directly to their clipboard, never to document or engine state. A recognizer that
/// cannot read the requested languages says so in its own words through <paramref name="LanguageNotice"/>.
/// </summary>
internal sealed record PreviewTextRecognitionResult( string Text = "", PreviewTextRecognitionFailure Failure = PreviewTextRecognitionFailure.None,
    WorkerNotice? LanguageNotice = null );

/// <summary>
/// Recognizes the text in a frozen region's PNG for the session's own text capture. The Mac preview composes Apple Vision's; a build
/// that reads text through its display capture instead composes none.
/// </summary>
internal interface IPreviewTextRecognizer
{
    Task<PreviewTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop );
}

internal static class PreviewTextRecognitionLimits
{
    /// <summary>
    /// The most recognized text, in UTF-8 bytes, the session delivers. MacTextRecognitionLimits holds the same number for the backend; a
    /// test keeps them equal.
    /// </summary>
    internal const int MaximumTextBytes = 1024 * 1024;
}
