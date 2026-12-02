using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class MotionLookGoldenTests
{
    public static TheoryData<string, string, int> ChromeMotionCases
    {
        get
        {
            var cases = new TheoryData<string, string, int>( );
            foreach ( var state in new[] { "panel-opening", "panel-closing", "page-drag", "toolbar-layout" } )
            {
                foreach ( var language in new[] { UiLanguageNames.English, UiLanguageNames.SimplifiedChinese } )
                {
                    cases.Add( state, language, 1 );
                    cases.Add( state, language, 2 );
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( ChromeMotionCases ) )]
    [Trait( "Category", "Linux" )]
    public void MovingChromeHasStablePixelsAtBothScalesAndInBothLanguages( string state, string language, int scale )
    {
        var words = TestLanguages.TextFor( language );
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( 1280, 900 ), uiText: words );
        if ( state == "toolbar-layout" )
        {
            _ = s.App.Build( );
            s.Command( CommandNames.ToolbarLayoutSimple );
        }
        else
        {
            ArrangePanelMotion( s, state );
        }

        s.Advance( 75 );
        Assert.True( s.App.IsTransitioning );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = new SKBitmap( 1280 * scale, 900 * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, s.App.Build( ), s.App.State.Viewport, scale );
        GoldenTests.Compare( $"motion-{state}-{language}-{scale}.png", actual );
    }

    private static void ArrangePanelMotion( Scenario s, string state )
    {
        s.Command( CommandNames.NewScene ).Command( CommandNames.ToggleSceneList );
        if ( state == "panel-opening" )
        {
            return;
        }

        s.Advance( 150 );
        if ( state == "panel-closing" )
        {
            _ = s.App.Build( );
            s.Key( TestKeys.Escape );

            return;
        }

        var nodes = s.App.Build( );
        var first = nodes.Single( node => node.Key.Owner == TestNodeNames.BoardsCard && node.Key.Local == 0 ).Bounds.Center;
        var second = nodes.Single( node => node.Key.Owner == TestNodeNames.BoardsCard && node.Key.Local == 1 ).Bounds;
        s.Press( first.X, first.Y ).Move( second.Left + 2, second.Center.Y, Modifiers.Alt );
    }
}
