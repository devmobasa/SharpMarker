using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>
/// Paints one page once, straight into the pixels it is wanted in: an export, a copy or a picture for a page switch. The composer keeps a
/// raster of the page, and one of the picture beneath it, for the frames that follow; a picture painted once has none, so it holds only its
/// own pixels. They are those of a frame that shows the page alone.
/// </summary>
internal sealed class OneShotPage( ShapePainter shapes, BackdropPainter backdrops )
{
    internal void Paint( SKBitmap target, DocumentVisual document, Backdrop backdrop, Viewport viewport, float scale )
    {
        FrameComposer.ValidateTarget( target, viewport, scale );

        var shown = shapes.Colors.Shown( backdrop );
        var full = new DamageRegions( );
        full.Add( new Rect2( 0, 0, target.Width, target.Height ) );

        PaintBackdrop( target, shown, viewport, scale );
        using var canvas = new SKCanvas( target );
        using ( var clip = new DamageClip( full ) )
        {
            shapes.PaintOver( shown, viewport );
            shapes.PaintDamagedDocument( canvas, document, viewport, scale, target.Info, clip );
        }

        canvas.Flush( );
        MapColors( canvas, target, full );
        shapes.EndFrame( );
    }

    private void PaintBackdrop( SKBitmap target, Backdrop shown, Viewport viewport, float scale )
    {
        var origin = BackdropPainter.Placement( viewport, scale );
        if ( BackdropPainter.ImageOf( shown, viewport ) is { } asset )
        {
            backdrops.PaintImage( target, asset, shown, viewport, scale, origin );

            return;
        }

        using var canvas = new SKCanvas( target );
        canvas.Clear( SKColors.Transparent );
        backdrops.Paint( canvas, shown, viewport, scale, origin );
    }

    /// <summary>A custom profile that maps the canvas maps the whole page; one for the interface alone has nothing here to map.</summary>
    private void MapColors( SKCanvas canvas, SKBitmap target, DamageRegions full )
    {
        if ( !shapes.Colors.ApplyToCanvas )
        {
            return;
        }

        var profile = new ProfileComposite( );
        profile.BeforeChrome( canvas, target, full, shapes.Colors );
        profile.AfterChrome( canvas, target, full, shapes.Colors );
    }
}
