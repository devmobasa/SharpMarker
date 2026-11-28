using SharpMarker.Config;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class GoldenTests
{
    [Theory]
    [InlineData( "recorder", false, 1 )]
    [InlineData( "recorder", false, 2 )]
    [InlineData( "recorder", true, 1 )]
    [InlineData( "recorder", true, 2 )]
    [InlineData( "badge", false, 1 )]
    [InlineData( "badge", false, 2 )]
    [InlineData( "badge", true, 1 )]
    [InlineData( "badge", true, 2 )]
    [InlineData( "drag-help", false, 1 )]
    [InlineData( "drag-help", false, 2 )]
    [InlineData( "drag-help", true, 1 )]
    [InlineData( "drag-help", true, 2 )]
    [InlineData( "full-help", false, 1 )]
    [InlineData( "full-help", false, 2 )]
    [InlineData( "full-help", true, 1 )]
    [InlineData( "full-help", true, 2 )]
    public void DragShortcutsHaveStablePixelsInBothLanguages( string state, bool chinese, int scale )
    {
        const int width = 1280;
        const int height = 800;
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        var config = Scenario.StillToolbar( );
        config = config with
        {
            Ui = config.Ui with { ReducedMotion = ReducedMotion.On },
            Drawing = config.Drawing with { DragTools = new( ) { Left = new( ) { CtrlShiftDragColor = "#17b879" } } }
        };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( width, height ), uiText: ui );
        PrepareDragState( app, state, ui );
        var frame = app.Build( );
        Assert.Contains( frame, node => state == "badge" ? node.Key.Owner == "drag-tool:badge" : node.Key.Layer == NodeLayer.Overlay );
        using var bitmap = new SKBitmap( width * scale, height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, frame, new( new( width, height ) ), scale );
        Compare( $"drag-{state}-{(chinese ? "zh" : "en")}-{scale}.png", bitmap );
    }

    private static void PrepareDragState( InteractionController app, string state, UiText ui )
    {
        if ( state == "badge" )
        {
            app.Handle( new PointerMoved( 0, new( 600, 420 ), PointerButtons.None, Modifiers.Ctrl | Modifiers.Shift ) );

            return;
        }

        if ( state is "drag-help" or "full-help" )
        {
            app.Execute( state == "full-help" ? CommandNames.ToggleHelp : CommandNames.ToggleQuickHelp );

            return;
        }

        app.Execute( CommandNames.OpenCommandPalette );
        app.Handle( new TextCommit( 0, ui.Commands.Entries[new( CommandIds.ToolArrow )].Label, 0, 0 ) );
        app.Handle( new KeyEvent( 0, KeyCode.E, "", true, false, Modifiers.Ctrl ) );
    }
}
