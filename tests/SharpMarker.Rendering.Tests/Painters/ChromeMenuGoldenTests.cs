using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Every chrome menu in both shipped languages at the two integer device scales, through the real input router.</summary>
[Trait( "Category", "Linux" )]
public sealed class ChromeMenuGoldenTests
{
    private const int Width = 1200;

    private const int Height = 900;

    private const int ReviewMargin = 12;

    public static TheoryData<string, bool, int> Cases
    {
        get
        {
            var cases = new TheoryData<string, bool, int>( );
            foreach ( var menu in new[] { "zoom-pill", "status", TestNodeNames.ToolbarGrip, TestNodeNames.ToolbarPen, "board-badge", "input-hud:0" } )
            {
                foreach ( var chinese in new[] { false, true } )
                {
                    cases.Add( menu, chinese, 1 );
                    cases.Add( menu, chinese, 2 );
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void ChromeMenusHaveStablePixels( string owner, bool chinese, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        var config = new AppConfig
        {
            Overlay = new( ) { FloatingBadgeAlways = true, ControlsDodge = false },
            InputHud = new( ) { Enabled = true },
            Ui = new( ) { ReducedMotion = ReducedMotion.On }
        };
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ), uiText: ui );
        app.Execute( CommandNames.EnterPenMode );
        app.Handle( new KeyEvent( 0, KeyCode.A, "a", true, false, Modifiers.None ) );
        var anchor = app.Build( ).Single( node => node.Key.Owner == owner ).Bounds.Center;
        app.Handle( new PointerButton( 1, anchor, MouseButton.Right, true, Modifiers.None ) );
        app.Handle( new PointerButton( 2, anchor, MouseButton.Right, false, Modifiers.None ) );
        var nodes = app.Build( );
        Assert.Contains( nodes, node => node.Key.Owner == "toolbar-popup:title" );
        using var bitmap = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, scale );
        var name = owner.Replace( ':', '-' ) + (chinese ? "-zh-" : "-en-") + scale + ".png";
        var bounds = nodes.Single( node => node.Key.Owner == "toolbar-popup:panel" ).Bounds.Inflate( ReviewMargin );
        var crop = new SKRectI( Math.Max( 0, ( int ) (bounds.Left * scale) ), Math.Max( 0, ( int ) (bounds.Top * scale) ),
            Math.Min( bitmap.Width, ( int ) (bounds.Right * scale) ), Math.Min( bitmap.Height, ( int ) (bounds.Bottom * scale) ) );
        using var subset = new SKBitmap( );
        Assert.True( bitmap.ExtractSubset( subset, crop ) );
        using var menu = subset.Copy( );
        GoldenTests.Compare( "chrome-menu-" + name, menu );
    }
}
