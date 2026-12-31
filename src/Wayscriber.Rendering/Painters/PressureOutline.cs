using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// Grows one winding union of the sealed segments; the current endpoint remains outside it and can shrink on the next frame. The
/// union stays raw: simplifying its blocks and reorienting their contours could drop ink or fill an empty loop.
/// </summary>
internal sealed class PressureOutline : IDisposable
{
    private const int CirclePoints = 9;

    private const int BridgePoints = 4;

    private const int EstimatedBytesPerPathPoint = 16;

    private const int EstimatedPathHeaderBytes = 128;

    private readonly SKPathBuilder _sealed = new( );

    private int _points;

    private int _pathPoints;

    private (Point2 Point, float Radius)? _last;

    internal bool IsEmpty => _pathPoints == 0;

    /// <summary>
    /// Extends the union by the segments sealed since the last frame and returns it with the newest segment. Its owner makes a new outline
    /// when the ink is another, its width or reach changes, or it has fewer points.
    /// </summary>
    internal SKPath Frame( InkVisual ink, float extra = 0 )
    {
        PressureInk.AppendRange( this, ink, _points, ink.Count - 1, extra );
        _points = ink.Count - 1;

        return Snapshot( PressureInk.LastSegment( ink, extra ) );
    }

    internal void Add( TaperedSegment segment )
    {
        var includeStart = _last != (segment.Start, segment.StartRadius);
        PressureInk.AddSegment( _sealed, segment, includeStart );
        _pathPoints += SegmentPoints( segment, includeStart );
        _last = (segment.End, segment.EndRadius);
    }

    internal SKPath Snapshot( TaperedSegment? tail = null )
    {
        if ( tail is not { } segment )
        {
            return _sealed.Snapshot( );
        }

        using var prefix = _sealed.Snapshot( );
        using var builder = new SKPathBuilder( prefix );
        PressureInk.AddSegment( builder, segment, _points == 0 );

        return builder.Detach( );
    }

    internal long Bytes => _pathPoints * ( long ) EstimatedBytesPerPathPoint + EstimatedPathHeaderBytes;

    private static int SegmentPoints( TaperedSegment segment, bool includeStart )
    {
        var points = 0;
        if ( includeStart && segment.StartRadius >= 0 )
        {
            points += CirclePoints;
        }

        if ( (segment.End != segment.Start || segment.EndRadius != segment.StartRadius) && segment.EndRadius >= 0 )
        {
            points += CirclePoints;
        }

        if ( HasBridge( segment ) )
        {
            points += BridgePoints;
        }

        return points;
    }

    private static bool HasBridge( TaperedSegment segment )
    {
        var dx = ( double ) segment.End.X - segment.Start.X;
        var dy = ( double ) segment.End.Y - segment.Start.Y;
        var length = Math.Sqrt( dx * dx + dy * dy );
        var difference = ( double ) segment.StartRadius - segment.EndRadius;

        return length > 0 && Math.Abs( difference ) < length;
    }

    public void Dispose( ) => _sealed.Dispose( );
}
