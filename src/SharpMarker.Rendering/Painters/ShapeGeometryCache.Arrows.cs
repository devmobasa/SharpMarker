using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ShapeGeometryCache
{
    // Head angles are at least 5°, so a wing mitre reaches at most 1 / sin 5° ≈ 11.5 half-widths and always lands on the tip.
    private const float ArrowMiterLimit = 12;

    /// <summary>
    /// Builds every arrow as one filled outline, so translucent colours show no seams. Open heads stroke their wings inside
    /// the outer edges with a mitred point on the tip. Pointy darts and shafts are filled polygons. Each shaft ends inside its head.
    /// </summary>
    private static SKPath ArrowOutline( ArrowShape arrow )
    {
        var shaft = ArrowHeadGeometry.Shaft( arrow );
        var outline = arrow.ArrowStyle == ArrowStyle.Pointy ? TaperedShaft( arrow, shaft ) : StrokedShaft( arrow, shaft );
        foreach ( var head in ( ReadOnlySpan<ArrowHead?> ) [ArrowHeadGeometry.EndHead( arrow ), ArrowHeadGeometry.StartHead( arrow )] )
        {
            if ( head is not { } visible )
            {
                continue;
            }

            using var part = visible.Open ? OpenHead( arrow, visible ) : Polygon( visible.Tip, visible.Right, visible.Inner, visible.Left );
            outline = Union( outline, part );
        }

        return outline;
    }

    private static SKPath TaperedShaft( ArrowShape arrow, ArrowShaft shaft )
    {
        var direction = shaft.End - shaft.Start;
        var length = direction.Length;
        if ( !(length > 0) )
        {
            return StrokedShaft( arrow, shaft );
        }

        var normal = new Vector2( -direction.Y, direction.X ) * (1 / length);

        return Polygon( shaft.Start + normal * shaft.StartHalfWidth, shaft.End + normal * shaft.EndHalfWidth, shaft.End + normal * -shaft.EndHalfWidth,
            shaft.Start + normal * -shaft.StartHalfWidth );
    }

    private static SKPath StrokedShaft( ArrowShape arrow, ArrowShaft shaft )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( RenderPrimitives.Point( shaft.Start ) );
        if ( shaft.Curved )
        {
            builder.QuadTo( RenderPrimitives.Point( shaft.Control ), RenderPrimitives.Point( shaft.End ) );
        }
        else
        {
            builder.LineTo( RenderPrimitives.Point( shaft.End ) );
        }

        using var centre = builder.Detach( );
        using var stroke = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = arrow.Style.Width, StrokeCap = SKStrokeCap.Butt };
        var outline = stroke.GetFillPath( centre );

        // Only a free tail takes the style's cap. A joined end stays square so no cap can reach past the head.
        if ( !shaft.StartJoined )
        {
            outline = TailCap( outline, arrow, shaft.Start, shaft.Start - shaft.Control );
        }

        if ( !shaft.EndJoined )
        {
            outline = TailCap( outline, arrow, shaft.End, shaft.End - shaft.Control );
        }

        return outline;
    }

    private static SKPath TailCap( SKPath outline, ArrowShape arrow, Point2 point, Vector2 outward )
    {
        var half = arrow.Style.Width / 2;
        if ( arrow.Style.Cap == LineCap.Butt || !(half > 0) )
        {
            return outline;
        }

        if ( arrow.Style.Cap == LineCap.Round )
        {
            using var builder = new SKPathBuilder( );
            builder.AddCircle( point.X, point.Y, half );
            using var round = builder.Detach( );

            return Union( outline, round );
        }

        var length = outward.Length;
        var along = length > 0 ? outward * (half / length) : new Vector2( half, 0 );
        var across = new Vector2( -along.Y, along.X );
        using var square = Polygon( point + across, point + across + along, point + across * -1 + along, point + across * -1 );

        return Union( outline, square );
    }

    private static SKPath OpenHead( ArrowShape arrow, ArrowHead head )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( RenderPrimitives.Point( head.LeftWing ) );
        builder.LineTo( RenderPrimitives.Point( head.Inner ) );
        builder.LineTo( RenderPrimitives.Point( head.RightWing ) );
        using var wings = builder.Detach( );
        using var stroke = new SKPaint
        {
            Style = SKPaintStyle.Stroke,
            StrokeWidth = arrow.Style.Width,
            StrokeCap = StrokeCap( arrow.Style.Cap ),
            StrokeJoin = SKStrokeJoin.Miter,
            StrokeMiter = ArrowMiterLimit
        };

        return stroke.GetFillPath( wings );
    }

    private static SKPath Polygon( Point2 first, Point2 second, Point2 third, Point2 fourth )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( RenderPrimitives.Point( first ) );
        builder.LineTo( RenderPrimitives.Point( second ) );
        builder.LineTo( RenderPrimitives.Point( third ) );
        builder.LineTo( RenderPrimitives.Point( fourth ) );
        builder.Close( );

        return builder.Detach( );
    }

    private static SKPath Union( SKPath outline, SKPath part )
    {
        using ( outline )
        {
            return outline.Op( part, SKPathOp.Union ) ?? throw new InvalidOperationException( "The arrow outline could not be combined." );
        }
    }

    internal static SKStrokeCap StrokeCap( LineCap cap ) => cap switch
    {
        LineCap.Butt => SKStrokeCap.Butt,
        LineCap.Square => SKStrokeCap.Square,
        _ => SKStrokeCap.Round
    };
}
