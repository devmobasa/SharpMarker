using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Widgets;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PaletteStepPaintingTests
{
    [Theory]
    [InlineData( 360, false, 1 )]
    [InlineData( 360, true, 1 )]
    [InlineData( 120, false, 3 )]
    public void NarrowOutputsShowTheWaitingInstructionsAndBackHint( int outputWidth, bool chinese, int minimumLines )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false } };
        var size = new Size2( outputWidth, 600 );
        var app = new InteractionController( config, new ManualTimeProvider( ), text, size, uiText: ui );

        app.Execute( CommandNames.InspectShortcut );
        var footer = Assert.Single( app.Build( ), node => node.Key.Owner == "palette:hint" );
        var visual = Assert.IsType<WidgetVisual>( footer.Payload );
        var split = ( int ) (footer.Bounds.Bottom - PanelGrid.FooterHeight);
        using var bitmap = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, [footer], app.State.Viewport );

        Assert.Equal( ui.CommandPanel.CompositorShortcutHint, visual.Detail );
        Assert.Equal( ui.CommandPanel.BackKey, visual.Label );
        var width = footer.Bounds.Width - 2 * PanelGrid.FooterTextInset;
        var style = new TextStyle( SharpMarker.Domain.FontNames.Sans, PanelGrid.HintFontSize );
        var prompt = text.Layout( visual.Detail!, style, width, ui.Language );
        var available = footer.Bounds.Height - PanelGrid.FooterHeight;
        Assert.True( prompt.Lines.Length >= minimumLines );
        Assert.Equal( MathF.Ceiling( prompt.Size.Height ), available, precision: 3 );
        Assert.True( text.Layout( visual.Label, style, null, ui.Language ).Size.Width <= width );
        var top = ( int ) footer.Bounds.Top;
        var lastLineTop = ( int ) MathF.Floor( split - prompt.Size.Height / prompt.Lines.Length );
        AssertHintInk( bitmap, top + 1, (top + split) / 2 );
        AssertHintInk( bitmap, lastLineTop, split );
        AssertHintInk( bitmap, split + 1, ( int ) footer.Bounds.Bottom );
    }

    private static void AssertHintInk( SKBitmap bitmap, int top, int bottom )
    {
        using var band = new SKBitmap( );
        Assert.True( bitmap.ExtractSubset( band, new( 0, top, bitmap.Width, bottom ) ) );
        Assert.Contains( band.Pixels, pixel => pixel.Alpha > 0 );
    }

    [Theory]
    [InlineData( false, 1 )]
    [InlineData( false, 2 )]
    [InlineData( true, 1 )]
    [InlineData( true, 2 )]
    [Trait( "Category", "Linux" )]
    public void ChipsPreviewsAndCreateRowsHaveStablePixelsInBothLanguages( bool chinese, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Toolbar = new( ) { IdleFade = false } };
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( 800, 600 ), uiText: ui );
        using var composer = FrameComposer.ForController( app, _ => null, stop: TestContext.Current.CancellationToken );
        using var actual = new SKBitmap( 800 * scale, 600 * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Execute( CommandNames.EnterRectangleMode );
        app.Handle( new PointerButton( 0, new( 50, 400 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 0, new( 250, 520 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 0, new( 250, 520 ), MouseButton.Left, false, Modifiers.None ) );
        app.Execute( CommandNames.EnterSelectMode );
        app.Handle( new PointerButton( 0, new( 100, 450 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( 0, new( 100, 450 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( app.State.Selection );
        app.Execute( PaletteCommandNames.Colour );
        Paint( "chip" );
        app.Handle( new KeyEvent( 0, KeyCode.End, "", true, false, Modifiers.None ) );
        Assert.NotNull( app.State.Preview );
        Paint( "preview" );
        app.Handle( new TextCommit( 0, "#FF8800", 0, 0 ) );
        Paint( "create" );

        void Paint( string state )
        {
            var frame = app.Build( );
            Assert.Contains( frame, node => node.Key.Owner == "palette:chip" );
            composer.Render( actual, frame, app.State.Viewport, scale );
            GoldenTests.Compare( $"palette-step-{ui.Language}-{state}-{scale}.png", actual );
        }
    }

    [Fact]
    public void AColourPreviewChangesRealDrawingPixelsAndEscapeRestoresThem( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var s = Scenario.Start( new( ) { Overlay = new( ) { AnimatePalette = false } } )

                .Command( CommandNames.ToggleWhiteboard )
                .Command( CommandNames.EnterRectangleMode )

                .Press( 50, 400 )
                .Move( 250, 520 )
                .Release( )
                .Command( CommandNames.EnterSelectMode )
                .Press( 100, 450 )
                .Release( );
        using var composer = new FrameComposer( text );
        using var pixels = new SKBitmap( 800, 600 );
        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport );
        var original = pixels.GetPixel( 80, 400 );
        s
            .Command( PaletteCommandNames.Colour )
            .Key( TestKeys.End );

        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport );
        Assert.NotEqual( original, pixels.GetPixel( 80, 400 ) );
        s.Key( TestKeys.Escape );
        composer.Render( pixels, s.App.Build( ), s.App.State.Viewport );
        Assert.Equal( original, pixels.GetPixel( 80, 400 ) );
    }
}
