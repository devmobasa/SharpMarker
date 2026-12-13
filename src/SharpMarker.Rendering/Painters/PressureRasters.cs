using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Everything that decides a committed pressure stroke's pixels on an output: two equal keys rasterize the same pixels.</summary>
internal readonly record struct PressureKey( StrokeShape Stroke, SKMatrix Matrix, InkColors Colors, Backdrop Background, SKPath? Halo, SKColor Color,
    bool Antialias, SKImageInfo Output );

/// <summary>A stroke's halo and ink as <see cref="Key"/> shows them, the pixels of the output from <see cref="Origin"/>.</summary>
internal sealed record PressureRaster( PressureKey Key, SKImage Image, SKPointI Origin ) : IDisposable
{
    public void Dispose( ) => Image.Dispose( );
}

/// <summary>
/// Committed pressure strokes kept as images of the output they are painted on, within a byte budget. Pressure ink fills a winding union of
/// thousands of circles, and its halo a second one, which together take about a frame; a stroke that the composer repaints because something
/// near it changed is laid down from its image instead, whole pixels with SrcOver. An image differs from a direct fill by a level or so on
/// antialiased pixels, so every whole paint of a committed stroke onto the output goes through one, kept or made for that draw only, and a
/// damaged frame equals a full repaint. An external clip across the stroke fills it directly; the painter fills other canvases and previews directly.
/// Like the rest of the painter, it assumes no image callback paints with the painter while a paint is under way: a callback that did could
/// change the colours, background or halo shift a fill reads after its key was made. The app's callbacks only hand over or queue pixels.
/// </summary>
internal sealed class PressureRasters( ShapePainter painter, long budget ) : IDisposable
{
    /// <summary>Transparent pixels kept around the ink's bounds, beyond the reach of its antialiased edge.</summary>
    private const int PadPixels = 2;

    /// <summary>
    /// An output-sized surface the images are filled on, kept while frames keep rasterizing; its pixels outside the area being filled are
    /// stale.
    /// </summary>
    private sealed record Scratch( SKSurface Surface, SKImageInfo Info ) : IDisposable
    {
        public void Dispose( ) => Surface.Dispose( );
    }

    private readonly NativeCache<ShapeId, PressureRaster> _rasters = new( budget, keepsFrame: true );

    private Scratch? _scratch;

    private bool _rasterizing;

    private bool _reusing;

    internal bool Enabled => budget > 0;

    internal CacheUsage Usage => _rasters.Usage;

    /// <summary>The bytes of the scratch surface held between frames that rasterize, or 0.</summary>
    internal long ScratchBytes => _scratch?.Info.BytesSize64 ?? 0;

    /// <summary>How many images this painter has rasterized, so a test can tell a kept image from a new one.</summary>
    internal int Builds { get; private set; }

    /// <summary>
    /// Whether the frame that ended last laid a stroke down from a kept image, so its time says nothing of a frame under another view, which
    /// rasterizes every stroke again.
    /// </summary>
    internal bool Reused { get; private set; }

    /// <summary>
    /// Lays the stroke down from its image, kept or rasterized now, when the canvas's clip holds the stroke whole; false when it must be
    /// filled directly instead. The canvas is the composer's <paramref name="output"/>.
    /// </summary>
    internal bool TryPaint( SKCanvas canvas, SKImageInfo output, StrokeShape stroke, SKPath path, SKColor color, DamageClip? damage )
    {
        if ( !Enabled )
        {
            return false;
        }

        var matrix = canvas.TotalMatrix;
        var area = DeviceArea( matrix, painter.PressureBounds( stroke, path ), output );
        if ( area is not { IsEmpty: false } placed || !IsInsideClip( canvas, placed ) )
        {
            return false;
        }

        var key = new PressureKey( stroke, matrix, painter.Colors, painter.Background, painter.PressureHaloPath( stroke ), color, painter.Antialiasing,
            output );

        var kept = Kept( key );
        _reusing |= kept is not null;
        var raster = kept ?? Rasterize( key, path, placed );
        if ( raster is null )
        {
            return false;
        }

        try
        {
            using var scope = new CanvasScope( canvas );
            canvas.ResetMatrix( );

            // Damage constrains only the final draw. The caller's clip, key and raster all describe the complete stroke.
            damage?.Apply( canvas );
            canvas.DrawImage( raster.Image, raster.Origin.X, raster.Origin.Y, new SKSamplingOptions( SKFilterMode.Nearest ), null );
        }
        finally
        {
            ReleaseUnkept( stroke.Id );
        }

        return true;
    }

    /// <summary>An image the budget does not keep goes as soon as its draw ends, so no more than one is ever held beyond the budget.</summary>
    private void ReleaseUnkept( ShapeId id )
    {
        if ( !_rasters.Keeps( id ) )
        {
            _rasters.Remove( id );
        }
    }

    private PressureRaster? Kept( PressureKey key )
    {
        if ( _rasters.TryGet( key.Stroke.Id, out var kept ) && kept.Key == key )
        {
            return kept;
        }

        return null;
    }

    /// <summary>
    /// Fills the stroke on a surface of the output's size, in the output's own device coordinates, and keeps the area's pixels. Moving the
    /// origin to the area's corner would move every edge by a fraction of the rasterizer's fixed-point step, and the coverage where thousands
    /// of contours overlap by tens of levels. Only the area is cleared, filled and copied.
    /// </summary>
    private PressureRaster? Rasterize( PressureKey key, SKPath path, SKRectI area )
    {
        var surface = ScratchFor( key.Output );
        if ( surface is null )
        {
            return null;
        }

        var canvas = surface.Canvas;
        ClearArea( canvas, area );

        // The halo was resolved for the key, before the scratch was taken: the fill looks nothing up, so nothing else can paint onto it,
        // and it fills with the colour the key recorded.
        using var scope = new CanvasScope( canvas );
        canvas.SetMatrix( key.Matrix );
        painter.FillPressureInkOntoTransparent( canvas, key.Stroke, path, key.Halo, key.Color );
        _rasterizing = true;

        var image = CopyArea( surface, key.Output, area );
        if ( image is null )
        {
            return null;
        }

        var raster = new PressureRaster( key, image, new( area.Left, area.Top ) );
        _rasters.Put( key.Stroke.Id, raster, image.Info.BytesSize64 );
        Builds++;

        return raster;
    }

    /// <summary>The scratch surface for this output, made the first time a frame rasterizes onto it; null when it cannot be allocated.</summary>
    private SKSurface? ScratchFor( SKImageInfo output )
    {
        var info = new SKImageInfo( output.Width, output.Height, output.ColorType, SKAlphaType.Premul, output.ColorSpace );
        if ( _scratch is { } kept && kept.Info == info )
        {
            return kept.Surface;
        }

        _scratch?.Dispose( );
        _scratch = null;
        var surface = SKSurface.Create( info );
        if ( surface is not null )
        {
            _scratch = new( surface, info );
        }

        return surface;
    }

    /// <summary>
    /// The area's pixels in storage of their own, or null when it cannot be allocated. A snapshot of the whole scratch would share its pixels,
    /// and the next fill would copy the whole surface to keep that image unchanged.
    /// </summary>
    private static SKImage? CopyArea( SKSurface surface, SKImageInfo output, SKRectI area )
    {
        var info = new SKImageInfo( area.Width, area.Height, output.ColorType, SKAlphaType.Premul, output.ColorSpace );
        using var bitmap = new SKBitmap( );
        if ( !bitmap.TryAllocPixels( info ) )
        {
            return null;
        }

        if ( !surface.ReadPixels( info, bitmap.GetPixels( ), bitmap.RowBytes, area.Left, area.Top ) )
        {
            return null;
        }

        bitmap.SetImmutable( );

        return SKImage.FromBitmap( bitmap );
    }

    private static void ClearArea( SKCanvas canvas, SKRectI area )
    {
        using var scope = new CanvasScope( canvas );
        canvas.ResetMatrix( );
        canvas.ClipRect( new SKRect( area.Left, area.Top, area.Right, area.Bottom ) );
        canvas.Clear( SKColors.Transparent );
    }

    /// <summary>The whole device pixels the stroke can touch on the output, padded, or null when its bounds do not map to finite pixels.</summary>
    private static SKRectI? DeviceArea( SKMatrix matrix, SKRect local, SKImageInfo output )
    {
        var device = matrix.MapRect( local );
        if ( !IsFinite( device ) )
        {
            return null;
        }

        // Every edge is clamped to the output before it becomes an integer, so no zoom can overflow it.
        var left = Math.Clamp( MathF.Floor( device.Left ) - PadPixels, 0, output.Width );
        var top = Math.Clamp( MathF.Floor( device.Top ) - PadPixels, 0, output.Height );
        var right = Math.Clamp( MathF.Ceiling( device.Right ) + PadPixels, left, output.Width );
        var bottom = Math.Clamp( MathF.Ceiling( device.Bottom ) + PadPixels, top, output.Height );

        return new SKRectI( ( int ) left, ( int ) top, ( int ) right, ( int ) bottom );
    }

    private static bool IsFinite( SKRect rect ) =>
        float.IsFinite( rect.Left ) && float.IsFinite( rect.Top ) && float.IsFinite( rect.Right ) && float.IsFinite( rect.Bottom );

    /// <summary>Whether the canvas clips to one rectangle that holds the whole area, so a clipped fill would cover what an unclipped one does.</summary>
    private static bool IsInsideClip( SKCanvas canvas, SKRectI area ) => canvas.IsClipRect && canvas.DeviceClipBounds.Contains( area );

    internal void Retain( HashSet<ShapeId> ids ) => _rasters.Retain( ids );

    /// <summary>
    /// Ends a frame: the budget evicts what it no longer holds, <see cref="Reused"/> answers for this frame, and a frame that rasterized
    /// nothing lets go of the scratch surface.
    /// </summary>
    internal void Trim( )
    {
        _rasters.Trim( );
        Reused = _reusing;
        _reusing = false;
        if ( !_rasterizing )
        {
            _scratch?.Dispose( );
            _scratch = null;
        }

        _rasterizing = false;
    }

    /// <summary>
    /// Ends a frame that threw before its end: what it reused does not count for the next one, and the next frame that rasterizes nothing
    /// releases the scratch.
    /// </summary>
    internal void Abandon( )
    {
        _reusing = false;
        _rasterizing = false;
    }

    public void Dispose( )
    {
        _rasters.Dispose( );
        _scratch?.Dispose( );
        _scratch = null;
    }
}
