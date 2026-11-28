using System.Reflection;
using SharpMarker.Domain;

namespace SharpMarker.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    /// <summary>
    /// Key hints keep physical key names such as Alt, Enter and Tab in ASCII, but the arrow keys are no key's name: they read 方向键, as in
    /// "Super+方向键" for the window picker, never the English "Arrows" the boards panel's page keys once showed.
    /// </summary>
    [Theory]
    [MemberData( nameof( ChromeAreas ) )]
    public void ChromeKeyHintsNameTheArrowKeysInChinese( string assemblyName, string typeName )
    {
        var chinese = Assembly.Load( assemblyName ).GetType( typeName, throwOnError: true )!;
        var values = AreaValues( chinese.BaseType!, Create( chinese ) )
            .Select( value => value.Value )
            .OfType<string>( );

        Assert.DoesNotContain( values, value => value.Contains( "Arrows", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( 1, "Project Page 2 · 1 页" )]
    [InlineData( 2, "Project Page 2 · 2 页" )]
    public void ChinesePageCountsKeepSavedNamesAndUseOnePluralForm( int count, string expected )
    {
        var popup = new SimplifiedChinesePopupText( );
        Assert.Equal( expected, popup.PageCount( "Project Page 2", count ) );
    }

    [Fact]
    public void ChineseChromePreservesExternalArgumentsAndContextualMeanings( )
    {
        var capture = new SimplifiedChineseCaptureText( );
        Assert.Equal( "10 × 20 像素，原尺寸 30 × 40 · Source.png", capture.PxOf( 10, 20, 30, 40, "Source.png" ) );
        Assert.Equal( "裁切预览失败；撤销或重置以恢复。external: failed /tmp/input.png", capture.CutPreviewFailed( "external: failed /tmp/input.png" ) );
        Assert.Equal( "两者", capture.Both );
        Assert.Equal( "两端", new SimplifiedChineseCaptionsText( ).Both );

        var paint = new SimplifiedChinesePaintText( );
        // The glossary keeps px only in the 40-pixel numeric fields. Full unit labels remain translated.
        Assert.Equal( "20px", paint.SliderValue( 20, "px", inline: false ) );
        Assert.Equal( "20 px", paint.SliderValue( 20, "px", inline: true ) );
        Assert.Equal( "像素", paint.UnitCaption( "px" ) );
        Assert.Equal( "20 ms", paint.SliderValue( 20, " ms", inline: true ) );
    }

    [Fact]
    public void ChromeCatalogueOracleRejectsEnglishFallbackAndStaleTableKeys( )
    {
        // These controls protect the oracle independently of the glossary's required-term subset.
        Assert.ThrowsAny<Xunit.Sdk.XunitException>( ( ) => CompareChromeValue( "Caption", "Copy", "Copy" ) );
        var english = new Dictionary<int, string> { [1] = "Copy" };
        var stale = new Dictionary<int, string> { [1] = "复制", [2] = "粘贴" };
        Assert.ThrowsAny<Xunit.Sdk.XunitException>( ( ) => CompareChromeEntries( "Captions", english, stale ) );
    }
}
