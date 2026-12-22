using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Halos over a redaction are decided by the redaction's fill, not by the picture it hides: a halo that followed the hidden picture would
/// trace it, and would be missing where dark ink crosses a black fill over a light picture.
/// </summary>
public sealed class RedactionHaloTests
{
    private static readonly SKColor Light = SKColors.White;

    private static readonly Rect2 Hidden = new( 60, 60, 340, 240 );

    public enum Mark
    {
        Stroke, PressureStroke, Text
    }

    [Theory]
    [InlineData( Mark.Stroke, RedactionMode.Secure )]
    [InlineData( Mark.Stroke, RedactionMode.BlackOut )]
    [InlineData( Mark.PressureStroke, RedactionMode.Secure )]
    [InlineData( Mark.PressureStroke, RedactionMode.BlackOut )]
    [InlineData( Mark.Text, RedactionMode.Secure )]
    [InlineData( Mark.Text, RedactionMode.BlackOut )]
    public void AHaloOverARedactionDoesNotFollowWhatItHides( Mark mark, RedactionMode mode )
    {
        ImmutableArray<Shape> shapes = [Redaction( mode ), Shape( mark )];

        using var light = Paint( shapes, Light );
        using var dark = Paint( shapes, SKColors.Black );

        Assert.True( light.Bytes.AsSpan( ).SequenceEqual( dark.Bytes ), "The halo changed with the hidden picture" );
    }

    /// <summary>The hidden picture is light, and dark ink on it would need no halo.</summary>
    [Theory]
    [InlineData( Mark.Stroke, RedactionMode.Secure )]
    [InlineData( Mark.Stroke, RedactionMode.BlackOut )]
    [InlineData( Mark.PressureStroke, RedactionMode.Secure )]
    [InlineData( Mark.PressureStroke, RedactionMode.BlackOut )]
    [InlineData( Mark.Text, RedactionMode.Secure )]
    [InlineData( Mark.Text, RedactionMode.BlackOut )]
    public void DarkInkOverADarkFillHasAHalo( Mark mark, RedactionMode mode )
    {
        using var pixels = Paint( [Redaction( mode ), Shape( mark )], Light );

        Assert.True( LightPixels( pixels ) > 100, "No halo round dark ink over a dark fill" );
    }

    /// <summary>How many pixels well inside the redaction are light, as only a halo there is.</summary>
    private static int LightPixels( SKBitmap pixels )
    {
        var count = 0;
        for ( var y = 70; y < 230; y++ )
        {
            for ( var x = 70; x < 330; x++ )
            {
                if ( pixels.GetPixel( x, y ).Green > 150 )
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static Shape Shape( Mark mark ) => mark switch
    {
        Mark.Stroke => RedactedShapes.Stroke( new( 90, 90 ), new( 310, 200 ), RedactedShapes.Dark ),
        Mark.PressureStroke => RedactedShapes.PressureStroke( new( 90, 90 ), new( 310, 200 ), RedactedShapes.Dark ),
        _ => RedactedShapes.Text( new( 100, 120 ), "Over the fill", RedactedShapes.Dark )
    };

    private static SKBitmap Paint( ImmutableArray<Shape> shapes, SKColor hidden )
    {
        var png = ScenePngBuilder.Image( RedactedPage.Width, RedactedPage.Height, PngColor.Rgb, ( x, y ) => Hidden.Contains( new( x, y ) ) ? hidden : Light );
        var viewport = new Viewport( new( RedactedPage.Width, RedactedPage.Height ) ) { Frozen = new( RedactedPage.Picture, true ) };
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png, colors: ( ) => RedactedPage.Halos );
        var pixels = ComposerTests.Target( );
        composer.Render( pixels, ComposerTests.Frame( shapes, backdrop: Backdrop.Live ), viewport );

        return pixels;
    }

    private static RedactionShape Redaction( RedactionMode mode ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 40, 40 ), 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Redaction ),
        Area = new( RedactionAreaKind.Rectangle, new( 320, 220 ) ),
        Mode = mode
    };
}
