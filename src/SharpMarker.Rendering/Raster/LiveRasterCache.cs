using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Recognition layers are rasterized with a stable clip before damaged pixels are composited.</summary>
internal sealed class LiveRasterCache : IDisposable
{
    private sealed class Entry( int width, int height ) : IDisposable
    {
        internal SKBitmap Bitmap { get; } = new( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );

        internal object? Payload;

        internal SKMatrix Matrix;

        internal Rect2 Bounds;

        internal SKRect? Painted;

        internal SKCanvas? Raster;

        internal bool Seen;

        public void Dispose( )
        {
            Raster?.Dispose( );
            Bitmap.Dispose( );
        }
    }

    private readonly Dictionary<NodeKey, Entry> _entries = [];

    private Entry? _spare;

    private Entry Acquire( int width, int height )
    {
        if ( _spare is { } spare && spare.Bitmap.Width >= width && spare.Bitmap.Height >= height )
        {
            _spare = null;
            spare.Payload = null;

            return spare;
        }

        var entry = new Entry( width, height );
        entry.Raster = new( entry.Bitmap );
        entry.Raster.Clear( SKColors.Transparent );
        AllocatedBytes += ( long ) width * height * 4;

        return entry;
    }

    private void Recycle( Entry entry )
    {
        var bytes = ( long ) entry.Bitmap.Width * entry.Bitmap.Height * 4;
        if ( bytes > 64L * 1024 * 1024 ||
             _spare is { } spare && ( long ) spare.Bitmap.Width * spare.Bitmap.Height >= ( long ) entry.Bitmap.Width * entry.Bitmap.Height )
        {
            entry.Dispose( );

            return;
        }

        _spare?.Dispose( );
        entry.Payload = null;
        entry.Seen = false;
        _spare = entry;
    }

    internal long AllocatedBytes { get; private set; }

    internal void Paint( SKCanvas target, DisplayNode node, Rect2 bounds, Rect2 full, Action<SKCanvas, Rect2?> paint )
    {
        if ( bounds.Intersect( full ) is not { } clipped )
        {
            return;
        }

        bounds = node.Payload is InkVisual ? full : clipped;
        var width = ( int ) bounds.Width;
        var height = ( int ) bounds.Height;
        if ( !_entries.TryGetValue( node.Key, out var entry ) || entry.Bitmap.Width < width || entry.Bitmap.Height < height )
        {
            // The entry leaves the cache before it is disposed, so a rebuild that throws leaves no disposed raster to read next frame.
            _entries.Remove( node.Key );
            entry?.Dispose( );
            entry = Acquire( Capacity( width, ( int ) full.Width ), Capacity( height, ( int ) full.Height ) );
            _entries[node.Key] = entry;
        }

        var matrix = target.TotalMatrix;
        if ( !Equals( entry.Payload, node.Payload ) || !entry.Matrix.Equals( matrix ) || entry.Bounds != bounds )
        {
            var raster = entry.Raster!;
            using var update = new CanvasScope( raster );
            raster.ResetMatrix( );
            Rect2? sceneRegion = null;
            var painted = node.Payload is InkVisual ink
                ? matrix.MapRect( RenderPrimitives.Rect( node.Bounds.Inflate( ink.Prototype.Style.Width * 4 + 8 ) ) )
                : RenderPrimitives.Rect( clipped );

            painted.Offset( -bounds.Left, -bounds.Top );
            if ( entry.Payload is InkVisual before &&
                 node.Payload is InkVisual after &&
                 entry.Matrix.Equals( matrix ) &&
                 entry.Bounds == bounds &&
                 InkDamage.CanAppend( before, after ) )
            {
                sceneRegion = InkDamage.Bounds( before, after );
                var changed = matrix.MapRect( RenderPrimitives.Rect( sceneRegion.Value ) );
                changed.Offset( -bounds.Left, -bounds.Top );
                raster.ClipRect( changed );
            }

            else
            {
                // A recycled raster is already transparent outside its previous painted region.
                // Clearing the whole output here would write up to 48 MB for a tiny new stroke.
                var clear = entry.Painted is { } previous ? SKRect.Union( previous, painted ) : painted;
                raster.ClipRect( clear );
            }

            raster.Clear( SKColors.Transparent );
            raster.Translate( -bounds.Left, -bounds.Top );
            raster.Concat( matrix );
            paint( raster, sceneRegion );
            raster.Flush( );
            entry.Payload = node.Payload;
            entry.Matrix = matrix;
            entry.Bounds = bounds;
            entry.Painted = sceneRegion is not null && entry.Painted is { } retained ? SKRect.Union( retained, painted ) : painted;
        }

        using var scope = new CanvasScope( target );
        target.ResetMatrix( );

        // A mutable bitmap passed to DrawBitmap is copied into an image, even for a tiny target clip.
        // This direct pixel view lives only during the synchronous owner-thread draw.
        using var pixels = entry.Bitmap.PeekPixels( );
        using var image = SKImage.FromPixels( pixels );
        target.DrawImage( image, new SKRect( 0, 0, width, height ), RenderPrimitives.Rect( bounds ), new SKSamplingOptions( SKFilterMode.Nearest ) );
    }

    private static int Capacity( int wanted, int limit )
    {
        var capacity = 64;
        while ( capacity < wanted && capacity < limit )
        {
            capacity *= 2;
        }

        return Math.Min( capacity, limit );
    }

    internal void EndFrame( ImmutableArray<DisplayNode> nodes )
    {
        foreach ( var node in nodes )
        {
            if ( _entries.TryGetValue( node.Key, out var found ) )
            {
                found.Seen = true;
            }
        }

        List<NodeKey>? remove = null;
        foreach ( var pair in _entries )
        {
            if ( !pair.Value.Seen )
            {
                (remove ??= []).Add( pair.Key );
            }

            pair.Value.Seen = false;
        }

        if ( remove is not null )
        {
            foreach ( var key in remove )
            {
                Recycle( _entries[key] );
                _entries.Remove( key );
            }
        }
    }

    public void Dispose( )
    {
        foreach ( var entry in _entries.Values )
        {
            entry.Dispose( );
        }

        _entries.Clear( );
        _spare?.Dispose( );
        _spare = null;
    }
}
