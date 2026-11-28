using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Device-pixel regions.</summary>
internal sealed class DamageRegions
{
    private readonly List<Rect2> _regions = [];

    internal IReadOnlyList<Rect2> Rectangles => _regions;

    internal bool BoundsCover( Rect2 target ) =>
        Bounds is { } box && box.Left <= target.Left && box.Top <= target.Top && box.Right >= target.Right && box.Bottom >= target.Bottom;

    internal Rect2? Bounds
    {
        get
        {
            Rect2? result = null;
            foreach ( var region in _regions )
            {
                result = result is { } box ? box.Union( region ) : region;
            }

            return result;
        }
    }

    internal float Area
    {
        get
        {
            var area = 0f;
            foreach ( var box in _regions )
            {
                area += box.Width * box.Height;
            }

            return area;
        }
    }

    internal static bool StrictOverlap( Rect2 a, Rect2 b ) => a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;

    internal bool Overlaps( Rect2 box )
    {
        foreach ( var region in _regions )
        {
            if ( StrictOverlap( region, box ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Closes damage over painted bounds in source order, including bounds discovered by earlier passes.</summary>
    internal void ExpandThrough( ReadOnlySpan<Rect2> candidates, Rect2 full )
    {
        for ( var pass = 0; pass < 64; pass++ )
        {
            var changed = false;
            foreach ( var bounds in candidates )
            {
                if ( Overlaps( bounds ) )
                {
                    changed |= Add( bounds );
                }
            }

            if ( !changed )
            {
                return;
            }

            if ( Area >= full.Width * full.Height * 0.75f )
            {
                Clear( );
                Add( full );

                return;
            }
        }

        // Pathological chains of dependent filters fall back to a full repaint.
        Add( full );
    }

    internal bool Add( Rect2? value )
    {
        if ( value is not { Width: > 0, Height: > 0 } box )
        {
            return false;
        }

        foreach ( var existing in _regions )
        {
            if ( existing.Left <= box.Left && existing.Top <= box.Top && existing.Right >= box.Right && existing.Bottom >= box.Bottom )
            {
                return false;
            }
        }

        for ( var i = _regions.Count - 1; i >= 0; i-- )
        {
            var old = _regions[i];
            if ( box.Left <= old.Left && box.Top <= old.Top && box.Right >= old.Right && box.Bottom >= old.Bottom )
            {
                _regions.RemoveAt( i );
            }
            else if ( StrictOverlap( box.Inflate( 1 ), old ) &&
                      (MathF.Abs( box.Top - old.Top ) <= 2 && MathF.Abs( box.Bottom - old.Bottom ) <= 2 ||
                       MathF.Abs( box.Left - old.Left ) <= 2 && MathF.Abs( box.Right - old.Right ) <= 2) )
            {
                box = box.Union( old );
                _regions.RemoveAt( i );
            }
        }

        _regions.Add( box );
        if ( _regions.Count > 256 )
        {
            var bounds = Bounds;
            _regions.Clear( );
            _regions.Add( bounds!.Value );
        }

        return true;
    }

    internal void Add( DamageRegions regions )
    {
        foreach ( var region in regions._regions )
        {
            Add( region );
        }
    }

    internal void Clamp( Rect2 full )
    {
        for ( var i = _regions.Count - 1; i >= 0; i-- )
        {
            var box = _regions[i];
            var left = MathF.Max( box.Left, full.Left );
            var top = MathF.Max( box.Top, full.Top );
            var right = MathF.Min( box.Right, full.Right );
            var bottom = MathF.Min( box.Bottom, full.Bottom );
            if ( right <= left || bottom <= top )
            {
                _regions.RemoveAt( i );
            }
            else
            {
                _regions[i] = new( left, top, right, bottom );
            }
        }

        // Clipping can turn previously protruding chrome into a contained region.
        for ( var i = _regions.Count - 1; i >= 0; i-- )
        {
            var box = _regions[i];
            for ( var j = 0; j < _regions.Count; j++ )
            {
                var other = _regions[j];
                if ( i != j &&
                     (other != box || j < i) &&
                     other.Left <= box.Left &&
                     other.Top <= box.Top &&
                     other.Right >= box.Right &&
                     other.Bottom >= box.Bottom )
                {
                    _regions.RemoveAt( i );

                    break;
                }
            }
        }
    }

    internal void Clip( SKCanvas canvas )
    {
        // Most frames damage one rectangle, which clips as its path would without building one.
        if ( _regions.Count == 1 )
        {
            canvas.ClipRect( RenderPrimitives.Rect( _regions[0] ), SKClipOperation.Intersect, antialias: false );

            return;
        }

        using var builder = new SKPathBuilder( );
        foreach ( var region in _regions )
        {
            builder.AddRect( RenderPrimitives.Rect( region ) );
        }

        using var path = builder.Detach( );
        canvas.ClipPath( path, antialias: false );
    }

    internal ImmutableArray<Rect2> ToImmutable( ) => [.. _regions];

    internal void Clear( ) => _regions.Clear( );
}
