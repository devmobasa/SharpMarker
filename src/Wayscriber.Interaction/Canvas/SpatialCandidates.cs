using Wayscriber.Domain;

namespace Wayscriber.Interaction.Canvas;

/// <summary>Frozen geometry broad phase; scratch candidate storage is retained for the lifetime of the gesture.</summary>
internal sealed class SpatialCandidates
{
    private const int CellSize = 128;

    private readonly Dictionary<(int X, int Y), HashSet<int>> _cells = [];

    private readonly HashSet<int> _large = [];

    private readonly List<int> _hits = [];

    private readonly Rect2[] _bounds;

    private readonly int[] _seen;

    private int _stamp;

    internal SpatialCandidates( Scene source, ShapeKindRegistry kinds, ShapeContext context, Func<Shape, bool>? include = null, bool painted = false )
    {
        _bounds = new Rect2[source.Shapes.Length];
        _seen = new int[source.Shapes.Length];
        _hits.EnsureCapacity( source.Shapes.Length );
        for ( var index = 0; index < source.Shapes.Length; index++ )
        {
            if ( include is not null && !include( source.Shapes[index] ) )
            {
                continue;
            }

            var bounds = kinds.WorldBounds( source.Shapes[index], context );
            if ( painted )
            {
                bounds = bounds.Inflate( PaintedPadding( source.Shapes[index] ) );
            }

            _bounds[index] = bounds;
            var left = Cell( bounds.Left );
            var top = Cell( bounds.Top );
            var right = Cell( bounds.Right );
            var bottom = Cell( bounds.Bottom );
            if ( ( long ) (right - left + 1) * (bottom - top + 1) > 256 )
            {
                _large.Add( index );

                continue;
            }

            for ( var x = left; x <= right; x++ )
            {
                for ( var y = top; y <= bottom; y++ )
                {
                    if ( !_cells.TryGetValue( (x, y), out var items ) )
                    {
                        items = [];
                        _cells.Add( (x, y), items );
                    }

                    items.Add( index );
                }
            }
        }
    }

    internal IReadOnlyList<int> Query( Rect2 box )
    {
        _hits.Clear( );
        if ( ++_stamp == int.MaxValue )
        {
            Array.Clear( _seen );
            _stamp = 1;
        }

        var left = Cell( box.Left );
        var top = Cell( box.Top );
        var right = Cell( box.Right );
        var bottom = Cell( box.Bottom );
        if ( ( long ) (right - left + 1) * (bottom - top + 1) > 4096 )
        {
            // Very large queries inspect occupied cells, never enumerate billions of empty coordinates.
            foreach ( var pair in _cells )
            {
                if ( pair.Key.X >= left && pair.Key.X <= right && pair.Key.Y >= top && pair.Key.Y <= bottom )
                {
                    Add( pair.Value, box );
                }
            }
        }
        else
        {
            for ( var x = left; x <= right; x++ )
            {
                for ( var y = top; y <= bottom; y++ )
                {
                    if ( _cells.TryGetValue( (x, y), out var items ) )
                    {
                        Add( items, box );
                    }
                }
            }
        }

        Add( _large, box );

        return _hits;
    }

    /// <summary>
    /// Clips the segment from <paramref name="start"/> to <paramref name="end"/> against the stored bounds of <paramref name="index"/> inflated
    /// by <paramref name="inflate"/>, returning the overlapping parameter interval <c>[tMin, tMax]</c> within <c>[0, 1]</c>.
    /// </summary>
    internal bool TryClipSegment( int index, Point2 start, Point2 end, float inflate, out float tMin, out float tMax )
    {
        var box = _bounds[index];
        tMin = 0;
        tMax = 1;

        return ClipAxis( start.X, end.X, box.Left - inflate, box.Right + inflate, ref tMin, ref tMax ) &&
               ClipAxis( start.Y, end.Y, box.Top - inflate, box.Bottom + inflate, ref tMin, ref tMax );
    }

    internal void Remove( int index )
    {
        if ( _large.Remove( index ) )
        {
            return;
        }

        var bounds = _bounds[index];
        for ( var x = Cell( bounds.Left ); x <= Cell( bounds.Right ); x++ )
        {
            for ( var y = Cell( bounds.Top ); y <= Cell( bounds.Bottom ); y++ )
            {
                if ( _cells.TryGetValue( (x, y), out var bucket ) )
                {
                    bucket.Remove( index );
                }
            }
        }
    }

    private void Add( HashSet<int> indices, Rect2 box )
    {
        foreach ( var index in indices )
        {
            if ( _seen[index] != _stamp &&
                 _bounds[index]
                     .Intersect( box ) is not null )
            {
                _seen[index] = _stamp;
                _hits.Add( index );
            }
        }
    }

    private static bool ClipAxis( float start, float end, float min, float max, ref float tMin, ref float tMax )
    {
        var delta = end - start;
        if ( delta == 0 )
        {
            return start >= min && start <= max;
        }

        var inv = 1.0 / delta;
        var first = (min - start) * inv;
        var second = (max - start) * inv;
        if ( first > second )
        {
            (first, second) = (second, first);
        }

        var enter = ( float ) first;
        var exit = ( float ) second;
        if ( enter > tMin )
        {
            tMin = enter;
        }

        if ( exit < tMax )
        {
            tMax = exit;
        }

        return tMin <= tMax;
    }

    private static float PaintedPadding( Shape shape )
    {
        var half = shape.Style.Width / 2;
        var rotation = shape.Placement.Rotation;
        if ( rotation == 0 )
        {
            return half;
        }

        var (sin, cos) = MathF.SinCos( rotation );

        return half * (MathF.Abs( cos ) + MathF.Abs( sin ));
    }

    private static int Cell( float value ) => ( int ) MathF.Floor( value / CellSize );
}
