using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class InterfaceLanguageCodeTests
{
    [Fact]
    public void EveryServiceErrorCodeHasASelectedCaptionAndNoFallbackToItsEnumSpelling( )
    {
        var expected = SourceCodes( );
        Assert.Equal( expected, PseudoLocale.Text.Workers.Codes.Keys.Select( code => code.ToString( ) ).Order( ) );
        AssertCodes<ProcessFailure>( ProcessNotices.Failure );
        AssertCodes<AnnotatedCaptureBlock>( AnnotatedCaptureNotices.Refusal );
    }

    private static void AssertCodes<TCode>( Func<TCode, WorkerNotice> notices ) where TCode : struct, Enum
    {
        foreach ( var code in Enum.GetValues<TCode>( ) )
        {
            var notice = notices( code );
            Assert.Equal( code.ToString( ), notice.Format( UiText.English ) );
            Assert.Equal( PseudoLocale.Expand( code.ToString( ) ), notice.Format( PseudoLocale.Text ) );
        }
    }

    private static IEnumerable<string> SourceCodes( ) => Enum
        .GetNames<ProcessFailure>( )
        .Concat( Enum.GetNames<AnnotatedCaptureBlock>( ) )
        .Order( );
}
