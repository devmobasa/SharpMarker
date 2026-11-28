using System.Globalization;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using UiLanguageNames = SharpMarker.Config.UiLanguageNames;

namespace SharpMarker.Configurator.Tests;

public sealed class InterfaceLanguageShapingTests
{
    private const string FixtureFamily = "avares://SharpMarker.Configurator.Tests/CatalogueFonts#Noto Sans CJK SC";

    private const string Probe = "骨直令";

    [AvaloniaFact]
    public void UiCultureAloneDoesNotSetPrimaryHanShapingButExplicitRunCultureDoes( )
    {
        var previousUi = CultureInfo.CurrentUICulture;
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "ja-JP" );
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo( "ja-JP" );
            var japanese = Glyphs( );
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo( UiLanguageNames.SimplifiedChinese );
            Assert.Equal( japanese, Glyphs( ) );
            var chinese = Glyphs( CultureInfo.GetCultureInfo( UiLanguageNames.SimplifiedChinese ) );
            Assert.NotEqual( japanese, chinese );
            Assert.Equal( "ja-JP", CultureInfo.CurrentCulture.Name );
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( UiLanguageNames.SimplifiedChinese );
            Assert.Equal( chinese, Glyphs( ) );
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    private static ushort[] Glyphs( CultureInfo? culture = null )
    {
        var face = new Typeface( new FontFamily( FixtureFamily ) );
        var properties = new GenericTextRunProperties( face, 40, cultureInfo: culture );
        var spans = new ValueSpan<TextRunProperties>[] { new( 0, Probe.Length, properties ) };
        using var layout = new TextLayout( Probe, face, 40, Brushes.White, textStyleOverrides: spans );

        return layout.TextLines
            .SelectMany( line => line.TextRuns )
            .OfType<ShapedTextRun>( )
            .SelectMany( run => run.GlyphRun.GlyphInfos.Select( glyph => glyph.GlyphIndex ) )
            .ToArray( );
    }
}
