using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class InputHudPaintingTests
{
    private const int OutputWidth = 800;

    private const int OutputHeight = 600;

    private const int WarmupPaints = 100;

    private const int MeasuredPaints = 200;

    private const int MinimumTextChannel = 200;

    [Theory]
    [InlineData( 1f )]
    [InlineData( 2f )]
    [InlineData( 5f / 3f )]
    public void AFontSizeReloadGrowsThePaintedTextAndTheConfiguredFadeChangesItsAlpha( float scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( ( int ) MathF.Ceiling( OutputWidth * scale ), ( int ) MathF.Ceiling( OutputHeight * scale ) );
        using var canvas = new SKCanvas( pixels );
        canvas.Scale( scale );
        var config = Scenario.StillToolbar( new AppConfig { InputHud = new( ) { Enabled = true, FontSize = 12 } } );
        var time = new ManualTimeProvider( );
        var app = Start( config, time, text );
        canvas.Clear( );
        painter.Paint( canvas, Chip( app ) );
        var small = InkHeight( pixels );

        app.ApplyConfiguration( config with { InputHud = config.InputHud with { FontSize = 48, FadeMs = 1000 } } );
        canvas.Clear( );
        painter.Paint( canvas, Chip( app ) );
        var large = InkHeight( pixels );
        Assert.True( small > 0 && large > small * 2, $"Text did not grow: {small} to {large}" );

        time.Advance( TimeSpan.FromMilliseconds( 2100 ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
        canvas.Clear( );
        var fading = Chip( app );
        painter.Paint( canvas, fading );
        var center = fading.Bounds.Center;
        Assert.InRange( pixels.GetPixel( ( int ) (center.X * scale), ( int ) (center.Y * scale) ).Alpha, ( byte ) 126, ( byte ) 129 );
    }

    [Theory]
    [InlineData( 6 )]
    [InlineData( 13 )]
    [InlineData( 72 )]
    public void RepaintingAWarmedHudChipDoesNotAllocate( float size )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        using var pixels = new SKBitmap( OutputWidth, OutputHeight );
        using var canvas = new SKCanvas( pixels );
        var config = new AppConfig { InputHud = new( ) { Enabled = true, FontSize = size } };
        var app = Start( config, new ManualTimeProvider( ), text );
        var chip = Chip( app );
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            painter.Paint( canvas, chip );
        }

        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                painter.Paint( canvas, chip );
            }
        } );

        Assert.Equal( 0, bytes );
    }

    private static DisplayNode Chip( InteractionController app ) =>
        Assert.Single( app.Build( ).Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ) );

    private static InteractionController Start( AppConfig config, ManualTimeProvider time, SkiaTextLayoutEngine text )
    {
        var app = new InteractionController( config, time, text, new( OutputWidth, OutputHeight ) );
        app.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.F12, "", true, false, Modifiers.None ) );

        return app;
    }

    /// <summary>Only near-white glyph pixels count; the dark chip background cannot stand in for a larger label.</summary>
    private static int InkHeight( SKBitmap pixels )
    {
        var top = pixels.Height;
        var bottom = -1;
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = 0; x < pixels.Width; x++ )
            {
                if ( pixels.GetPixel( x, y ) is { Red: > MinimumTextChannel, Green: > MinimumTextChannel, Blue: > MinimumTextChannel } )
                {
                    top = Math.Min( top, y );
                    bottom = Math.Max( bottom, y );
                }
            }
        }

        return Math.Max( 0, bottom - top + 1 );
    }
}
