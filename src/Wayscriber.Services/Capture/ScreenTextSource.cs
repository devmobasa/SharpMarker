using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;

namespace Wayscriber.Services.Capture;

/// <summary>
/// What copy text from screen reads: the frozen desktop with the page's redactions over it, each filled as a secure redaction whatever its
/// style, so text that a redaction hides is never read, not even through a light blur. A page without redactions, or a board that covers
/// the desktop, leaves the desktop as it was frozen. Made where the region was picked, before the worker that reads the desktop starts.
/// </summary>
public sealed class ScreenTextSource
{
    private const long MaxPixels = 64L * 1024 * 1024;

    private readonly Cover? _cover;

    /// <param name="shown">The session on screen, whose active page lies over the desktop: during the tour, the practice drawing.</param>
    /// <param name="viewport">The view the region was picked in.</param>
    /// <param name="desktop">The frozen desktop that recognition reads.</param>
    public ScreenTextSource( Session shown, Viewport viewport, AssetId desktop )
    {
        _cover = CoverFor( shown, viewport, desktop );
    }

    /// <param name="desktop">The frozen desktop as a PNG, which spans the viewport.</param>
    public ReadOnlyMemory<byte> Covered( ReadOnlyMemory<byte> desktop, CancellationToken stop )
    {
        if ( _cover is not { } cover )
        {
            return desktop;
        }

        var size = SKBitmap.DecodeBounds( desktop.Span );
        if ( size.Width <= 0 || size.Height <= 0 )
        {
            return desktop;
        }

        return Render( cover, desktop, size.Width, size.Height, stop );
    }

    /// <summary>The same for a frozen desktop held as pixels; none when the desktop pixels are invalid.</summary>
    public RasterPixels? Covered( RasterPixels desktop, CancellationToken stop )
    {
        if ( _cover is not { } cover )
        {
            return desktop;
        }

        if ( desktop.Width <= 0 ||
             desktop.Height <= 0 ||
             ( long ) desktop.Width * desktop.Height > MaxPixels ||
             desktop.Bgra.Length != ( long ) desktop.Width * desktop.Height * CapturePixels.BytesPerPixel )
        {
            return null;
        }

        var toPixels = Affine2.Scale( desktop.Width / cover.View.Size.Width, desktop.Height / cover.View.Size.Height );

        return DocumentRaster.RenderOverDesktop( cover.Page, cover.View, toPixels, cover.Desktop, desktop, _ => null, _ => null, antialiasing: true,
            stop, colors: null );
    }

    /// <summary>The page with only its redactions, laid over the frozen desktop; none when no redaction lies over it.</summary>
    private static Cover? CoverFor( Session shown, Viewport viewport, AssetId desktop )
    {
        var scene = shown.Document.Active;
        var backdrop = shown.Document.BackdropOf( scene );
        var redactions = Secured( scene.Shapes );
        if ( redactions.IsEmpty || !backdrop.IsLive )
        {
            return null;
        }

        // Picker coordinates belong to the desktop at 100%, on this monitor's part of the canvas, even when it was picked through a zoom.
        var original = viewport.Reset( ) with { Frozen = new( desktop, true ) };

        return new( scene with { Shapes = redactions }, original, desktop );
    }

    /// <summary>The page's redactions, a blurred or pixelated one filled as a secure redaction.</summary>
    private static ImmutableArray<Shape> Secured( ImmutableArray<Shape> shapes ) =>
    [
        .. shapes
            .Where( RedactionKind.Hides )
            .Select( RedactionKind.Secured )
    ];

    /// <summary>
    /// The desktop at its own pixels with the redactions over it. Each axis keeps its own scale: a display at a fractional scale can round its
    /// width and height apart, so that no single scale from the view gives both.
    /// </summary>
    private static byte[] Render( Cover cover, ReadOnlyMemory<byte> desktop, int width, int height, CancellationToken stop )
    {
        ReadOnlyMemory<byte>? Read( AssetId asset ) => asset == cover.Desktop ? desktop : null;

        var toPixels = Affine2.Scale( width / cover.View.Size.Width, height / cover.View.Size.Height );

        return DocumentRaster.RenderOverDesktop( cover.Page, cover.View, width, height, toPixels, cover.Desktop, Read, _ => null, antialiasing: true,
            stop, colors: null );
    }

    /// <param name="Page">The active page with only its redactions.</param>
    /// <param name="View">The view at 100% that lays the page over the frozen desktop.</param>
    /// <param name="Desktop">The frozen desktop's asset.</param>
    private readonly record struct Cover( Scene Page, Viewport View, AssetId Desktop );
}
