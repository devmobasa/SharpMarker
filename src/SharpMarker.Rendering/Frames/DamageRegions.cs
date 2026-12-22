using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Device-pixel regions.</summary>
internal sealed class DamageRegions
{
    /// <summary>Damage that covers this much of the output repaints all of it, which then costs no more.</summary>
    private const double FullRepaintShare = 0.75;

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

    /// <summary>How many pixels the regions cover, each counted once however many regions it lies in.</summary>
    internal double Area
    {
        get
        {
            if ( _regions.Count < 2 )
            {
                return SummedArea;
            }

            Span<float> edges = stackalloc float[2 * _regions.Count];
            Span<float> tops = stackalloc float[_regions.Count];
            Span<int> byTop = stackalloc int[_regions.Count];
            for ( var index = 0; index < _regions.Count; index++ )
            {
                edges[2 * index] = _regions[index].Left;
                edges[2 * index + 1] = _regions[index].Right;
                tops[index] = _regions[index].Top;
                byTop[index] = index;
            }

            edges.Sort( );
            tops.Sort( byTop );
            var area = 0d;
            for ( var index = 1; index < edges.Length; index++ )
            {
                if ( edges[index] > edges[index - 1] )
                {
                    area += (( double ) edges[index] - edges[index - 1]) * CoveredHeight( edges[index - 1], edges[index], byTop );
                }
            }

            return area;
        }
    }

    /// <summary>The areas of the regions added up, which counts what several of them cover once for each.</summary>
    private double SummedArea
    {
        get
        {
            var area = 0d;
            foreach ( var box in _regions )
            {
                area += ( double ) box.Width * box.Height;
            }

            return area;
        }
    }

    /// <summary>How much of a column between two neighbouring edges the regions cover, taken from the top down.</summary>
    private double CoveredHeight( float left, float right, ReadOnlySpan<int> byTop )
    {
        var height = 0d;
        var reached = float.NegativeInfinity;
        foreach ( var index in byTop )
        {
            var box = _regions[index];
            if ( box.Left <= left && box.Right >= right && box.Bottom > reached )
            {
                height += ( double ) box.Bottom - MathF.Max( box.Top, reached );
                reached = box.Bottom;
            }
        }

        return height;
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
        var most = ( double ) full.Width * full.Height * FullRepaintShare;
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

            // The sum is never less than the area, so the area is worked out only once the sum reaches the limit.
            if ( SummedArea >= most && Area >= most )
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

    /// <summary>Adds the strips of an output that moving its pixels by this many whole pixels leaves without any.</summary>
    internal void AddExposed( float dx, float dy, int width, int height )
    {
        if ( MathF.Abs( dx ) >= width || MathF.Abs( dy ) >= height )
        {
            Add( new Rect2( 0, 0, width, height ) );

            return;
        }

        if ( dx != 0 )
        {
            Add( new Rect2( dx > 0 ? 0 : width + dx, 0, dx > 0 ? dx : width, height ) );
        }

        if ( dy != 0 )
        {
            Add( new Rect2( MathF.Max( 0, dx ), dy > 0 ? 0 : height + dy, MathF.Min( width, width + dx ), dy > 0 ? dy : height ) );
        }
    }

    /// <summary>
    /// The regions of an output around the pixels that lie wholly inside <paramref name="kept"/>, or all of it when there are none.
    /// </summary>
    internal static DamageRegions Around( Rect2 kept, Rect2 full )
    {
        var left = Math.Clamp( MathF.Ceiling( kept.Left ), full.Left, full.Right );
        var top = Math.Clamp( MathF.Ceiling( kept.Top ), full.Top, full.Bottom );
        var right = Math.Clamp( MathF.Floor( kept.Right ), left, full.Right );
        var bottom = Math.Clamp( MathF.Floor( kept.Bottom ), top, full.Bottom );
        var regions = new DamageRegions( );
        regions.Add( new Rect2( full.Left, full.Top, full.Right, top ) );
        regions.Add( new Rect2( full.Left, bottom, full.Right, full.Bottom ) );
        regions.Add( new Rect2( full.Left, top, left, bottom ) );
        regions.Add( new Rect2( right, top, full.Right, bottom ) );

        return regions;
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

    internal ImmutableArray<Rect2> ToImmutable( ) => [.. _regions];

    internal void Clear( ) => _regions.Clear( );
}

/// <summary>One device clip shared by the clear and every clipped draw. The regions stay fixed for the duration of painting.</summary>
internal readonly struct DamageClip( DamageRegions regions ) : IDisposable
{
    private readonly SKPath? _path = UnionPath( regions.Rectangles );

    internal DamageRegions Regions { get; } = regions;

    private static SKPath? UnionPath( IReadOnlyList<Rect2> rectangles )
    {
        if ( rectangles.Count == 1 )
        {
            return null;
        }

        using var builder = new SKPathBuilder( );
        for ( var index = 0; index < rectangles.Count; index++ )
        {
            builder.AddRect( RenderPrimitives.Rect( rectangles[index] ) );
        }

        return builder.Detach( );
    }

    internal void Apply( SKCanvas canvas )
    {
        if ( _path is null )
        {
            canvas.ClipRect( RenderPrimitives.Rect( Regions.Rectangles[0] ), SKClipOperation.Intersect, antialias: false );
        }
        else
        {
            canvas.ClipPath( _path, antialias: false );
        }
    }

    internal void ApplyToTransformedCanvas( SKCanvas canvas )
    {
        var matrix = canvas.TotalMatrix;
        canvas.ResetMatrix( );
        Apply( canvas );
        canvas.SetMatrix( matrix );
    }

    public void Dispose( ) => _path?.Dispose( );
}
