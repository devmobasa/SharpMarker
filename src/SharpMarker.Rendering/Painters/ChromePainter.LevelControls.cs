using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    /// <summary>Inline Pen feel levels use the panel's theme colours and the shared hit rectangles; warmed painting creates no paths.</summary>
    private void LevelControl( SKCanvas canvas, SKRect bounds, WidgetVisual widget, SliderVisual slider )
    {
        var box = new Rect2( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom );
        _context.Text( canvas, _paint, widget.Label, RenderPrimitives.Rect( LevelControlLayout.Caption( box ) ), Muted, LevelPaint.CaptionFontPixels );
        if ( slider.Presentation == SliderPresentation.Stepper )
        {
            LevelButton( canvas, LevelControlLayout.Decrease( box ), "−", slider.Fraction > 0 );
            LevelButton( canvas, LevelControlLayout.Increase( box ), "+", slider.Fraction < 1 );
            var row = LevelControlLayout.Controls( box );
            _context.Text( canvas, _paint, slider.Readout, RenderPrimitives.Rect( row ), Ink, LevelPaint.ValueFontPixels, LabelAlign.Center,
                LevelPaint.ValueFontWeight );
        }
        else
        {
            LevelBars( canvas, box, slider );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, RenderPrimitives.Rect( LevelControlLayout.Controls( box ) ) );
        }
    }

    private void LevelButton( SKCanvas canvas, Rect2 bounds, string label, bool enabled )
    {
        var box = RenderPrimitives.Rect( bounds );
        ChromeContext.Plate( canvas, _paint, box, Raised, LevelPaint.ButtonRadiusPixels );
        _context.Text( canvas, _paint, label, box, enabled ? Ink : Muted, LevelPaint.ValueFontPixels, LabelAlign.Center, LevelPaint.ValueFontWeight );
    }

    private void LevelBars( SKCanvas canvas, Rect2 bounds, SliderVisual slider )
    {
        var maximum = ( int ) slider.Maximum;
        var value = ( int ) MathF.Round( slider.Fraction * maximum );
        _paint.Style = SKPaintStyle.Fill;
        for ( var level = 0; level <= maximum; level++ )
        {
            var slot = LevelControlLayout.Bar( bounds, level, maximum );
            _paint.Color = level <= value ? Accent : UnlitBar;
            if ( level == 0 )
            {
                canvas.DrawCircle( slot.Center.X, slot.Center.Y, LevelPaint.ZeroRadiusPixels, _paint );
            }
            else
            {
                var bar = new SKRect( slot.Left + LevelPaint.BarInsetPixels, slot.Center.Y - LevelPaint.BarHalfHeightPixels,
                    slot.Right - LevelPaint.BarInsetPixels, slot.Center.Y + LevelPaint.BarHalfHeightPixels );
                canvas.DrawRoundRect( bar, LevelPaint.BarRadiusPixels, LevelPaint.BarRadiusPixels, _paint );
            }
        }
    }
}

file static class LevelPaint
{
    internal const int CaptionFontPixels = 10;

    internal const int ValueFontPixels = 13;

    internal const int ValueFontWeight = 700;

    internal const int ButtonRadiusPixels = 4;

    internal const int ZeroRadiusPixels = 4;

    internal const int BarInsetPixels = 2;

    internal const int BarHalfHeightPixels = 4;

    internal const int BarRadiusPixels = 3;
}
