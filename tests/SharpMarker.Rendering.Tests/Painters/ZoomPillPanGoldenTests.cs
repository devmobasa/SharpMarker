using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The pill keeps its existing style and order, with localized tooltip text and disabled arrows at a desktop edge.</summary>
[Trait( "Category", "Linux" )]
public sealed class ZoomPillPanGoldenTests
{
    private const int Width = 1000;

    private const int Height = 400;

    private const int ReviewMargin = 12;

    [Theory]
    [InlineData( false, 1, false )]
    [InlineData( false, 2, false )]
    [InlineData( true, 1, false )]
    [InlineData( true, 2, false )]
    [InlineData( false, 1, true )]
    [InlineData( false, 2, true )]
    [InlineData( true, 1, true )]
    [InlineData( true, 2, true )]
    public void PanPillAndItsTooltipHaveStablePixels( bool chinese, int scale, bool desktop )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        var time = new ManualTimeProvider( );
        var config = new AppConfig
        {
            Toolbar = new( ) { Visible = false },
            Overlay = new( ) { ControlsDodge = false },
            Touch = new( ) { FingerDrawing = FingerDrawing.Never },
            Ui = new( ) { ReducedMotion = ReducedMotion.On }
        };
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var app = new InteractionController( config, time, text, new( Width, Height ), uiText: ui );
        if ( desktop )
        {
            var capture = app.Execute( CommandNames.ZoomIn ).Effects
                .OfType<CaptureBackground>( )
                .Single( );
            var pixels = new FrozenBackground( new( new string( 'a', 64 ) ), true );
            var captured = new FrozenCaptured( app.State.Scene.Id, pixels, new byte[] { 1 } );
            app.Handle( new Completed( time.GetTimestamp( ), capture.Operation, OperationCompletion.Of( captured ) ) );
        }
        else
        {
            app.Execute( CommandNames.ToggleWhiteboard );
        }

        TouchCanvas( app, time );
        var hit = app
            .Build( )
            .Single( node => node.Key.Owner == "zoom-pill:move-left" ).Bounds.Center;
        if ( desktop )
        {
            app.Handle( new PointerButton( time.GetTimestamp( ), hit, MouseButton.Left, true, Modifiers.None ) );
            app.Handle( new PointerButton( time.GetTimestamp( ), hit, MouseButton.Left, false, Modifiers.None ) );
        }

        app.Handle( new PointerMoved( time.GetTimestamp( ), hit, PointerButtons.None, Modifiers.None ) );
        time.Advance( TimeSpan.FromMilliseconds( 250 ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        var nodes = app.Build( );
        Assert.Equal( 4, nodes.Count( node => node.Key.Owner.StartsWith( "zoom-pill:move-", StringComparison.Ordinal ) ) );
        Assert.Contains( nodes, node => node.Key.Owner == "zoom-pill:pan-tooltip" );
        var name = "pan-pill-" + (desktop ? "desktop-" : "board-") + (chinese ? "zh-" : "en-") + scale + ".png";
        RenderPill( app, composer, scale, name );
    }

    [Fact]
    public void MouseOnlyBoardRetainsTheOriginalPill( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var config = new AppConfig { Toolbar = new( ) { Visible = false }, Overlay = new( ) { ControlsDodge = false } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( Width, Height ) );
        app.Execute( CommandNames.ToggleWhiteboard );
        Assert.DoesNotContain( app.Build( ), node => node.Key.Owner.StartsWith( "zoom-pill:move-", StringComparison.Ordinal ) );
        RenderPill( app, composer, 1, "pan-pill-mouse-board-en-1.png" );
    }

    private static void TouchCanvas( InteractionController app, ManualTimeProvider time )
    {
        var now = time.GetTimestamp( );
        var point = new Point2( Width / 2, Height / 2 );
        app.Handle( new TouchFrame( now, 1, 0, [new( 1, 42, point, TouchPhase.Down, now, 0 )], Modifiers.None, false ) );
        app.Handle( new TouchFrame( now, 1, 0, [new( 1, 42, point, TouchPhase.Up, now, 0 )], Modifiers.None, false ) );
    }

    private static void RenderPill( InteractionController app, FrameComposer composer, int scale, string name )
    {
        var nodes = app.Build( );
        var controls = nodes
            .Where( node => node.Key.Owner.StartsWith( "zoom-pill", StringComparison.Ordinal ) )
            .ToArray( );
        using var bitmap = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, app.State.Viewport, scale );
        var bounds = controls
            .Select( node => node.Bounds )
            .Aggregate( ( a, b ) => a.Union( b ) )
            .Inflate( ReviewMargin );
        var crop = new SKRectI( Math.Max( 0, ( int ) (bounds.Left * scale) ), Math.Max( 0, ( int ) (bounds.Top * scale) ),
            Math.Min( bitmap.Width, ( int ) (bounds.Right * scale) ), Math.Min( bitmap.Height, ( int ) (bounds.Bottom * scale) ) );
        using var subset = new SKBitmap( );
        Assert.True( bitmap.ExtractSubset( subset, crop ) );
        using var pill = subset.Copy( );
        GoldenTests.Compare( name, pill );
    }
}
