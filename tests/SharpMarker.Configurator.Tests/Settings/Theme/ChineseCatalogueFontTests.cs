using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using Avalonia.VisualTree;
using SharpMarker.Config;
using FontFamily = Avalonia.Media.FontFamily;

namespace SharpMarker.Configurator.Tests;

public sealed class ChineseCatalogueFontTests
{
    [AvaloniaFact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task SettingsControlsResolvePinnedCatalogueGlyphTypefacesInEverySection( )
    {
        await PresetsTestHost.Run( host =>
        {
            var checkedRuns = 0;
            foreach ( var section in SettingsSections.Available( ) )
            {
                EditorTests.SelectSection( host.Window, section );
                host.Window.UpdateLayout( );
                var blocks = host.Window.GetVisualDescendants( ).OfType<TextBlock>( ).Where( block => HasHan( block.Text ) );
                foreach ( var block in blocks )
                {
                    foreach ( var run in Runs( block.TextLayout ) )
                    {
                        Assert.All( run.GlyphRun.GlyphInfos, glyph => Assert.NotEqual( ( ushort ) 0, glyph.GlyphIndex ) );
                        if ( !HasHan( run.Text.ToString( ) ) )
                        {
                            continue;
                        }

                        ChineseFontFixture.AssertCatalogueTypeface( run.GlyphRun.GlyphTypeface );
                        checkedRuns++;
                    }
                }
            }

            Assert.True( checkedRuns > LocalNames.MinimumAuditedRuns, $"Only {checkedRuns} Settings Han runs were inspected." );

            return Task.CompletedTask;
        }, text: ChineseSettings( ), containsInterfaceGlyph: _ => true );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SettingsControlUsesSimplifiedFormsWithLatinAndHanPrimaryFonts( bool primaryCoversHan )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Window.FontFamily = new FontFamily( primaryCoversHan ? ChineseFontFixture.Family : ChineseFontFixture.LatinFamily );
            var title = host.Find<TextBlock>( EditorNames.PageTitle );
            title.FontSize = LocalNames.ProbeSize;
            title.Text = LocalNames.FormProbe;
            host.Window.UpdateLayout( );
            var glyphs = Glyphs( title.TextLayout );
            var face = new Typeface( new FontFamily( ChineseFontFixture.Family ), title.FontStyle, title.FontWeight, title.FontStretch );
            Assert.All( Runs( title.TextLayout ), run => ChineseFontFixture.AssertCatalogueTypeface( run.GlyphRun.GlyphTypeface ) );
            Assert.Equal( ExpectedGlyphs( face, "zh-Hans" ), glyphs );
            Assert.NotEqual( ExpectedGlyphs( face, "ja-JP" ), glyphs );

            return Task.CompletedTask;
        }, text: ChineseSettings( ), containsInterfaceGlyph: _ => true );
    }

    private static ConfiguratorText ChineseSettings( ) => ConfiguratorText.English with
    {
        Language = UiLanguageNames.SimplifiedChinese,
        Settings = new SimplifiedChineseSettingsText( ),
        Interface = new SimplifiedChineseInterfaceText( ),
        Editor = new SimplifiedChineseEditorText( ),
        Controls = new SimplifiedChineseControlsText( )
    };

    private static bool HasHan( string? text ) => text is not null && text.Any( character => character is >= '\u3400' and <= '\u9fff' );

    private static IEnumerable<ShapedTextRun> Runs( TextLayout layout ) => layout.TextLines
        .SelectMany( line => line.TextRuns )
        .OfType<ShapedTextRun>( );

    private static ushort[] Glyphs( TextLayout layout ) => Runs( layout )
        .SelectMany( run => run.GlyphRun.GlyphInfos.Select( glyph => glyph.GlyphIndex ) )
        .ToArray( );

    private static ushort[] ExpectedGlyphs( Typeface face, string language )
    {
        var properties = new GenericTextRunProperties( face, LocalNames.ProbeSize, cultureInfo: CultureInfo.GetCultureInfo( language ) );
        var spans = new ValueSpan<TextRunProperties>[] { new( 0, LocalNames.FormProbe.Length, properties ) };
        using var layout = new TextLayout( LocalNames.FormProbe, face, LocalNames.ProbeSize, Brushes.White, textStyleOverrides: spans );

        return Glyphs( layout );
    }

    private static class LocalNames
    {
        internal const int MinimumAuditedRuns = 100;

        internal const double ProbeSize = 40;

        internal const string FormProbe = "骨直令";
    }
}
