using SharpMarker.Domain;

namespace SharpMarker.Interaction.Canvas;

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
                bounds = bounds.Inflate( source.Shapes[index].Style.Width / 2 );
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

    private static int Cell( float value ) => ( int ) MathF.Floor( value / CellSize );
}
