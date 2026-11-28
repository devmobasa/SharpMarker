using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The stamps' vector marks, drawn on a 24 unit square centred on the shape's origin, so every output and machine draws them alike.</summary>
internal static class StampGlyphPaths
{
    /// <summary>The widest a stamp's line draws, as a share of its size, so a thick pen never fills the mark in.</summary>
    internal const float MaximumStrokeShare = 0.2f;

    private const float Grid = 24;

    private const float Middle = Grid / 2;

    private const float StarOuterRadius = 10;

    private const float StarInnerRadius = 4.2f;

    private const int StarPoints = 5;

    /// <summary>How far a dot's line runs: long enough for its round caps to draw.</summary>
    private const float Dot = 0.01f;

    internal static void Add( SKPathBuilder builder, StampGlyph glyph, float size )
    {
        var pen = new Pen( builder, size / Grid );
        switch ( glyph )
        {
            case StampGlyph.Check:
                pen.Line( 4.5f, 12.5f, 9.7f, 17.7f );
                pen.To( 19.5f, 6.5f );

                break;
            case StampGlyph.Cross:
                pen.Line( 5.5f, 5.5f, 18.5f, 18.5f );
                pen.Line( 18.5f, 5.5f, 5.5f, 18.5f );

                break;
            case StampGlyph.Question:
                AddQuestion( pen );

                break;
            case StampGlyph.Exclamation:
                pen.Line( 12, 4, 12, 14.5f );
                pen.Line( 12, 19.6f, 12, 19.6f + Dot );

                break;
            case StampGlyph.Star:
                AddStar( pen );

                break;
            case StampGlyph.Heart:
                AddHeart( pen );

                break;
            case StampGlyph.ThumbUp:
                AddThumb( pen );

                break;
            default:
                AddFlag( pen );

                break;
        }
    }

    private static void AddQuestion( Pen pen )
    {
        pen.Move( 7.6f, 8.6f );
        pen.Curve( 7.6f, 5.8f, 9.6f, 4, 12.1f, 4 );
        pen.Curve( 14.7f, 4, 16.6f, 5.7f, 16.6f, 8.2f );
        pen.Curve( 16.6f, 10.3f, 15.2f, 11.4f, 13.9f, 12.4f );
        pen.Curve( 12.7f, 13.3f, 12.1f, 14.1f, 12.1f, 15.3f );
        pen.Line( 12.1f, 19.6f, 12.1f, 19.6f + Dot );
    }

    private static void AddStar( Pen pen )
    {
        for ( var point = 0; point < StarPoints * 2; point++ )
        {
            var radius = point % 2 == 0 ? StarOuterRadius : StarInnerRadius;
            var angle = -MathF.PI / 2 + point * MathF.PI / StarPoints;
            var x = Middle + radius * MathF.Cos( angle );
            var y = Middle + 0.6f + radius * MathF.Sin( angle );
            if ( point == 0 )
            {
                pen.Move( x, y );
            }
            else
            {
                pen.To( x, y );
            }
        }

        pen.Close( );
    }

    private static void AddHeart( Pen pen )
    {
        pen.Move( 12, 20.5f );
        pen.Curve( 5.2f, 15.6f, 2.8f, 11.8f, 2.8f, 8.6f );
        pen.Curve( 2.8f, 5.7f, 5.1f, 3.8f, 7.5f, 3.8f );
        pen.Curve( 9.4f, 3.8f, 11, 4.8f, 12, 6.7f );
        pen.Curve( 13, 4.8f, 14.6f, 3.8f, 16.5f, 3.8f );
        pen.Curve( 18.9f, 3.8f, 21.2f, 5.7f, 21.2f, 8.6f );
        pen.Curve( 21.2f, 11.8f, 18.8f, 15.6f, 12, 20.5f );
        pen.Close( );
    }

    private static void AddThumb( Pen pen )
    {
        pen.Move( 3.5f, 11 );
        pen.To( 7, 11 );
        pen.To( 7, 20.5f );
        pen.To( 3.5f, 20.5f );
        pen.Close( );
        pen.Move( 7, 11 );
        pen.To( 11, 3.5f );
        pen.Curve( 12.6f, 3.5f, 13.8f, 4.7f, 13.8f, 6.3f );
        pen.To( 13.8f, 9.5f );
        pen.To( 18.8f, 9.5f );
        pen.Curve( 20, 9.5f, 20.9f, 10.6f, 20.6f, 11.8f );
        pen.To( 19, 18.9f );
        pen.Curve( 18.8f, 19.9f, 18, 20.5f, 17.1f, 20.5f );
        pen.To( 7, 20.5f );
    }

    private static void AddFlag( Pen pen )
    {
        pen.Line( 5.5f, 3.5f, 5.5f, 20.5f );
        pen.Move( 5.5f, 4.6f );
        pen.Curve( 8.5f, 3, 10.6f, 6, 13.6f, 5 );
        pen.Curve( 15.6f, 4.3f, 17.2f, 4, 19, 4.6f );
        pen.To( 19, 13.2f );
        pen.Curve( 16, 12.2f, 14.5f, 13.7f, 12, 14.2f );
        pen.Curve( 10, 14.6f, 8, 13, 5.5f, 13.6f );
    }

    /// <summary>Draws in grid units; the builder gets them around the shape's origin at its size.</summary>
    private readonly struct Pen( SKPathBuilder builder, float scale )
    {
        private static float Centred( float value, float scale ) => (value - Middle) * scale;

        internal void Move( float x, float y ) => builder.MoveTo( Centred( x, scale ), Centred( y, scale ) );

        internal void To( float x, float y ) => builder.LineTo( Centred( x, scale ), Centred( y, scale ) );

        internal void Line( float fromX, float fromY, float toX, float toY )
        {
            Move( fromX, fromY );
            To( toX, toY );
        }

        internal void Curve( float firstX, float firstY, float secondX, float secondY, float x, float y ) => builder.CubicTo( Centred( firstX, scale ),
            Centred( firstY, scale ), Centred( secondX, scale ), Centred( secondY, scale ), Centred( x, scale ), Centred( y, scale ) );

        internal void Close( ) => builder.Close( );
    }
}
