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
/// Renders a sequence of frames using one painter, backdrop painter, text engine, unmapped prefix bitmap and target bitmap across frames
/// instead of recreating them for each frame. Stable leading prefixes are reused without repainting them and caches are trimmed at the end of
/// each frame.
/// </summary>
public sealed class DocumentFrameRasterizer : IDisposable
{
    private const int BytesPerPixel = 4;

    private sealed record PrefixKey( Backdrop Shown, Viewport Viewport, float PixelScale, int Width, int Height );

    private readonly SkiaTextLayoutEngine? _ownedText;

    private readonly SkiaTextLayoutEngine _text;

    private readonly ShapeKindRegistry _kinds = KindCatalog.Create( );

    private readonly ShapeContext _context;

    private readonly ShapePainter _painter;

    private readonly BackdropPainter _backdrops;

    private readonly ProfileComposite _profile = new( );

    private readonly DamageRegions _full = new( );

    private readonly CancellationToken _stop;

    private readonly List<(Shape Shape, DisplayNode Node)> _cachedNodes = [];

    private SKBitmap? _bitmap;

    private SKCanvas? _canvas;

    private SKBitmap? _prefixBitmap;

    private SKCanvas? _prefixCanvas;

    private PrefixKey? _prefixKey;

    private int _prefixCount;

    private bool _prefixValid;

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
        _prefixCanvas?.Dispose( );
        _prefixBitmap?.Dispose( );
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
        EnsureTarget( targetWidth, targetHeight );
        FrameComposer.ValidateTarget( _bitmap!, viewport, pixelScale );

        _text.BeginFrame( );
        var shown = _painter.Colors.Shown( backdrop );
        var key = new PrefixKey( shown, viewport, pixelScale, _bitmap!.Width, _bitmap.Height );
        var sameContext = _prefixValid && key == _prefixKey;
        var common = CommonPrefix( scene.Shapes );
        var document = BuildDocument( scene.Shapes, common );
        var prefix = sameContext && !HasRedactionInSuffixes( scene.Shapes, common ) ? common : 0;

        _full.Clear( );
        _full.Add( new Rect2( 0, 0, _bitmap.Width, _bitmap.Height ) );
        using ( var clip = new DamageClip( _full ) )
        {
            _painter.PaintOver( shown, viewport );
            PaintWithPrefix( document, shown, viewport, pixelScale, key, sameContext, prefix, clip );
        }

        _canvas!.Flush( );
        MapColors( _canvas, _bitmap, _full );
        _painter.EndFrame( );
        _stop.ThrowIfCancellationRequested( );
        RememberNodes( document.Nodes );
    }

    private void PaintWithPrefix( DocumentVisual document, Backdrop shown, Viewport viewport, float pixelScale, PrefixKey key, bool sameContext,
        int prefix, DamageClip clip )
    {
        if ( !sameContext || prefix < _prefixCount )
        {
            ResetPrefix( shown, viewport, pixelScale, key );
            prefix = 0;
        }
        else if ( prefix > _prefixCount )
        {
            AdvancePrefix( document, viewport, pixelScale, prefix, clip );
        }

        _prefixBitmap!
            .GetPixelSpan( )
            .CopyTo( _bitmap!.GetPixelSpan( ) );

        _painter.PaintDamagedDocument( _canvas!, document, viewport, pixelScale, _bitmap.Info, clip, first: prefix );
    }

    private void ResetPrefix( Backdrop shown, Viewport viewport, float pixelScale, PrefixKey key )
    {
        _prefixValid = false;
        _prefixCount = 0;
        _prefixKey = null;

        PaintBackdrop( _prefixBitmap!, _prefixCanvas!, shown, viewport, pixelScale );
        _prefixKey = key;
        _prefixValid = true;
    }

    private void AdvancePrefix( DocumentVisual document, Viewport viewport, float pixelScale, int prefix, DamageClip clip )
    {
        var start = _prefixCount;
        _prefixValid = false;
        _prefixCount = 0;

        var prefixDocument = prefix == document.Nodes.Length ? document : SliceDocument( document, prefix );
        _painter.PaintDamagedDocument( _prefixCanvas!, prefixDocument, viewport, pixelScale, _prefixBitmap!.Info, clip, first: start );
        _prefixCanvas!.Flush( );
        _prefixCount = prefix;
        _prefixValid = true;
    }

    private static DocumentVisual SliceDocument( DocumentVisual document, int count )
    {
        var nodes = ImmutableArray.CreateBuilder<DisplayNode>( count );
        for ( var index = 0; index < count; index++ )
        {
            nodes.Add( document.Nodes[index] );
        }

        return new( nodes.MoveToImmutable( ), null );
    }

    private int CommonPrefix( ImmutableArray<Shape> shapes )
    {
        var limit = Math.Min( _cachedNodes.Count, shapes.Length );
        var index = 0;
        while ( index < limit && ReferenceEquals( _cachedNodes[index].Shape, shapes[index] ) )
        {
            index++;
        }

        return index;
    }

    private bool HasRedactionInSuffixes( ImmutableArray<Shape> shapes, int common )
    {
        for ( var index = common; index < _cachedNodes.Count; index++ )
        {
            if ( RedactionCovers.IsRedaction( _cachedNodes[index].Shape ) )
            {
                return true;
            }
        }

        for ( var index = common; index < shapes.Length; index++ )
        {
            if ( RedactionCovers.IsRedaction( shapes[index] ) )
            {
                return true;
            }
        }

        return false;
    }

    private DocumentVisual BuildDocument( ImmutableArray<Shape> shapes, int common )
    {
        var nodes = ImmutableArray.CreateBuilder<DisplayNode>( shapes.Length );
        for ( var index = 0; index < common; index++ )
        {
            nodes.Add( _cachedNodes[index].Node );
        }

        for ( var index = common; index < shapes.Length; index++ )
        {
            _stop.ThrowIfCancellationRequested( );
            nodes.Add( DocumentNodes.Node( shapes[index], _kinds, _context ) );
        }

        return new( nodes.MoveToImmutable( ), null );
    }

    private void RememberNodes( ImmutableArray<DisplayNode> nodes )
    {
        _cachedNodes.Clear( );
        foreach ( var node in nodes )
        {
            _cachedNodes.Add( (( Shape ) node.Payload, node) );
        }
    }

    private void EnsureTarget( int width, int height )
    {
        if ( _bitmap is not null && _bitmap.Width == width && _bitmap.Height == height )
        {
            return;
        }

        _prefixValid = false;
        _prefixCount = 0;
        _prefixKey = null;

        _prefixCanvas?.Dispose( );
        _prefixCanvas = null;
        _prefixBitmap?.Dispose( );
        _prefixBitmap = null;
        _canvas?.Dispose( );
        _canvas = null;
        _bitmap?.Dispose( );
        _bitmap = null;

        var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var bitmapGuard = new FailureGuard<SKBitmap>( bitmap );
        var canvas = new SKCanvas( bitmap );
        using var canvasGuard = new FailureGuard<SKCanvas>( canvas );
        var prefixBitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var prefixBitmapGuard = new FailureGuard<SKBitmap>( prefixBitmap );
        var prefixCanvas = new SKCanvas( prefixBitmap );

        bitmapGuard.Keep( );
        canvasGuard.Keep( );
        prefixBitmapGuard.Keep( );
        _bitmap = bitmap;
        _canvas = canvas;
        _prefixBitmap = prefixBitmap;
        _prefixCanvas = prefixCanvas;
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
