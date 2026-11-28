using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>One winding-filled union of circles and their external tangent quadrilaterals. No opacity accumulates at joints.</summary>
internal static class PressureInk
{
    private const int EstimatedBytesPerPathPoint = 16;

    private const int EstimatedPathHeaderBytes = 128;

    /// <summary>Eight coordinate bytes plus conservative space for verbs and conic weights, per built path point.</summary>
    internal static long Charge( SKPath path ) => path.PointCount * ( long ) EstimatedBytesPerPathPoint + EstimatedPathHeaderBytes;

    internal static InkVisual Visual( StrokeShape stroke ) => new( stroke, null, stroke.Points ) { TailPressure = stroke.Pressure };

    internal static SKPath Build( InkVisual ink, float extra = 0 )
    {
        using var outline = new PressureOutline( );

        return outline.Frame( ink, extra );
    }

    /// <summary>Visits shared blocks oldest first, skipping blocks before the requested range instead of searching from the tail per sample.</summary>
    internal static IEnumerable<(Point2 Point, float Pressure)> Samples( InkVisual ink, int first = 0, int? end = null )
    {
        var blocks = new Stack<InkBlock>( );
        for ( var block = ink.Blocks; block is not null && block.Count > first; block = block.Previous )
        {
            blocks.Push( block );
        }

        var limit = end ?? ink.Count;
        foreach ( var block in blocks )
        {
            var offset = block.Previous?.Count ?? 0;
            var last = Math.Min( block.Points.Length, limit - offset );
            for ( var index = Math.Max( 0, first - offset ); index < last; index++ )
            {
                yield return (block.Points[index], block.Pressure is { } pressure ? pressure[index] : 1);
            }
        }

        var tailOffset = ink.Blocks?.Count ?? 0;
        for ( var index = Math.Max( 0, first - tailOffset ); index < limit - tailOffset; index++ )
        {
            yield return (ink.Tail[index], ink.TailPressure is { } pressure ? pressure[index] : 1);
        }
    }

    internal static void AppendRange( PressureOutline builder, InkVisual ink, int first, int end, float extra = 0 )
    {
        var index = Math.Max( 0, first - 1 );
        Point2? previous = null;
        var beforeRadius = 0f;
        foreach ( var (point, pressure) in Samples( ink, index, end ) )
        {
            var radius = ink.Prototype.Style.Width / 2 * pressure + extra;
            if ( index++ >= first )
            {
                builder.Add( new( previous ?? point, point, previous is null ? radius : beforeRadius, radius ) );
            }

            previous = point;
            beforeRadius = radius;
        }
    }

    internal static TaperedSegment LastSegment( InkVisual ink, float extra )
    {
        var last = ink.Count - 1;
        var before = Math.Max( 0, last - 1 );
        var radius = ink.Prototype.Style.Width / 2;

        return new( ink.PointAt( before ), ink.PointAt( last ), radius * ink.PressureAt( before ) + extra, radius * ink.PressureAt( last ) + extra );
    }

    internal static void AddSegment( SKPathBuilder builder, TaperedSegment segment, bool includeStart = true )
    {
        if ( includeStart )
        {
            builder.AddCircle( segment.Start.X, segment.Start.Y, segment.StartRadius, SKPathDirection.Clockwise );
        }

        if ( segment.End != segment.Start || segment.EndRadius != segment.StartRadius )
        {
            builder.AddCircle( segment.End.X, segment.End.Y, segment.EndRadius, SKPathDirection.Clockwise );
        }

        Bridge( builder, segment );
    }

    private static void Bridge( SKPathBuilder builder, TaperedSegment segment )
    {
        if ( !segment.TryTangents( out var quad ) )
        {
            return;
        }

        builder.MoveTo( RenderPrimitives.Point( quad.StartLeft ) );
        builder.LineTo( RenderPrimitives.Point( quad.EndLeft ) );
        builder.LineTo( RenderPrimitives.Point( quad.EndRight ) );
        builder.LineTo( RenderPrimitives.Point( quad.StartRight ) );
        builder.Close( );
    }
}
