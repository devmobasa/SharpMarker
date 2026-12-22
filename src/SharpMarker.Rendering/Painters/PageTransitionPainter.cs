using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The page left and the page opened, as two pictures that motion only composites; it never paints a document at each intermediate size. Both
/// come from the pixels the composer keeps: a copy of what it showed before the switch, and what it shows now. A page it does not show sharp
/// at the wanted view is painted once for the motion.
/// </summary>
internal sealed class PageTransitionPainter( SkiaTextLayoutEngine text, Func<AssetId, SKImage?> images, Func<AssetId, Vector2>? scales = null ) : IDisposable
{
    private PageTransitionVisual? _source;

    private SKImage? _before;

    private SKImage? _after;

    private readonly SKPaint _paint = new( );

    private readonly SKPaint _clear = new( ) { BlendMode = SKBlendMode.Src, Color = SKColors.Transparent };

    private InkColors? _colors;

    private float _scale;

    private bool _antialiasing;

    /// <summary>The pictures that the page painted last went without, as they were still on their way.</summary>
    private readonly HashSet<AssetId> _missing = [];

    /// <summary>Prepares for the page switch among a frame's nodes; without one it lets go of the last switch's pages.</summary>
    internal void Prepare( ImmutableArray<DisplayNode> nodes, float scale, InkColors colors, bool antialiasing, ShownPage shown )
    {
        foreach ( var node in nodes )
        {
            if ( node.Payload is PageTransitionVisual transition )
            {
                Prepare( transition, scale, colors, antialiasing, shown );

                return;
            }
        }

        DisposeSnapshots( );
    }

    /// <summary>Keeps the page left, before painting the new one replaces its pixels and lets go of its pictures.</summary>
    /// <param name="shown">What the last frame showed; without it the page left is painted.</param>
    internal void Prepare( PageTransitionVisual visual, float scale, InkColors colors, bool antialiasing, ShownPage? shown = null )
    {
        if ( HasSnapshotSource( visual, scale, colors, antialiasing ) )
        {
            return;
        }

        DisposeSnapshots( );
        _colors = colors;
        _scale = scale;
        _antialiasing = antialiasing;
        _before = Copy( shown?.ImageOf( visual.Previous, colors.Shown( visual.Before ), visual.PreviousView, scale ) ) ??
                  Snapshot( visual.Previous, visual.Before, visual.PreviousView );

        // The source is the key the next frame compares: it is set only once its snapshot exists, so a snapshot that throws is taken again.
        _source = visual;
    }

    private bool HasSnapshotSource( PageTransitionVisual visual, float scale, InkColors colors, bool antialiasing ) =>
        _source is { } source && source.Previous == visual.Previous && source.Next == visual.Next && source.Before == visual.Before &&
        source.After == visual.After && source.PreviousView == visual.PreviousView && source.NextView == visual.NextView &&
        _scale == scale && _colors == colors && _antialiasing == antialiasing;

    /// <param name="next">The page opened as the composer shows it now, sharp at the view it opens in; without it the page is painted once.</param>
    internal void Paint( SKCanvas canvas, Rect2 bounds, PageTransitionVisual visual, SKImage? next = null )
    {
        var after = next ?? Opened( visual );
        using var scope = new CanvasScope( canvas );
        canvas.ClipRect( RenderPrimitives.Rect( bounds ) );
        if ( visual.Card is { } card && !visual.FadeOnly )
        {
            PaintCard( canvas, after, visual, card );

            return;
        }

        // Whole device pixels from here on: a page at its own size is copied, never resampled.
        var matrix = canvas.TotalMatrix;
        canvas.SetMatrix( SKMatrix.CreateTranslation( MathF.Round( matrix.TransX ), MathF.Round( matrix.TransY ) ) );
        var (width, height) = TargetPixelSize.For( visual.NextView.Size, _scale );
        var page = SKRect.Create( width, height );
        if ( visual.FadeOnly )
        {
            PaintFade( canvas, after, visual, page );
        }
        else
        {
            PaintSlide( canvas, after, visual, page );
        }
    }

    /// <summary>The page opened, painted once, and once more when a picture it went without has come.</summary>
    private SKImage Opened( PageTransitionVisual visual )
    {
        if ( _after is not null && HasMissingPictureCome( ) )
        {
            _after.Dispose( );
            _after = null;
        }

        return _after ??= Snapshot( visual.Next, visual.After, visual.NextView );
    }

    private bool HasMissingPictureCome( )
    {
        foreach ( var asset in _missing )
        {
            if ( images( asset ) is not null )
            {
                return true;
            }
        }

        return false;
    }

    private void PaintCard( SKCanvas canvas, SKImage after, PageTransitionVisual visual, Rect2 card )
    {
        var page = new Rect2( 0, 0, visual.NextView.Size.Width, visual.NextView.Size.Height );
        var target = ExpandCard( card, page, visual.Progress );

        canvas.DrawRect( RenderPrimitives.Rect( page ), _clear );
        Draw( canvas, _before!, RenderPrimitives.Rect( page ), SKBlendMode.SrcOver, PreviousOpacity( visual ) );
        Draw( canvas, after, RenderPrimitives.Rect( target ), SKBlendMode.SrcOver, visual.Progress );
    }

    /// <summary>The two pages side by side. They join at a whole pixel and cover the output, so nothing has to be cleared beneath them.</summary>
    private void PaintSlide( SKCanvas canvas, SKImage after, PageTransitionVisual visual, SKRect page )
    {
        var travelled = MathF.Round( visual.Progress * page.Width );

        Draw( canvas, _before!, SKRect.Create( -visual.Direction * travelled, 0, page.Width, page.Height ), SKBlendMode.Src );
        Draw( canvas, after, SKRect.Create( visual.Direction * (page.Width - travelled), 0, page.Width, page.Height ), SKBlendMode.Src );
    }

    /// <summary>
    /// Each page at its share of the whole. A page on an opaque board fades over the other, which is copied, and that gives the same mix for
    /// one blend instead of two.
    /// </summary>
    private void PaintFade( SKCanvas canvas, SKImage after, PageTransitionVisual visual, SKRect page )
    {
        if ( IsOpaque( visual.After ) )
        {
            Draw( canvas, _before!, page, SKBlendMode.Src );
            Draw( canvas, after, page, SKBlendMode.SrcOver, visual.Progress );
        }
        else if ( IsOpaque( visual.Before ) )
        {
            Draw( canvas, after, page, SKBlendMode.Src );
            Draw( canvas, _before!, page, SKBlendMode.SrcOver, 1 - visual.Progress );
        }
        else
        {
            // Add complementary premultiplied snapshots over the cleared region so a shared opaque desktop stays opaque.
            canvas.DrawRect( page, _clear );
            Draw( canvas, _before!, page, SKBlendMode.Plus, 1 - visual.Progress );
            Draw( canvas, after, page, SKBlendMode.Plus, visual.Progress );
        }
    }

    /// <summary>Whether the page covers the output: a colour is painted over all of it, beneath a picture too.</summary>
    private static bool IsOpaque( Backdrop backdrop ) => backdrop.Color is { A: byte.MaxValue };

    /// <summary>
    /// How much of the page left shows under the card growing into the new one. Toward a page with paper of its own it stays whole, and the
    /// card covers it as it finishes: fading it would let the desktop show through both papers. Toward the live desktop it fades, so its
    /// ink goes as the desktop comes back.
    /// </summary>
    private static float PreviousOpacity( PageTransitionVisual visual ) => visual.After.IsLive ? 1 - visual.Progress : 1;

    private static Rect2 ExpandCard( Rect2 card, Rect2 canvas, float progress ) => new(
        card.Left + (canvas.Left - card.Left) * progress, card.Top + (canvas.Top - card.Top) * progress,
        card.Right + (canvas.Right - card.Right) * progress, card.Bottom + (canvas.Bottom - card.Bottom) * progress );

    /// <summary>
    /// A page as it shows, kept as an immutable image: drawing it on every frame of the motion shares its pixels instead of copying them. It
    /// borrows the pictures already decoded, and shows nothing yet for one still on its way.
    /// </summary>
    private SKImage Snapshot( Scene scene, Backdrop backdrop, Viewport view )
    {
        _missing.Clear( );
        var size = TargetPixelSize.For( view.Size, _scale );
        // The frame maps the canvas once everything on it is painted, these pages included.
        var colors = _colors!
            .Unmapped( )
            .OverScreen( view );

        using var bitmap = DocumentRaster.Bitmap( scene, backdrop, view, size.Width, size.Height, _ => null, _ => null, text, _antialiasing,
            CancellationToken.None, colors, borrowedImages: Borrow, pixelScale: _scale, borrowedScales: scales, pending: _ => true );

        bitmap.SetImmutable( );

        return SKImage.FromBitmap( bitmap );
    }

    private SKImage? Borrow( AssetId asset )
    {
        var image = images( asset );
        if ( image is null )
        {
            _missing.Add( asset );
        }

        return image;
    }

    /// <summary>
    /// The kept pixels as an image of its own, or none. The raster paints the next page over them, and Skia would copy them then as well.
    /// </summary>
    private static SKImage? Copy( SKImage? shown )
    {
        if ( shown is null )
        {
            return null;
        }

        using var pixels = new SKBitmap( shown.Info );
        RasterBands.Draw( shown, pixels, 0, 0, 1, SKFilterMode.Nearest );
        pixels.SetImmutable( );

        return SKImage.FromBitmap( pixels );
    }

    /// <summary>
    /// Draws a page into <paramref name="target"/>: pixel for pixel at its own size, else scaled, as one left before the output changed size.
    /// </summary>
    private void Draw( SKCanvas canvas, SKImage image, SKRect target, SKBlendMode blend, float opacity = 1 )
    {
        var filter = image.Width == target.Width && image.Height == target.Height ? SKFilterMode.Nearest : SKFilterMode.Linear;
        _paint.BlendMode = blend;
        _paint.Color = SKColors.White.WithAlpha( ( byte ) Math.Clamp( MathF.Round( opacity * byte.MaxValue ), 0, byte.MaxValue ) );
        canvas.DrawImage( image, target, new SKSamplingOptions( filter ), _paint );
    }

    internal void DisposeSnapshots( )
    {
        _before?.Dispose( );
        _after?.Dispose( );
        _before = null;
        _after = null;
        _source = null;
    }

    public void Dispose( )
    {
        DisposeSnapshots( );
        _paint.Dispose( );
        _clear.Dispose( );
    }
}
