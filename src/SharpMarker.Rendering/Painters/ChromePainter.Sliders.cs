using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;
using WidgetSlider = SharpMarker.Interaction.Widgets.Slider;

namespace SharpMarker.Rendering.Painters;

/// <summary>Wayscriber's style row slider and the box its value is typed in.</summary>
internal sealed partial class ChromePainter
{
    private SKColor TrackInk => _context.Palette.TrackInk;

    private SKColor TickInk => Edge( 115 );

    /// <summary>
    /// A rounded 8 px track filled to the knob, faint ticks where the knob sits at those values, a 7 px knob, and the value chip
    /// beside it, lighter on hover.
    /// </summary>
    private void CompactSlider( SKCanvas canvas, SKRect bounds, WidgetVisual widget, SliderVisual slider )
    {
        var area = new Rect2( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom );
        var travel = WidgetSlider.CompactTrack( area );
        var radius = WidgetSlider.KnobRadius;
        var y = travel.Top;
        var track = new SKRect( travel.Left - radius, y - 4, travel.Right + radius, y + 4 );
        var knob = travel.Left + Math.Clamp( slider.Fraction, 0, 1 ) * (travel.Right - travel.Left);
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = TrackInk;
        canvas.DrawRoundRect( track, 4, 4, _paint );
        _paint.Color = Accent.WithAlpha( 140 );
        canvas.DrawRoundRect( new SKRect( track.Left, track.Top, MathF.Max( track.Left + 8, knob ), track.Bottom ), 4, 4, _paint );
        _paint.Color = TickInk;
        foreach ( var tick in slider.Ticks )
        {
            var ratio = MathF.Pow( Math.Clamp( (tick - slider.Minimum) / MathF.Max( 1, slider.Maximum - slider.Minimum ), 0, 1 ),
                1 / WidgetSlider.Exponent( slider.Minimum, slider.Maximum, slider.Curve ) );

            canvas.DrawRect( MathF.Round( travel.Left + ratio * (travel.Right - travel.Left) ) - 0.5f, y - 3, 1, 6, _paint );
        }

        _paint.Color = Accent.WithAlpha( 230 );
        canvas.DrawCircle( knob, y, radius, _paint );
        var chip = RenderPrimitives.Rect( WidgetSlider.CompactEntry( area ) );
        ChromeContext.Plate( canvas, _paint, chip, widget is { Hovered: true } or { Focused: true } ? RaisedHover : Raised, 6 );
        if ( widget.Focused )
        {
            FocusRing( canvas, chip );
        }

        _context.Text( canvas, _paint, slider.Readout, ChromeContext.Inset( chip, 2, 0 ), Ink, slider.Mixed ? 11 : 13, LabelAlign.Center,
            700 );
    }

    /// <summary>
    /// The value's typing box: the setting's name, a field with the digits typed so far, or the current ones selected so the first
    /// key replaces them, the unit after them, and how to finish.
    /// </summary>
    private void ValueEntry( SKCanvas canvas, SKRect bounds, ValueEntryVisual entry )
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor( 0, 0, 0, 56 );
        var shadow = bounds;
        shadow.Offset( 0, 2 );
        canvas.DrawRoundRect( shadow, 10, 10, _paint );
        _paint.Color = Panel;
        canvas.DrawRoundRect( bounds, 10, 10, _paint );
        _context.Hairline( canvas, _paint, bounds, 10 );
        _context.Text( canvas, _paint, entry.Title, new SKRect( bounds.Left + 12, bounds.Top + 10, bounds.Right - 12, bounds.Top + 30 ), Ink, 13, weight: 700 );
        var field = new SKRect( bounds.Left + 12, bounds.Top + 36, bounds.Right - 12, bounds.Top + 66 );
        ChromeContext.Plate( canvas, _paint, field, Raised, ChromeMetrics.ControlRadius );
        FocusRing( canvas, field );
        var typing = entry.Typed.Length > 0;
        var digits = typing ? entry.Typed : entry.Current;
        var width = digits.Length == 0 ? 0 : _context.Measure( digits, 14, 400 );
        var x = field.Left + 10;
        if ( !typing && digits.Length > 0 )
        {
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = Accent.WithAlpha( 102 );
            canvas.DrawRect( x - 1, field.MidY - 9, width + 2, 18, _paint );
        }

        _context.Text( canvas, _paint, digits, new SKRect( x, field.Top, field.Right - 8, field.Bottom ), Ink, 14 );
        _context.Text( canvas, _paint, entry.Unit, new SKRect( x + width + 1, field.Top, field.Right - 8, field.Bottom ), Muted, 14 );
        if ( typing || digits.Length == 0 )
        {
            // Whole pixels keep the thin caret crisp.
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = Ink;
            canvas.DrawRect( MathF.Round( x + width + (typing ? 1 : 0) ), MathF.Round( field.MidY - 8 ), 1.5f, 16, _paint );
        }

        _context.Text( canvas, _paint, entry.Hint, new SKRect( bounds.Left + 12, bounds.Top + 70, bounds.Right - 12, bounds.Bottom - 8 ), Muted, 11 );
    }
}
