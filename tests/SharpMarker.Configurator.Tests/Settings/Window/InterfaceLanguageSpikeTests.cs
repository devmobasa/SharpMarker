using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using SharpMarker.Config;
using FontFamily = Avalonia.Media.FontFamily;

namespace SharpMarker.Configurator.Tests;

/// <summary>Phase 0 proofs with pinned fonts. Culture does not translate application or toolkit resources by itself.</summary>
public sealed class InterfaceLanguageSpikeTests
{
    private const string FixtureFamily =
        "avares://SharpMarker.Configurator.Tests/Fonts#Liberation Sans,avares://SharpMarker.Configurator.Tests/Fonts#Noto Sans CJK SC";

    [AvaloniaFact]
    public async Task ExplicitLayoutUsesFixtureFallbackAndSettingsAcceptsCommittedChineseInput( )
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo( UiLanguageNames.SimplifiedChinese );
            await SettingsWindowTests.With( async ( window, document, _ ) =>
            {
                window.FontFamily = new FontFamily( FixtureFamily );
                window.Title = "语言设置";
                var save = AboutWindowTests.Find<Button>( window, EditorNames.Save );
                save.Content = "设置";
                using var layout = new TextLayout( "语言设置", new Typeface( window.FontFamily ), 18, Brushes.White );
                var runs = layout.TextLines
                    .SelectMany( line => line.TextRuns )
                    .OfType<ShapedTextRun>( )
                    .ToArray( );
                Assert.NotEmpty( runs );
                Assert.All( runs, run =>
                {
                    Assert.Equal( "Noto Sans CJK SC", run.GlyphRun.GlyphTypeface.FamilyName );
                    ChineseFontFixture.AssertCatalogueTypeface( run.GlyphRun.GlyphTypeface );
                    Assert.All( run.GlyphRun.GlyphInfos, glyph => Assert.NotEqual( ( ushort ) 0, glyph.GlyphIndex ) );
                } );

                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
                var name = AboutWindowTests.Find<TextBox>( window, "profile_0_name" );
                name.BringIntoView( );
                window.UpdateLayout( );
                var position = name.TranslatePoint( new Point( name.Bounds.Width / 2, name.Bounds.Height / 2 ), window )!.Value;
                window.MouseDown( position, Avalonia.Input.MouseButton.Left );
                window.MouseUp( position, Avalonia.Input.MouseButton.Left );
                name.SelectAll( );
                window.KeyTextInput( "语言设置" );
                Assert.Equal( "语言设置", document.Config.RenderProfiles.Profiles[0].Name );
                name.ContextFlyout!.ShowAt( name );
                var menu = Assert.IsType<MenuFlyout>( name.ContextFlyout );
                Assert.Equal( ["Cut", "Copy", "Paste"], menu.Items.OfType<MenuItem>( ).Select( item => item.Header?.ToString( ) ) );
                menu.Hide( );
                AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
                using var frame = window.CaptureRenderedFrame( );
                Assert.NotNull( frame );
                Assert.True( frame.PixelSize.Width > 0 );
                AboutScreenshotTests.Save( frame, "interface-language-spike", 1 );
                await Task.CompletedTask;
            }, section: "renderProfiles" );
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
