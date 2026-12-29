using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering;

/// <summary>
/// Renders a sequence of frames using one painter, backdrop painter, text engine and target bitmap across frames instead of recreating them for
/// each frame. Every frame paints in full and trims caches at the end of the frame.
/// </summary>
public sealed class DocumentFrameRasterizer : IDisposable
{
    private const int BytesPerPixel = 4;

    private readonly SkiaTextLayoutEngine? _ownedText;

    private readonly SkiaTextLayoutEngine _text;

    private readonly ShapeKindRegistry _kinds = KindCatalog.Create( );

    private readonly ShapeContext _context;

    private readonly ShapePainter _painter;

    private readonly BackdropPainter _backdrops;

    private readonly ProfileComposite _profile = new( );

    private readonly DamageRegions _full = new( );

    private readonly CancellationToken _stop;

    private SKBitmap? _bitmap;

    private SKCanvas? _canvas;

    private bool _disposed;

    internal DocumentFrameRasterizer( Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata,
        ReadOnlyMemory<byte>? primaryFont, bool antialiasing, CancellationToken stop, InkColors? colors, SkiaTextLayoutEngine? text )
    {
        _stop = stop;
        if ( text is null )
        {
            _ownedText = new SkiaTextLayoutEngine( primaryFont );
            _text = _ownedText;
        }
        else
        {
            _text = text;
        }

        try
        {
            _context = new( _text, metadata );
            var images = new ImageSource( assets );
            _painter = new( _text, images, DocumentRaster.ExportBudgets, stop: stop );
            _painter.Antialiasing = antialiasing;
            _painter.Colors = colors ?? InkColors.AsDrawn;
            _backdrops = new( _painter, images );
        }
        catch
        {
            _ownedText?.Dispose( );

            throw;
        }
    }

    /// <summary>
    /// Renders <paramref name="scene"/> into the reusable bitmap at <paramref name="scale"/> and copies the top-left
    /// <paramref name="width"/> by <paramref name="height"/> pixels directly into <paramref name="destination"/>.
    /// </summary>
    public void RenderTo( Scene scene, Backdrop backdrop, Viewport viewport, int width, int height, double scale, Span<byte> destination )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        var pixelScale = ValidateRender( width, height, scale );
        if ( destination.Length < ( long ) width * height * BytesPerPixel )
        {
            throw new ArgumentException( "The destination buffer is too small for the frame", nameof( destination ) );
        }

        var size = TargetPixelSize.For( viewport.Size, pixelScale );
        if ( width > size.Width || height > size.Height )
        {
            throw new ArgumentOutOfRangeException( nameof( width ) );
        }

        Paint( scene, backdrop, viewport, size.Width, size.Height, pixelScale );
        CopyTo( _bitmap!, width, height, destination );
    }

    /// <summary>Renders <paramref name="scene"/> into the reusable bitmap at <paramref name="scale"/> and returns a copy of its pixels.</summary>
    public RasterPixels RenderPixels( Scene scene, Backdrop backdrop, Viewport viewport, int width, int height, double scale )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        var pixelScale = ValidateRender( width, height, scale );
        var size = TargetPixelSize.For( viewport.Size, pixelScale );

        Paint( scene, backdrop, viewport, size.Width, size.Height, pixelScale );

        var bytes = _bitmap!
            .GetPixelSpan( )
            .ToArray( );

        return new( _bitmap.Width, _bitmap.Height, bytes );
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        _canvas?.Dispose( );
        _bitmap?.Dispose( );
        _painter.Dispose( );
        _ownedText?.Dispose( );
    }

    private static float ValidateRender( int width, int height, double scale )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( width );
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( height );
        if ( !double.IsFinite( scale ) || scale <= 0 || width * scale * height * scale > DocumentRaster.MaxPixels )
        {
            throw new ArgumentOutOfRangeException( nameof( scale ) );
        }

        return ( float ) scale;
    }

    private void Paint( Scene scene, Backdrop backdrop, Viewport viewport, int targetWidth, int targetHeight, float pixelScale )
    {
        _stop.ThrowIfCancellationRequested( );
        DocumentRaster.ValidateSize( targetWidth, targetHeight );
        var document = BuildDocument( scene );
        EnsureTarget( targetWidth, targetHeight );
        FrameComposer.ValidateTarget( _bitmap!, viewport, pixelScale );

        _text.BeginFrame( );
        var shown = _painter.Colors.Shown( backdrop );
        _full.Clear( );
        _full.Add( new Rect2( 0, 0, _bitmap!.Width, _bitmap.Height ) );

        PaintBackdrop( _bitmap, _canvas!, shown, viewport, pixelScale );
        using ( var clip = new DamageClip( _full ) )
        {
            _painter.PaintOver( shown, viewport );
            _painter.PaintDamagedDocument( _canvas!, document, viewport, pixelScale, _bitmap.Info, clip );
        }

        _canvas!.Flush( );
        MapColors( _canvas, _bitmap, _full );
        _painter.EndFrame( );
        _stop.ThrowIfCancellationRequested( );
    }

    private DocumentVisual BuildDocument( Scene scene )
    {
        var shapes = ImmutableArray.CreateBuilder<DisplayNode>( scene.Shapes.Length );
        foreach ( var shape in scene.Shapes )
        {
            _stop.ThrowIfCancellationRequested( );
            shapes.Add( DocumentNodes.Node( shape, _kinds, _context ) );
        }

        return new( shapes.MoveToImmutable( ), null );
    }

    private void EnsureTarget( int width, int height )
    {
        if ( _bitmap is not null && _bitmap.Width == width && _bitmap.Height == height )
        {
            return;
        }

        _canvas?.Dispose( );
        _canvas = null;
        _bitmap?.Dispose( );
        _bitmap = null;

        var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var guard = new FailureGuard<SKBitmap>( bitmap );
        var canvas = new SKCanvas( bitmap );
        guard.Keep( );
        _bitmap = bitmap;
        _canvas = canvas;
    }

    private void PaintBackdrop( SKBitmap target, SKCanvas canvas, Backdrop shown, Viewport viewport, float scale )
    {
        var origin = BackdropPainter.Placement( viewport, scale );
        if ( BackdropPainter.ImageOf( shown, viewport ) is { } asset )
        {
            _backdrops.PaintImage( target, asset, shown, viewport, scale, origin );

            return;
        }

        canvas.Clear( SKColors.Transparent );
        _backdrops.Paint( canvas, shown, viewport, scale, origin );
        canvas.Flush( );
    }

    private void MapColors( SKCanvas canvas, SKBitmap target, DamageRegions full )
    {
        if ( !_painter.Colors.ApplyToCanvas )
        {
            return;
        }

        _profile.BeforeChrome( canvas, target, full, _painter.Colors );
        _profile.AfterChrome( canvas, target, full, _painter.Colors );
    }

    private static void CopyTo( SKBitmap bitmap, int width, int height, Span<byte> destination )
    {
        var source = bitmap.GetPixelSpan( );
        var rowBytes = width * BytesPerPixel;
        if ( bitmap.RowBytes == rowBytes )
        {
            source[..(height * rowBytes)].CopyTo( destination );

            return;
        }

        for ( var row = 0; row < height; row++ )
        {
            source
                .Slice( row * bitmap.RowBytes, rowBytes )
                .CopyTo( destination.Slice( row * rowBytes, rowBytes ) );
        }
    }
}
