using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Apple Vision's recognizer reaches the session through the preview's own recognizer type, with its text and failure kept.</summary>
public sealed class VisionTextRecognizerTests
{
    [Theory]
    [InlineData( MacTextRecognitionFailure.None, nameof( PreviewTextRecognitionFailure.None ) )]
    [InlineData( MacTextRecognitionFailure.Unavailable, nameof( PreviewTextRecognitionFailure.Unavailable ) )]
    [InlineData( MacTextRecognitionFailure.LanguageUnavailable, nameof( PreviewTextRecognitionFailure.LanguageUnavailable ) )]
    [InlineData( MacTextRecognitionFailure.Failed, nameof( PreviewTextRecognitionFailure.Failed ) )]
    [InlineData( MacTextRecognitionFailure.TooMuchText, nameof( PreviewTextRecognitionFailure.TooMuchText ) )]
    [InlineData( MacTextRecognitionFailure.TimedOut, nameof( PreviewTextRecognitionFailure.TimedOut ) )]
    public async Task TheRecognizedTextAndItsFailureReachTheSession( MacTextRecognitionFailure failure, string expected )
    {
        var native = new NativeRecognizer( new( "Hello", failure ) );
        var recognizer = new PreviewVisionTextRecognizer( native );
        var reason = Enum.Parse<PreviewTextRecognitionFailure>( expected );

        var result = await recognizer.RecognizeAsync( [1, 2, 3], "eng", TestContext.Current.CancellationToken );

        Assert.Equal( "Hello", result.Text );
        Assert.Equal( reason, result.Failure );
        Assert.Equal( [1, 2, 3], native.Png );
        Assert.Equal( "eng", native.Languages );
    }

    [Fact]
    public async Task ALanguageFailureNamesTheLanguagesAppleVisionCannotRecognize( )
    {
        var native = new NativeRecognizer( new( Failure: MacTextRecognitionFailure.LanguageUnavailable ) );
        var recognizer = new PreviewVisionTextRecognizer( native );

        var result = await recognizer.RecognizeAsync( [1], "eng+deu", TestContext.Current.CancellationToken );

        var notice = Assert.IsType<MacTextLanguageNotice>( result.LanguageNotice );
        Assert.Equal( "Apple Vision cannot recognize the configured languages (eng+deu). Choose supported Text languages in Settings.",
            notice.Format( UiText.English ) );
    }

    [Fact]
    public void TheSessionsTextLimitIsTheBackendsLimit( ) =>
        Assert.Equal( MacTextRecognitionLimits.MaximumTextBytes, PreviewTextRecognitionLimits.MaximumTextBytes );

    private sealed class NativeRecognizer( MacTextRecognitionResult result ) : IMacTextRecognizer
    {
        internal ImmutableArray<byte> Png { get; private set; }

        internal string? Languages { get; private set; }

        public Task<MacTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop )
        {
            Png = png;
            Languages = languages;

            return Task.FromResult( result );
        }
    }
}
