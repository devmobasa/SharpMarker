using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using SkiaSharp;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Rendering.Tests;

public sealed partial class SimplifiedChineseChromeTests
{
    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void EveryToolbarLayoutDisplayAndPopupFitsTheSelectedLanguage( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SKBitmap( ( int ) (LocalNames.Width * scale), ( int ) (LocalNames.Height * scale) );
        var errors = new HashSet<string>( StringComparer.Ordinal );
        var audit = new ChromeAudit( text, composer, target, scale, errors, _exportNames, LocalImages.ToolbarScenario );
        foreach ( var layout in Enum.GetValues<ToolbarLayout>( ) )
        {
            foreach ( var display in Enum.GetValues<ToolbarDisplay>( ) )
            {
                foreach ( var icons in new[] { false, true } )
                {
                    var toolbar = new ToolbarConfig { Layout = layout, Display = display, UseIcons = icons, ShortcutHints = true, IdleFade = false };
                    var english = Toolbar( text, UiText.English, toolbar );
                    var chinese = Toolbar( text, UiText.SimplifiedChinese, toolbar );
                    var name = "toolbar-" + layout + "-" + display + (icons ? "-icons" : "-labels");
                    if ( display == ToolbarDisplay.Hidden )
                    {
                        Assert.DoesNotContain( chinese.Build( ), node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) );
                        PaintAndCompare( audit, english, chinese, name, TestNodeNames.Status );
                    }
                    else
                    {
                        PaintAndCompare( audit, english, chinese, name, TestNodeNames.Toolbar );
                    }
                }
            }
        }

        string[] panes =
        [
            TokenNames.Overflow, TokenNames.Style, TokenNames.Layout, TokenNames.Customize, TokenNames.Presets, TokenNames.Palette, TokenNames.Tools,
            TokenNames.Canvas, TokenNames.Session, TokenNames.Settings, "status-bar"
        ];
        foreach ( var pane in panes )
        {
            var english = Start( text, UiText.English );
            var chinese = Start( text, UiText.SimplifiedChinese );
            var anchor = new Rect2( 300, 100, 350, 130 );
            english.OpenToolbarMenu( pane, anchor );
            chinese.OpenToolbarMenu( pane, anchor );
            PaintAndCompare( audit, english, chinese, "popup-" + pane, TestNodeNames.ToolbarPopup );
        }

        Assert.True( errors.Count == 0, string.Join( Environment.NewLine, errors.Order( ) ) );
    }

    private static InteractionController Toolbar( SkiaTextLayoutEngine text, UiText uiText, ToolbarConfig toolbar )
    {
        var app = new InteractionController( Scenario.StillToolbar( new( ) { Toolbar = toolbar } ), new ManualTimeProvider( ),
            text, new( LocalNames.Width, LocalNames.Height ), uiText: uiText );
        app.Execute( CommandNames.EnterArrowMode );

        return app;
    }
}
