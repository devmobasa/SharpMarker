using System.Collections.Immutable;

namespace SharpMarker.Platform.Mac;

public enum MacTextRecognitionFailure
{
    None, Unavailable, LanguageUnavailable, Failed, TooMuchText, TimedOut
}

/// <summary>Worker-local recognition output. Hosts deliver text directly to their clipboard, never to document or engine state.</summary>
public sealed record MacTextRecognitionResult( string Text = "", MacTextRecognitionFailure Failure = MacTextRecognitionFailure.None );

public interface IMacTextRecognizer
{
    Task<MacTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop );
}

public static class MacTextRecognitionLimits
{
    public const int MaximumTextBytes = 1024 * 1024;
}
