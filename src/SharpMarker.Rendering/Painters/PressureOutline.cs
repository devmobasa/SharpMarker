using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Grows one winding union of the sealed segments; the current endpoint remains outside it and can shrink on the next frame. The
/// union stays raw: simplifying its blocks and reorienting their contours could drop ink or fill an empty loop.
/// </summary>
internal sealed class PressureOutline : IDisposable
{
    private readonly SKPathBuilder _sealed = new( );

    private int _points;

    private (Point2 Point, float Radius)? _last;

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
        PressureInk.AddSegment( _sealed, segment, _last != (segment.Start, segment.StartRadius) );
        _last = (segment.End, segment.EndRadius);
    }

    internal SKPath Snapshot( TaperedSegment? tail = null )
    {
        using var builder = new SKPathBuilder( );
        using var prefix = _sealed.Snapshot( );
        builder.AddPath( prefix, SKPathAddMode.Append );
        if ( tail is { } segment )
        {
            PressureInk.AddSegment( builder, segment, _points == 0 );
        }

        return builder.Detach( );
    }

    internal long Bytes
    {
        get
        {
            using var path = Snapshot( );

            return PressureInk.Charge( path );
        }
    }

    public void Dispose( ) => _sealed.Dispose( );
}
