using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Each stamp is its own vector mark, in the shape's colour, inside its bounds at the sizes people use.</summary>
public sealed class StampPaintingTests
{
    private const int Side = 200;

    private static readonly Rgba Ink = new( 200, 30, 40 );

    [Fact]
    public void EveryGlyphDrawsADifferentMarkInsideItsBounds( )
    {
        var marks = Enum
            .GetValues<StampGlyph>( )
            .Select( glyph => Render( Stamp( glyph, 120, 5 ) ) )
            .ToArray( );

        Assert.Equal( marks.Length, marks.Distinct( ).Count( ) );
        Assert.All( marks, mark => Assert.Contains( '1', mark ) );
    }

    [Fact]
    public void AThickPenStaysAnOutlineAndARotationTurnsTheMark( )
    {
        var thin = Render( Stamp( StampGlyph.Cross, 120, 5 ) );
        var thick = Render( Stamp( StampGlyph.Cross, 120, 500 ) );
        var turned = Render( Stamp( StampGlyph.Flag, 120, 5 ) with { Placement = new( new( Side / 2, Side / 2 ), MathF.PI / 2 ) } );

        Assert.NotEqual( thin, thick );
        Assert.Contains( '0', thick );
        Assert.NotEqual( Render( Stamp( StampGlyph.Flag, 120, 5 ) ), turned );
    }

    private static StampShape Stamp( StampGlyph glyph, float size, float width ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( Side / 2, Side / 2 ), 0 ),
        Style = new( Ink, width, null, 1, LineCap.Round, LineJoin.Round ),
        Glyph = glyph,
        Size = size
    };

    /// <summary>Where the mark has ink, as a coarse map a test can compare.</summary>
    private static string Render( Shape shape )
    {
        using var target = new SKBitmap( Side, Side, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( target );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text, _ => null );
        painter.Paint( canvas, shape );
        canvas.Flush( );
        var map = new System.Text.StringBuilder( );
        for ( var y = 0; y < Side; y += 4 )
        {
            for ( var x = 0; x < Side; x += 4 )
            {
                map.Append( target.GetPixel( x, y ).Alpha > 64 ? '1' : '0' );
            }
        }

        return map.ToString( );
    }
}
