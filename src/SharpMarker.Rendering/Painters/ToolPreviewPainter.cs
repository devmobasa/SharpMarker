using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The tool preview bubble: a translucent themed plate with a soft shadow and a hairline, the tool's icon in neutral ink, and a dot in
/// the tool's colour with a contrasting ring. Both theme filters are kept, so repainting and changing the theme allocate nothing.
/// </summary>
internal sealed class ToolPreviewPainter( ChromeContext context ) : IDisposable
{
    private const float PreviewRadius = 8;

    private const byte PreviewHairlineAlpha = 26;

    /// <summary>Dots brighter than this Rec. 709 luminance take the dark ring, darker ones the light ring, as in Wayscriber.</summary>
    private const float PreviewRingThreshold = 0.6f;

    private static readonly SKColor PreviewShadow = new( 0, 0, 0, 89 );

    private static readonly SKColor PreviewRingLight = new( 255, 255, 255, 235 );

    private static readonly SKColor PreviewRingDark = new( 0, 0, 0, 184 );

    private readonly SKColorFilter _previewDarkTint = SKColorFilter.CreateBlendMode( ChromePalette.Dark.ToolPreviewInk, SKBlendMode.SrcIn );

    private readonly SKColorFilter _previewLightTint = SKColorFilter.CreateBlendMode( ChromePalette.Light.ToolPreviewInk, SKBlendMode.SrcIn );

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    internal void Paint( SKCanvas canvas, SKRect bounds, ToolPreviewVisual visual )
    {
        context.ResetPaint( _paint );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = PreviewShadow;
        canvas.DrawRoundRect( SKRect.Create( bounds.Left + 1, bounds.Top + 1.5f, bounds.Width, bounds.Height ), PreviewRadius, PreviewRadius, _paint );
        _paint.Color = context.Palette.ToolPreviewPanel;
        canvas.DrawRoundRect( bounds, PreviewRadius, PreviewRadius, _paint );

        var hairline = bounds;
        hairline.Inflate( -0.5f, -0.5f );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        _paint.Color = context.Edge( PreviewHairlineAlpha );
        canvas.DrawRoundRect( hairline, PreviewRadius - 0.5f, PreviewRadius - 0.5f, _paint );

        PreviewIcon( canvas, visual.Icon, new( bounds.Left + ToolPreviewVisual.Padding, bounds.MidY - ToolPreviewVisual.IconSize / 2 ) );
        PreviewDot( canvas, bounds, visual );
    }

    /// <summary>The icon, recorded once like the toolbar's, tinted by the theme's kept filter.</summary>
    private void PreviewIcon( SKCanvas canvas, string key, SKPoint origin )
    {
        if ( context.IconPicture( key ) is not { } picture )
        {
            return;
        }

        // The picture is drawn through a layer that the paint's alpha fades, so the paint is opaque and the tint alone colours the icon.
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = SKColors.White;
        _paint.ColorFilter = context.Light ? _previewLightTint : _previewDarkTint;
        using var scope = new CanvasScope( canvas );
        canvas.Translate( origin.X, origin.Y );
        canvas.Scale( ToolPreviewVisual.IconSize / 24 );
        canvas.DrawPicture( picture, _paint );
        _paint.ColorFilter = null;
    }

    /// <summary>The dot at the tool's width, in its colour or neutral, with a one-pixel ring that contrasts with the dot.</summary>
    private void PreviewDot( SKCanvas canvas, SKRect bounds, ToolPreviewVisual visual )
    {
        var color = visual.Neutral ? context.Palette.ToolPreviewInk.WithAlpha( byte.MaxValue ) : new SKColor( visual.Color.R, visual.Color.G, visual.Color.B );
        var radius = visual.DotDiameter / 2;
        var x = bounds.Left + ToolPreviewVisual.Padding + ToolPreviewVisual.IconSize + ToolPreviewVisual.Gap + radius;

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = color;
        canvas.DrawCircle( x, bounds.MidY, radius, _paint );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        _paint.Color = Luminance( color ) > PreviewRingThreshold ? PreviewRingDark : PreviewRingLight;
        canvas.DrawCircle( x, bounds.MidY, radius + 0.5f, _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    private static float Luminance( SKColor color ) => (0.2126f * color.Red + 0.7152f * color.Green + 0.0722f * color.Blue) / byte.MaxValue;

    public void Dispose( )
    {
        _previewDarkTint.Dispose( );
        _previewLightTint.Dispose( );
        _paint.Dispose( );
    }
}
