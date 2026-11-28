using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    private void Widget( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        _context.HelpStyle = widget.HelpStyle;
        try
        {
            if ( !NoticePainter.TryPaint( canvas, _paint, _context, bounds, widget ) )
            {
                PaintWidget( canvas, bounds, widget );
            }
        }
        finally
        {
            _context.HelpStyle = null;
        }
    }

    private void PaintWidget( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        if ( widget.Kind is WidgetKinds.Panel or WidgetKinds.Tooltip )
        {
            WidgetPanel( canvas, bounds, widget );

            return;
        }

        if ( PanelWidget( canvas, bounds, widget ) )
        {
            return;
        }

        if ( widget.Kind == WidgetKinds.Eyedropper )
        {
            // The node is the hint strip itself.
            canvas.DrawRoundRect( bounds, 7, 7, _paint );
            _context.Label( canvas, _paint, widget.Label, bounds, Ink, centered: true );

            return;
        }

        if ( widget.Kind == LocalNames.Caret )
        {
            if ( widget.Focused )
            {
                _paint.Color = Ink;
                canvas.DrawRect( bounds, _paint );
            }

            return;
        }

        if ( widget.Kind == LocalNames.RotateHandle )
        {
            _paint.Color = Accent;
            _paint.Style = SKPaintStyle.Fill;
            canvas.DrawCircle( bounds.MidX, bounds.MidY, 4, _paint );

            return;
        }

        if ( widget.Kind == LocalNames.VertexHandle )
        {
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = Accent;
            using var diamond = new SKPathBuilder( );
            diamond.MoveTo( bounds.MidX, bounds.Top );
            diamond.LineTo( bounds.Right, bounds.MidY );
            diamond.LineTo( bounds.MidX, bounds.Bottom );
            diamond.LineTo( bounds.Left, bounds.MidY );
            diamond.Close( );
            using var path = diamond.Detach( );
            canvas.DrawPath( path, _paint );

            return;
        }

        if ( widget.Kind == WidgetKinds.WrapHandle )
        {
            // A filled grip at the frame's right edge: drag to set the wrap width.
            _paint.Color = Accent;
            _paint.Style = SKPaintStyle.Fill;
            canvas.DrawRoundRect( bounds, 6, 6, _paint );
            _paint.Color = AccentText;
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1.5f;
            canvas.DrawLine( bounds.MidX - 2, bounds.MidY - 4, bounds.MidX - 2, bounds.MidY + 4, _paint );
            canvas.DrawLine( bounds.MidX + 2, bounds.MidY - 4, bounds.MidX + 2, bounds.MidY + 4, _paint );

            return;
        }

        if ( widget.Kind is WidgetKinds.Handle or WidgetKinds.Marquee )
        {
            _paint.Style = widget.Kind == WidgetKinds.Handle ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1;
            _paint.Color = Accent;
            canvas.DrawRect( bounds, _paint );

            return;
        }

        if ( widget.Kind == WidgetKinds.Separator )
        {
            _paint.Color = Edge( 40 );
            canvas.DrawRect( bounds.Left + 6, bounds.MidY, MathF.Max( 1, bounds.Width - 12 ), 1, _paint );

            return;
        }

        if ( widget.Slider is { Presentation: not SliderPresentation.Track } levels )
        {
            LevelControl( canvas, bounds, widget, levels );

            return;
        }

        if ( widget.Slider is { Compact: true } compact )
        {
            // Wayscriber's slider has no plate of its own: its chip lightens on hover and carries the focus ring.
            CompactSlider( canvas, bounds, widget, compact );

            return;
        }

        ButtonPlate( canvas, bounds, widget );

        if ( widget.Focused )
        {
            _paint.Color = Accent;
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2;
            var ring = bounds;
            ring.Inflate( -1, -1 );
            canvas.DrawRoundRect( ring, 4, 4, _paint );
        }

        if ( widget.Slider is { } slider )
        {
            Slider( canvas, bounds, widget, slider );

            return;
        }

        if ( widget.Color is { } color )
        {
            ColorChip( canvas, bounds, widget, color );

            return;
        }

        var ink = WidgetInk( widget );
        _paint.Color = ink;
        _paint.Style = SKPaintStyle.Stroke;
        var iconRow = widget.Look == Interaction.Widgets.WidgetLook.IconRow;
        if ( widget.IconKey is null || iconRow || !CaptionedIcon( canvas, widget, bounds, ink ) )
        {
            var labelBounds = iconRow ? RowIcon( canvas, widget, bounds, ink ) : bounds;
            if ( widget.Shortcut is { Length: > 0 } shortcut )
            {
                var width = MathF.Min( bounds.Width * 0.45f, _context.HelpFontSize( shortcut.Length * 6 + 16 ) );
                var badge = new SKRect( bounds.Right - width - 6, bounds.Top + 5, bounds.Right - 6, bounds.Bottom - 5 );
                _paint.Style = SKPaintStyle.Fill;
                _paint.Color = KeyChip;
                canvas.DrawRoundRect( badge, 4, 4, _paint );
                _context.Label( canvas, _paint, shortcut, badge, Soft, 10, centered: true );
                labelBounds.Right = badge.Left - 4;
            }

            if ( widget.Warning )
            {
                labelBounds = NoticePainter.WarningMark( canvas, _paint, Panel, labelBounds );
            }

            _context.Label( canvas, _paint, widget.Label, labelBounds, ink, widget.Kind == WidgetKinds.Hint ? 11 : 13, widget.Centered );
        }
        else if ( widget.Opens )
        {
            // A small filled corner triangle marks an icon button that opens a fly-out.
            using var builder = new SKPathBuilder( );
            builder.MoveTo( new( bounds.Right - 4, bounds.Bottom - 10 ) );
            builder.LineTo( new( bounds.Right - 4, bounds.Bottom - 4 ) );
            builder.LineTo( new( bounds.Right - 10, bounds.Bottom - 4 ) );
            builder.Close( );
            using var mark = builder.Detach( );
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = ink.WithAlpha( 170 );
            canvas.DrawPath( mark, _paint );
        }
    }

    /// <summary>A menu row's icon, and the room it leaves for the row's label.</summary>
    private SKRect RowIcon( SKCanvas canvas, WidgetVisual widget, SKRect bounds, SKColor ink )
    {
        var center = new SKPoint( bounds.Left + RowIconInset, bounds.MidY );
        if ( widget.IconKey is { } icon )
        {
            _context.Icon( canvas, _paint, icon, center, RowIconSize, ink );
        }

        return new( bounds.Left + RowIconIndent, bounds.Top, bounds.Right, bounds.Bottom );
    }

    /// <summary>A toolbar icon and its optional key caption; the caption never moves or shrinks the icon.</summary>
    private bool CaptionedIcon( SKCanvas canvas, WidgetVisual widget, SKRect bounds, SKColor ink )
    {
        if ( widget.Shortcut is not { Length: > 0 } caption )
        {
            return _context.Icon( canvas, _paint, widget.IconKey!, bounds, ink );
        }

        if ( !_context.Icon( canvas, _paint, widget.IconKey!, bounds, ink ) )
        {
            return false;
        }

        var line = new SKRect( bounds.Left + 2, bounds.Bottom - ToolbarIconStyle.CaptionTopInsetPixels,
            bounds.Right - 2, bounds.Bottom - ToolbarIconStyle.CaptionBottomInsetPixels );
        _context.Text( canvas, _paint, caption, line, widget.Enabled ? Soft : Muted,
            _context.Measure( caption, 9, 400 ) <= line.Width ? 9 : 8, LabelAlign.Center );

        return true;
    }

    private void WidgetPanel( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        if ( widget.Kind == WidgetKinds.Panel )
        {
            // A soft drop shadow lifts a panel off light boards; its hairline edge keeps it apart from dark boards and windows.
            _paint.Color = new SKColor( 0, 0, 0, 56 );
            var shadow = bounds;
            shadow.Offset( 0, 2 );
            canvas.DrawRoundRect( shadow, 7, 7, _paint );
        }

        _paint.Color = widget.Kind == WidgetKinds.Tooltip ? new SKColor( 63, 66, 77 ) : ChromeContext.HelpColor( _context.HelpStyle?.Background, Panel );
        canvas.DrawRoundRect( bounds, 7, 7, _paint );
        if ( widget.Kind == WidgetKinds.Panel )
        {
            _context.Hairline( canvas, _paint, bounds, 7 );
        }

        if ( widget.Kind == WidgetKinds.Tooltip )
        {
            _context.Label( canvas, _paint, widget.Label, bounds, SKColors.White, 12 );
        }

    }

    private SKColor WidgetInk( WidgetVisual widget )
    {
        if ( !widget.Enabled )
        {
            return Muted;
        }

        return widget.Destructive ? Danger : Ink;
    }

    /// <summary>The current colour: a centred square of up to 28 px with the swatches' light edge, ringed on hover and focus.</summary>
    private void ColorChip( SKCanvas canvas, SKRect bounds, WidgetVisual widget, Rgba color )
    {
        var side = MathF.Max( 0, MathF.Min( 28, MathF.Min( bounds.Width, bounds.Height ) - 8 ) );
        var chip = new SKRect( bounds.MidX - side / 2, bounds.MidY - side / 2, bounds.MidX + side / 2, bounds.MidY + side / 2 );
        Swatch( canvas, chip, color, widget.Enabled );
        if ( widget is { Focused: true } or { Hovered: true } or { Pressed: true } || widget.Checked == true )
        {
            _paint.Color = widget is { Pressed: true } or { Hovered: true, Focused: false } ? Edge( 200 ) : Accent;
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2;
            var ring = chip;
            ring.Inflate( 2.5f, 2.5f );
            canvas.DrawRoundRect( ring, 7, 7, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }

        if ( widget.Warning )
        {
            NoticePainter.CornerWarning( canvas, _paint, Panel, chip, bounds );
        }
    }

    private void Slider( SKCanvas canvas, SKRect bounds, WidgetVisual widget, SliderVisual slider )
    {
        var track = SharpMarker.Interaction.Widgets.Slider.Track( new( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ) );
        var left = track.Left;
        var right = track.Right;
        var y = track.Top;
        _context.Label( canvas, _paint, widget.Label, new( bounds.Left, bounds.Top, bounds.Right - 44, bounds.Top + 16 ), _context.Palette.SliderLabel, 11 );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 3;
        _paint.Color = _context.Palette.SliderTrack;
        canvas.DrawLine( left, y, right, y, _paint );
        foreach ( var tick in slider.Ticks )
        {
            // Ticks are value markers; the knob uses the model's nonlinear fraction without rounding.
            var ratio = MathF.Pow( Math.Clamp( (tick - slider.Minimum) / MathF.Max( 1, slider.Maximum - slider.Minimum ), 0, 1 ),
                1 / SharpMarker.Interaction.Widgets.Slider.Exponent( slider.Minimum, slider.Maximum, slider.Curve ) );

            var x = left + ratio * (right - left);
            canvas.DrawLine( x, y - 4, x, y + 4, _paint );
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = Accent;
        canvas.DrawCircle( left + Math.Clamp( slider.Fraction, 0, 1 ) * (right - left), y, 5, _paint );
        var value = slider.Readout;

        var entry = RenderPrimitives.Rect( SharpMarker.Interaction.Widgets.Slider.Entry( new( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ) ) );

        // A small field, lighter on hover, says the value can be clicked and typed.
        var field = new SKRect( entry.Left, entry.Top + 3, entry.Right - 2, entry.Bottom );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = widget is { Hovered: true } or { Focused: true } ? RaisedHover : Raised;
        canvas.DrawRoundRect( field, ChromeMetrics.SmallRadius, ChromeMetrics.SmallRadius, _paint );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        _paint.Color = Edge( widget.Hovered ? ( byte ) 60 : ( byte ) 28 );
        canvas.DrawRoundRect( ChromeContext.Inset( field, 0.5f, 0.5f ), ChromeMetrics.SmallRadius - 0.5f, ChromeMetrics.SmallRadius - 0.5f, _paint );
        _paint.Style = SKPaintStyle.Fill;
        _context.Text( canvas, _paint, value, ChromeContext.Inset( field, 3, 0 ), Ink, 12, LabelAlign.Center );
    }

    private void Checker( SKCanvas canvas, SKRect bounds )
    {
        _paint.Style = SKPaintStyle.Fill;
        using var canvasScope = new CanvasScope( canvas );
        canvas.ClipRect( bounds );
        for ( var y = 0; y < bounds.Height; y += 8 )
        {
            for ( var x = 0; x < bounds.Width; x += 8 )
            {
                _paint.Color = (x / 8 + y / 8) % 2 == 0 ? new SKColor( 180, 180, 180 ) : new SKColor( 110, 110, 110 );
                canvas.DrawRect( bounds.Left + x, bounds.Top + y, 8, 8, _paint );
            }
        }

        canvas.Restore( );
    }
}

file static class LocalNames
{
    internal const string Caret = "caret";

    internal const string RotateHandle = "rotate-handle";

    internal const string VertexHandle = "vertex-handle";
}
