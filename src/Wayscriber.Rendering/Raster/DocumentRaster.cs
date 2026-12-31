using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering;

/// <summary>Worker-owned sharp raster of committed content only, using the same text engine settings as the overlay.</summary>
public static class DocumentRaster
{
    /// <summary>The most pixels an export renders.</summary>
    public const long MaxPixels = 64L * 1024 * 1024;

    private const int BytesPerPixel = 4;

    private const int PngCompressionLevel = 1;

    private static readonly SKPngEncoderOptions FastPng = new( SKPngEncoderFilterFlags.Sub, PngCompressionLevel );

    /// <summary>An export paints each pressure stroke once, so it fills them directly instead of keeping images of them.</summary>
    internal static readonly RenderBudgets ExportBudgets = new( PressureRasters: 0 );

    /// <summary>
    /// A reusable rasterizer for a sequence of frames that share assets and colour settings, keeping its decoded images, geometry and target
    /// bitmap across frames instead of rebuilding them for each one.
    /// </summary>
    public static DocumentFrameRasterizer CreateFrameRasterizer( Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata,
        ReadOnlyMemory<byte>? primaryFont = null, bool antialiasing = true, CancellationToken stop = default, InkColors? colors = null,
        SkiaTextLayoutEngine? text = null ) =>
        new( assets, metadata, primaryFont, antialiasing, stop, colors, text );

    /// <summary>Managed pixels at the requested display scale; a caller may lend its owner-thread text engine across frames.</summary>
    public static RasterPixels RenderPixels( Scene scene, Backdrop backdrop, Viewport viewport, int width, int height, double scale,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata, ReadOnlyMemory<byte>? primaryFont = null,
        bool antialiasing = true, CancellationToken stop = default, InkColors? colors = null, SkiaTextLayoutEngine? text = null )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( width );
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( height );
        if ( !double.IsFinite( scale ) || scale <= 0 || width * scale * height * scale > MaxPixels )
        {
            throw new ArgumentOutOfRangeException( nameof( scale ) );
        }

        var pixelScale = ( float ) scale;
        var size = TargetPixelSize.For( viewport.Size, pixelScale );
        using var ownedText = text is null ? new SkiaTextLayoutEngine( primaryFont ) : null;
        using var bitmap = Bitmap( scene, backdrop, viewport, size.Width, size.Height, assets, metadata, text ?? ownedText!, antialiasing, stop, colors,
            pixelScale: pixelScale );
        var bytes = bitmap
            .GetPixelSpan( )
            .ToArray( );

        return new( bitmap.Width, bitmap.Height, bytes );
    }

    /// <param name="lent">The pixels of images already decoded, such as a captured desktop; the others are decoded from their assets.</param>
    public static byte[] Render( Scene scene, Backdrop backdrop, Viewport viewport, int width, int height, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, ReadOnlyMemory<byte>? primaryFont = null, bool antialiasing = true, CancellationToken stop = default,
        InkColors? colors = null, Func<AssetId, RasterPixels?>? lent = null, float? pixelScale = null )
    {
        using var text = new SkiaTextLayoutEngine( primaryFont );
        using var bitmap = Bitmap( scene, backdrop, viewport, width, height, assets,
            metadata, text, antialiasing, stop, colors, pixelScale: pixelScale, lent: lent );

        return Png( bitmap, stop );
    }

    /// <summary>Paints a captured desktop and its marks at the raster's exact scale on each axis.</summary>
    public static byte[] RenderOverDesktop( Scene scene, Viewport viewport, int width, int height, Affine2 toPixels, AssetId desktop,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata, bool antialiasing, CancellationToken stop, InkColors? colors,
        Func<AssetId, RasterPixels?>? lent = null )
    {
        stop.ThrowIfCancellationRequested( );
        ValidateSize( width, height );

        using var text = new SkiaTextLayoutEngine( );
        var document = BuildDocument( scene, metadata, text, stop );
        using var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var images = new ImageSource( assets, lent: lent );
        using var canvas = new SKCanvas( bitmap );
        using var painter = new ShapePainter( text, images, ExportBudgets, stop: stop );
        painter.Antialiasing = antialiasing;
        painter.Colors = colors ?? InkColors.AsDrawn;
        painter.PaintOver( Backdrop.Live, viewport );

        text.BeginFrame( );
        canvas.Clear( SKColors.Black );
        canvas.Concat( new SKMatrix( toPixels.M11, toPixels.M21, toPixels.Dx, toPixels.M12, toPixels.M22, toPixels.Dy, 0, 0, 1 ) );
        painter.PaintBackgroundImage( canvas, desktop, RenderPrimitives.Rect( viewport.ToScreen( viewport.DesktopArea ) ) );
        painter.PaintDocument( canvas, document, viewport );
        canvas.Flush( );

        return Png( bitmap, stop );
    }

    /// <summary>Paints a captured desktop's pixels and its marks at the raster's exact scale on each axis without PNG encoding.</summary>
    public static RasterPixels RenderOverDesktop( Scene scene, Viewport viewport, Affine2 toPixels, AssetId desktop, RasterPixels pixels,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata, bool antialiasing, CancellationToken stop, InkColors? colors )
    {
        stop.ThrowIfCancellationRequested( );
        ValidateSize( pixels.Width, pixels.Height );
        if ( pixels.Bgra.Length != ( long ) pixels.Width * pixels.Height * BytesPerPixel )
        {
            throw new ArgumentException( "The desktop pixels do not match their size", nameof( pixels ) );
        }

        using var text = new SkiaTextLayoutEngine( );
        var document = BuildDocument( scene, metadata, text, stop );
        using var bitmap = new SKBitmap( pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var identity = viewport.Zoom == 1 && viewport.Pan == default;
        if ( identity )
        {
            pixels.Bgra.Span.CopyTo( bitmap.GetPixelSpan( ) );
        }

        var images = new ImageSource( assets, lent: asset => asset == desktop ? pixels : null );
        using var canvas = new SKCanvas( bitmap );
        using var painter = new ShapePainter( text, images, ExportBudgets, stop: stop );
        painter.Antialiasing = antialiasing;
        painter.Colors = colors ?? InkColors.AsDrawn;
        painter.PaintOver( Backdrop.Live, viewport );

        text.BeginFrame( );
        if ( !identity )
        {
            canvas.Clear( SKColors.Black );
        }

        canvas.Concat( new SKMatrix( toPixels.M11, toPixels.M21, toPixels.Dx, toPixels.M12, toPixels.M22, toPixels.Dy, 0, 0, 1 ) );
        if ( !identity )
        {
            painter.PaintBackgroundImage( canvas, desktop, RenderPrimitives.Rect( viewport.ToScreen( viewport.DesktopArea ) ) );
        }

        painter.PaintDocument( canvas, document, viewport );
        canvas.Flush( );

        stop.ThrowIfCancellationRequested( );
        var bytes = bitmap
            .GetPixelSpan( )
            .ToArray( );

        return new( bitmap.Width, bitmap.Height, bytes );
    }

    /// <summary>
    /// The page as <paramref name="viewport"/> shows it over a captured desktop. The desktop comes in and the picture goes out as opaque pixels,
    /// so nothing is compressed between them. The view or the backdrop shows the desktop by its id, <paramref name="desktop"/>; a board is laid
    /// over the desktop, which its transparent parts let through.
    /// </summary>
    public static RasterPixels RenderOverDesktop( Scene scene, Backdrop backdrop, Viewport viewport, AssetId desktop, RasterPixels pixels,
        Func<AssetId, ReadOnlyMemory<byte>?> assets, Func<AssetId, AssetInfo?> metadata, bool antialiasing, CancellationToken stop, InkColors? colors )
    {
        ValidateSize( pixels.Width, pixels.Height );
        if ( pixels.Bgra.Length != ( long ) pixels.Width * pixels.Height * BytesPerPixel )
        {
            throw new ArgumentException( "The desktop pixels do not match their size", nameof( pixels ) );
        }

        using var text = new SkiaTextLayoutEngine( );
        using var page = Bitmap( scene, backdrop, viewport, pixels.Width, pixels.Height, assets, metadata, text, antialiasing, stop, colors,
            lent: asset => asset == desktop ? pixels : null );

        using var opaque = new SKBitmap( pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Opaque );
        if ( backdrop.IsLive )
        {
            opaque.Erase( SKColors.Black );
        }
        else
        {
            pixels.Bgra.Span.CopyTo( opaque.GetPixelSpan( ) );
        }

        // Skia draws immutable pixels in place; it copies those of a bitmap that may still change.
        page.SetImmutable( );
        using ( var canvas = new SKCanvas( opaque ) )
        {
            canvas.DrawBitmap( page, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest ) );
        }

        stop.ThrowIfCancellationRequested( );
        var bytes = opaque
            .GetPixelSpan( )
            .ToArray( );

        return new( opaque.Width, opaque.Height, bytes );
    }

    /// <summary>
    /// The export as a PNG, handed to <paramref name="finish"/> with the pixels it was encoded from, so that a caller that also needs them,
    /// such as the review's preview, reads them instead of decoding the PNG. The pixels are immutable and lent for the call only.
    /// </summary>
    /// <param name="lent">The pixels of images already decoded, such as a captured desktop; the others are decoded from their assets.</param>
    public static T Render<T>( Scene scene, Backdrop backdrop, Viewport viewport, int width, int height, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, Func<byte[], SKBitmap, T> finish, bool antialiasing = true, CancellationToken stop = default,
        InkColors? colors = null, Func<AssetId, RasterPixels?>? lent = null )
    {
        using var text = new SkiaTextLayoutEngine( );
        using var bitmap = Bitmap( scene, backdrop, viewport, width, height, assets, metadata, text, antialiasing, stop, colors, lent: lent );
        var png = Png( bitmap, stop );

        return Lend( png, bitmap, finish, stop );
    }

    /// <summary>
    /// Lends <paramref name="pixels"/>, made immutable, to <paramref name="finish"/> with the PNG encoded from them, unless the export is cancelled
    /// by then: the encode checks before it copies the PNG out, and a cancel during the copy must not start <paramref name="finish"/> either.
    /// </summary>
    internal static T Lend<T>( byte[] png, SKBitmap pixels, Func<byte[], SKBitmap, T> finish, CancellationToken stop )
    {
        // Skia draws immutable pixels in place; it copies those of a bitmap that may still change.
        pixels.SetImmutable( );
        stop.ThrowIfCancellationRequested( );

        return finish( png, pixels );
    }

    private static byte[] Png( SKBitmap bitmap, CancellationToken stop )
    {
        using var pixmap = bitmap.PeekPixels( );
        if ( pixmap is null )
        {
            throw new InvalidOperationException( "The rendered bitmap has no pixels" );
        }

        using var encoded = pixmap.Encode( FastPng );
        if ( encoded is null )
        {
            throw new InvalidOperationException( "The rendered bitmap could not be encoded" );
        }

        stop.ThrowIfCancellationRequested( );

        return encoded.ToArray( );
    }

    /// <summary>The page's backdrop and shapes in <paramref name="viewport"/>, at <paramref name="width"/> pixels across, in a colour profile.</summary>
    /// <param name="borrowedImages">Images decoded and owned elsewhere, drawn in place of decoding the assets.</param>
    /// <param name="borrowedScales">How much smaller than its picture each borrowed image is; none is without it.</param>
    /// <param name="lent">The pixels of images already decoded, such as a captured desktop; the others are decoded from their assets.</param>
    /// <param name="pending">Whether a missing image is still on its way, so that nothing is drawn for it; none is without it.</param>
    internal static SKBitmap Bitmap( Scene scene, Backdrop backdrop, Viewport viewport, int width, int height, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, SkiaTextLayoutEngine text, bool antialiasing, CancellationToken stop, InkColors? colors = null,
        Func<AssetId, SKImage?>? borrowedImages = null, float? pixelScale = null, Func<AssetId, Vector2>? borrowedScales = null,
        Func<AssetId, RasterPixels?>? lent = null, Func<AssetId, bool>? pending = null )
    {
        stop.ThrowIfCancellationRequested( );
        ValidateSize( width, height );

        var document = BuildDocument( scene, metadata, text, stop );
        var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var guard = new FailureGuard<SKBitmap>( bitmap );
        var images = new ImageSource( assets, pending: pending, borrowed: borrowedImages, copyScale: borrowedScales, lent: lent );

        // The painter is disposed before the bitmap is kept, so a failure while it is disposed still disposes the bitmap.
        using ( var painter = new ShapePainter( text, images, ExportBudgets, stop: stop ) )
        {
            painter.Antialiasing = antialiasing;
            painter.Colors = colors ?? InkColors.AsDrawn;
            text.BeginFrame( );

            var page = new OneShotPage( painter, new( painter, images ) );
            page.Paint( bitmap, document, backdrop, viewport, pixelScale ?? TargetPixelSize.ScaleFor( viewport.Size, width, height ) );
        }

        stop.ThrowIfCancellationRequested( );
        guard.Keep( );

        return bitmap;
    }

    internal static void ValidateSize( int width, int height )
    {
        if ( width <= 0 || height <= 0 || ( long ) width * height > MaxPixels )
        {
            throw new ArgumentException( "Export exceeds the pixel limit" );
        }
    }

    private static DocumentVisual BuildDocument( Scene scene, Func<AssetId, AssetInfo?> metadata, SkiaTextLayoutEngine text, CancellationToken stop )
    {
        var kinds = KindCatalog.Create( );
        var context = new ShapeContext( text, metadata );
        var shapes = ImmutableArray.CreateBuilder<DisplayNode>( scene.Shapes.Length );
        foreach ( var shape in scene.Shapes )
        {
            stop.ThrowIfCancellationRequested( );
            shapes.Add( DocumentNodes.Node( shape, kinds, context ) );
        }

        return new( shapes.MoveToImmutable( ), null );
    }
}
