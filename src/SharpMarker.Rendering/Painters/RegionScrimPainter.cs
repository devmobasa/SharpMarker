using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Text;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The region picker over the frozen desktop, after wayscriber's, and the scan band while Copy text from screen reads.</summary>
internal sealed class RegionScrimPainter( ChromeContext context ) : IDisposable
{
    private static readonly float[] BandStops = [0, 0.5f, 1];

    private const float SizeLabelRadius = 6;

    private const float ShortestCornerArm = 4;

    private const float LongestCornerArm = 20;

    /// <summary>The corner marks' width, three pixels.</summary>
    private const float CornerArmWidth = 3;

    /// <summary>
    /// How far a region's outline and corner marks reach from its edge, across it and past its ends: the longest mark, half its width and a
    /// pixel of smoothing.
    /// </summary>
    internal const float RegionEdgeReach = LongestCornerArm + CornerArmWidth / 2 + 1;

    private const float CandidateInset = 0.5f;

    private const byte CandidateFrameAlpha = 87;

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKColor Panel => context.Panel;

    private SKColor Ink => context.Ink;

    private SKColor Accent => context.Accent;

    /// <summary>A scrim with a hole over the selection, an outline with corner marks, and the legend where the eyedropper's sits.</summary>
    internal void Paint( SKCanvas canvas, SKRect bounds, ScreenRegionVisual visual )
    {
        context.ResetPaint( _paint );
        _paint.Color = new SKColor( 5, 8, 13, 89 );
        var hole = visual.Region is { } region ? SKRect.Intersect( bounds, RenderPrimitives.Rect( region ) ) : SKRect.Empty;
        Scrim( canvas, bounds, hole );

        Candidates( canvas, visual.Candidates );
        if ( !hole.IsEmpty && visual.Window )
        {
            // The window a click would pick: an accent outline, without the corner marks of a region being dragged.
            _paint.Color = Accent;
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2;
            canvas.DrawRect( SKRect.Inflate( hole, -1, -1 ), _paint );
            _paint.Style = SKPaintStyle.Fill;
        }
        else if ( !hole.IsEmpty )
        {
            _paint.Color = context.Edge( byte.MaxValue );
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1;
            canvas.DrawRect( hole, _paint );
            var arm = CornerArm( hole );
            _paint.StrokeWidth = CornerArmWidth;
            Corner( canvas, hole.Left, hole.Top, arm, arm );
            Corner( canvas, hole.Right, hole.Top, -arm, arm );
            Corner( canvas, hole.Right, hole.Bottom, -arm, -arm );
            Corner( canvas, hole.Left, hole.Bottom, arm, -arm );
            _paint.Style = SKPaintStyle.Fill;
        }

        if ( visual is { Size: { } size, SizeBounds: { } chip } )
        {
            SizeLabel( canvas, RenderPrimitives.Rect( chip ), size );
        }

        if ( visual.Legend is { } legend )
        {
            var hint = RenderPrimitives.Rect( HintStrip.In( new( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ) ) );
            _paint.Color = Panel;
            canvas.DrawRoundRect( hint, 7, 7, _paint );
            context.Label( canvas, _paint, legend, hint, Ink, centered: true );
        }
    }

    /// <summary>The length of a dragged region's corner marks: a quarter of its shorter side, from 4 to 20 pixels.</summary>
    internal static float CornerArm( SKRect hole ) => Math.Clamp( MathF.Min( hole.Width, hole.Height ) / 4, ShortestCornerArm, LongestCornerArm );

    /// <summary>
    /// The scrim as one rectangle with the hole clipped out, as wayscriber fills it with one even-odd path. Four rectangles would overlap where
    /// a hole edge falls between pixels, and their smoothed edges would add up to a seam across the whole output.
    /// </summary>
    private void Scrim( SKCanvas canvas, SKRect bounds, SKRect hole )
    {
        using var scope = new CanvasScope( canvas );
        if ( !hole.IsEmpty )
        {
            canvas.ClipRect( hole, SKClipOperation.Difference, antialias: true );
        }

        canvas.DrawRect( bounds, _paint );
    }

    /// <summary>A faint frame around every window that keys can choose, as wayscriber frames its window targets.</summary>
    private void Candidates( SKCanvas canvas, ImmutableArray<Rect2> windows )
    {
        if ( windows.IsDefaultOrEmpty )
        {
            return;
        }

        _paint.Color = context.Edge( CandidateFrameAlpha );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        foreach ( var window in windows )
        {
            canvas.DrawRect( SKRect.Inflate( RenderPrimitives.Rect( window ), -CandidateInset, -CandidateInset ), _paint );
        }

        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>The badge by a shape being dragged, which says its size.</summary>
    internal void SizeBadge( SKCanvas canvas, SKRect chip, string size )
    {
        context.ResetPaint( _paint );
        SizeLabel( canvas, chip, size );
    }

    /// <summary>The panel and centred text of a size label: the measure tool's, and the badge by a shape being dragged.</summary>
    private void SizeLabel( SKCanvas canvas, SKRect chip, string size )
    {
        _paint.Color = Panel;
        canvas.DrawRoundRect( chip, SizeLabelRadius, SizeLabelRadius, _paint );
        context.Label( canvas, _paint, size, chip, Ink, centered: true );
    }

    private void Corner( SKCanvas canvas, float x, float y, float across, float down )
    {
        canvas.DrawLine( x, y, x + across, y, _paint );
        canvas.DrawLine( x, y, x, y + down, _paint );
    }

    /// <summary>
    /// A light tint over the region being read and a soft band <see cref="TextScanVisual.Band"/> of the way down it; the tint alone while
    /// the scan is still, as reduced motion shows it.
    /// </summary>
    internal void TextScan( SKCanvas canvas, SKRect bounds, TextScanVisual visual )
    {
        context.ResetPaint( _paint );
        _paint.Color = Accent.WithAlpha( 40 );
        canvas.DrawRect( bounds, _paint );
        if ( !visual.Still )
        {
            Band( canvas, bounds, visual.Band );
        }

        _paint.Color = Accent;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        canvas.DrawRect( new SKRect( bounds.Left + 0.5f, bounds.Top + 0.5f, bounds.Right - 0.5f, bounds.Bottom - 0.5f ), _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>The soft band, <paramref name="progress"/> of the way down the region.</summary>
    private void Band( SKCanvas canvas, SKRect bounds, float progress )
    {
        var band = Math.Clamp( bounds.Height * 0.35f, 18, 64 );
        var middle = bounds.Top - band / 2 + progress * (bounds.Height + band);
        using var shader = SKShader.CreateLinearGradient( new( 0, middle - band / 2 ), new( 0, middle + band / 2 ),
            [Accent.WithAlpha( 0 ), Accent.WithAlpha( 150 ), Accent.WithAlpha( 0 )], BandStops, SKShaderTileMode.Clamp );

        _paint.Shader = shader;
        canvas.DrawRect( new SKRect( bounds.Left, middle - band / 2, bounds.Right, middle + band / 2 ), _paint );
        _paint.Shader = null;
    }

    public void Dispose( ) => _paint.Dispose( );
}
