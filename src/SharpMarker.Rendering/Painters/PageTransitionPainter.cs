using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Two fixed-size snapshots. Motion only composites them; it never re-renders a document at each intermediate size.</summary>
internal sealed class PageTransitionPainter( SkiaTextLayoutEngine text, Func<AssetId, SKImage?> images ) : IDisposable
{
    private PageTransitionVisual? _source;

    private SKImage? _before;

    private SKImage? _after;

    private readonly SKPaint _paint = new( );

    private readonly SKPaint _clear = new( ) { BlendMode = SKBlendMode.Src, Color = SKColors.Transparent };

    private InkColors? _colors;

    private float _scale;

    private bool _antialiasing;

    /// <summary>Preserves the outgoing backdrop before painting the new page replaces its borrowed decode.</summary>
    internal void Prepare( PageTransitionVisual visual, float scale, InkColors colors, bool antialiasing )
    {
        if ( HasSnapshotSource( visual, scale, colors, antialiasing ) )
        {
            return;
        }

        DisposeSnapshots( );
        _colors = colors;
        _scale = scale;
        _antialiasing = antialiasing;
        _before = Snapshot( visual.Previous, visual.Before, visual.PreviousView );

        // The source is the key the next frame compares: it is set only once its snapshot exists, so a snapshot that throws is taken again.
        _source = visual;
    }

    private bool HasSnapshotSource( PageTransitionVisual visual, float scale, InkColors colors, bool antialiasing ) =>
        _source is { } source && source.Previous == visual.Previous && source.Next == visual.Next && source.Before == visual.Before &&
        source.After == visual.After && source.PreviousView == visual.PreviousView && source.NextView == visual.NextView &&
        _scale == scale && _colors == colors && _antialiasing == antialiasing;

    internal void Paint( SKCanvas canvas, Rect2 bounds, PageTransitionVisual visual )
    {
        _after ??= Snapshot( visual.Next, visual.After, visual.NextView );
        canvas.ClipRect( RenderPrimitives.Rect( bounds ) );
        canvas.DrawRect( RenderPrimitives.Rect( bounds ), _clear );
        bounds = new( 0, 0, visual.NextView.Size.Width, visual.NextView.Size.Height );
        _paint.BlendMode = SKBlendMode.SrcOver;
        if ( visual.Card is { } card && !visual.FadeOnly )
        {
            Draw( canvas, _before!, bounds, PreviousOpacity( visual ), 0 );
            var target = ExpandCard( card, bounds, visual.Progress );
            Draw( canvas, _after!, target, visual.Progress, 0 );
        }
        else if ( visual.FadeOnly )
        {
            // Add complementary premultiplied snapshots over the cleared region so a shared opaque desktop stays opaque.
            _paint.BlendMode = SKBlendMode.Plus;
            Draw( canvas, _before!, bounds, 1 - visual.Progress, 0 );
            Draw( canvas, _after!, bounds, visual.Progress, 0 );
        }
        else
        {
            Draw( canvas, _before!, bounds, 1, -visual.Direction * visual.Progress * bounds.Width );
            Draw( canvas, _after!, bounds, 1, visual.Direction * (1 - visual.Progress) * bounds.Width );
        }
    }

    /// <summary>
    /// How much of the page left shows under the card growing into the new one. Toward a page with paper of its own it stays whole, and the
    /// card covers it as it finishes: fading it would let the desktop show through both papers. Toward the live desktop it fades, so its
    /// ink goes as the desktop comes back.
    /// </summary>
    private static float PreviousOpacity( PageTransitionVisual visual ) => visual.After.IsLive ? 1 - visual.Progress : 1;

    private static Rect2 ExpandCard( Rect2 card, Rect2 canvas, float progress ) => new(
        card.Left + (canvas.Left - card.Left) * progress, card.Top + (canvas.Top - card.Top) * progress,
        card.Right + (canvas.Right - card.Right) * progress, card.Bottom + (canvas.Bottom - card.Bottom) * progress );

    /// <summary>A page as it shows, kept as an immutable image: drawing it on every frame of the motion shares its pixels instead of copying them.</summary>
    private SKImage Snapshot( Scene scene, Backdrop backdrop, Viewport view )
    {
        var size = TargetPixelSize.For( view.Size, _scale );
        var colors = _colors!.OverScreen( view );
        using var bitmap = DocumentRaster.Bitmap( scene, backdrop, view, size.Width, size.Height, _ => null, _ => null,
            text, _antialiasing, CancellationToken.None, colors, borrowedImages: images, pixelScale: _scale );

        bitmap.SetImmutable( );

        return SKImage.FromBitmap( bitmap );
    }

    private void Draw( SKCanvas canvas, SKImage image, Rect2 bounds, float opacity, float offset )
    {
        _paint.Color = SKColors.White.WithAlpha( ( byte ) Math.Clamp( MathF.Round( opacity * byte.MaxValue ), 0, byte.MaxValue ) );
        var target = new SKRect( bounds.Left + offset, bounds.Top, bounds.Right + offset, bounds.Bottom );
        canvas.DrawImage( image, target, new SKSamplingOptions( SKFilterMode.Linear ), _paint );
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
