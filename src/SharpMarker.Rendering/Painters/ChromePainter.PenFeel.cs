using SharpMarker.Domain;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Wayscriber's Pen feel: its chip in the style row and the popover under it.</summary>
internal sealed partial class ChromePainter
{
    private SKColor UnlitBar => _context.Palette.UnlitBar;

    private SKColor HoveredBar => _context.Palette.HoveredBar;

    private SKColor PreviewWell => _context.Palette.PreviewWell;

    /// <summary>A chip that opens a popover, as "Pen feel ▾": its bold label and a small down caret, accent while the popover is open.</summary>
    private void Dropdown( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        // Inset in its cell as a value chip is, so the row keeps even gaps and edges.
        var plate = ChromeContext.Inset( bounds, 4, 5 );
        var open = widget.Checked == true;
        _paint.Style = SKPaintStyle.Fill;
        if ( open )
        {
            _paint.Color = Accent.WithAlpha( 70 );
            canvas.DrawRoundRect( ChromeContext.Inset( plate, -2, -2 ), 8, 8, _paint );
        }

        ChromeContext.Plate( canvas, _paint, plate,
            open ? Accent : widget.Pressed ? PressedPlate : widget is { Hovered: true } or { Focused: true } ? RaisedHover : Raised, 6 );
        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        var width = _context.Measure( widget.Label, 13, 700 );
        var left = plate.MidX - (width + 13) / 2;
        var ink = open ? SKColors.White : Ink;
        _context.Text( canvas, _paint, widget.Label, new SKRect( left, plate.Top, left + width + 1, plate.Bottom ), ink, 13, weight: 700 );
        using var builder = new SKPathBuilder( );
        builder.MoveTo( left + width + 6, plate.MidY - 2 );
        builder.LineTo( left + width + 13, plate.MidY - 2 );
        builder.LineTo( left + width + 9.5f, plate.MidY + 2 );
        builder.Close( );
        using var caret = builder.Detach( );
        _paint.Color = ink;
        canvas.DrawPath( caret, _paint );
    }

    /// <summary>
    /// The popover: a panel with a caret pointing at the chip, the title, then per setting its name and level, a row of bars lit up
    /// to the level, for smoothing the preview line raw in faint white with the smoothed line in accent over it, and the level's hint.
    /// </summary>
    private void PenFeel( SKCanvas canvas, PenFeelVisual visual )
    {
        var panel = visual.Panel;
        var box = RenderPrimitives.Rect( panel );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor( 0, 0, 0, 30 );
        canvas.DrawRoundRect( ChromeContext.Inset( box, -4, -4 ), 16, 16, _paint );
        _paint.Color = new SKColor( 0, 0, 0, 90 );
        var core = box;
        core.Offset( 0, 2 );
        canvas.DrawRoundRect( core, ChromeMetrics.PreviewPanelRadius, ChromeMetrics.PreviewPanelRadius, _paint );
        _paint.Color = Panel;
        canvas.DrawRoundRect( box, ChromeMetrics.PreviewPanelRadius, ChromeMetrics.PreviewPanelRadius, _paint );
        using ( var builder = new SKPathBuilder( ) )
        {
            var edge = visual.Above ? box.Bottom : box.Top;
            var tip = visual.Above ? edge + PenFeelLayout.Gap : edge - PenFeelLayout.Gap;
            builder.MoveTo( visual.CaretX - 6, edge );
            builder.LineTo( visual.CaretX, tip );
            builder.LineTo( visual.CaretX + 6, edge );
            builder.Close( );
            using var caret = builder.Detach( );
            canvas.DrawPath( caret, _paint );
        }

        _context.Hairline( canvas, _paint, box, 12 );
        _context.Text( canvas, _paint, visual.Title, RenderPrimitives.Rect( PenFeelLayout.TitleBox( panel ) ), Ink, 13, weight: 700 );
        for ( var section = 0; section < visual.Meters.Length; section++ )
        {
            var meter = visual.Meters[section];
            var header = RenderPrimitives.Rect( PenFeelLayout.Header( panel, section ) );
            _context.Text( canvas, _paint, meter.Title, header, Muted, 12 );
            _context.Text( canvas, _paint, meter.Level, header, Ink, 12, LabelAlign.End,
                700 );

            // The round Off stop is always lit, as level 0 is always reached; a ring marks it under the pointer while another level is on.
            var stop = PenFeelLayout.Stop( panel, section );
            _paint.Color = Accent;
            canvas.DrawCircle( stop.Left + 6, stop.Center.Y, 5, _paint );
            if ( meter is { Hovered: 0, Lit: > 0 } )
            {
                _paint.Style = SKPaintStyle.Stroke;
                _paint.StrokeWidth = 1.5f;
                _paint.Color = HoveredBar;
                canvas.DrawCircle( stop.Left + 6, stop.Center.Y, 7.5f, _paint );
                _paint.Style = SKPaintStyle.Fill;
            }

            for ( var bar = 0; bar < meter.Bars; bar++ )
            {
                var slot = PenFeelLayout.Bar( panel, section, bar, meter.Bars );
                var drawn = new SKRect( slot.Left + (bar > 0 ? 1.5f : 0), slot.Center.Y - 4, slot.Right - (bar < meter.Bars - 1 ? 1.5f : 0),
                    slot.Center.Y + 4 );

                _paint.Color = bar < meter.Lit ? Accent : meter.Hovered == bar + 1 ? HoveredBar : UnlitBar;
                canvas.DrawRoundRect( drawn, 4, 4, _paint );
            }

            if ( section == 0 )
            {
                Preview( canvas, PenFeelLayout.Preview( panel ), meter );
            }

            _context.Text( canvas, _paint, meter.Hint, RenderPrimitives.Rect( PenFeelLayout.Hint( panel, section ) ), Muted, 11 );
        }
    }

    /// <summary>The preview well: the raw line in faint white, 1.5 px, and the smoothed one in accent, 2.5 px, over it.</summary>
    private void Preview( SKCanvas canvas, Rect2 bounds, PenFeelMeter meter )
    {
        var well = RenderPrimitives.Rect( bounds );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = PreviewWell;
        canvas.DrawRoundRect( well, 6, 6, _paint );
        using var scope = new CanvasScope( canvas );
        canvas.ClipRoundRect( new SKRoundRect( well, 6, 6 ), antialias: true );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeJoin = SKStrokeJoin.Round;
        Line( canvas, well, meter.Raw, Edge( 90 ), 1.5f );
        Line( canvas, well, meter.Smoothed, Accent, 2.5f );
        _paint.StrokeCap = SKStrokeCap.Butt;
        _paint.StrokeJoin = SKStrokeJoin.Miter;
        _paint.Style = SKPaintStyle.Fill;
    }

    private void Line( SKCanvas canvas, SKRect well, System.Collections.Immutable.ImmutableArray<Point2> points, SKColor color, float width )
    {
        if ( points.Length < 2 )
        {
            return;
        }

        using var builder = new SKPathBuilder( );
        builder.MoveTo( well.Left + points[0].X, well.Top + points[0].Y );
        for ( var index = 1; index < points.Length; index++ )
        {
            builder.LineTo( well.Left + points[index].X, well.Top + points[index].Y );
        }

        using var path = builder.Detach( );

        _paint.Color = color;
        _paint.StrokeWidth = width;
        canvas.DrawPath( path, _paint );
    }
}
