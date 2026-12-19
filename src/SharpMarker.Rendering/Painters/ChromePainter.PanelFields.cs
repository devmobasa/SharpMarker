using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    private bool PanelWidget( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        switch ( widget.Kind )
        {
            case WidgetKinds.HelpTyping:
            case WidgetKinds.HelpGesture:
                HelpTextPainter.Gesture( canvas, bounds, widget, _context, _paint );

                return true;
            case WidgetKinds.PanelHeader:
                PanelHeader( canvas, bounds, widget );

                return true;
            case WidgetKinds.SectionHeader:
                SectionHeader( canvas, bounds, widget );

                return true;
            case LocalNames.Caption:
                Caption( canvas, bounds, widget );

                return true;
            case LocalNames.CaptionHint:
                HelpTextPainter.Hint( canvas, bounds, widget.Label, _context, _paint );

                return true;
            case LocalNames.ColorField:
                ColorField( canvas, bounds, widget );

                return true;
            case WidgetKinds.Command when widget.Look is WidgetLook.Action or WidgetLook.Back:
                MenuRowPainter.Paint( canvas, bounds, widget, _context, _paint );

                return true;
            case WidgetKinds.Command when widget.Look == WidgetLook.ListRow:
                ListRowPainter.Paint( canvas, bounds, widget, _context, _paint );

                return true;
            case WidgetKinds.Separator when widget.Look == WidgetLook.Action:
                PanelRule( canvas, bounds.Left + 16, bounds.Right - 16, bounds.MidY );

                return true;
            case WidgetKinds.Hint when widget.Look == WidgetLook.Action:
                PanelRule( canvas, bounds.Left + PanelGrid.TextInset, bounds.Right - PanelGrid.TextInset, bounds.Top );
                HelpTextPainter.Footer( canvas, bounds, widget, _context, _paint );

                return true;
            case LocalNames.Slider when widget.Slider is { Inline: true } slider:
                InlineSlider( canvas, bounds, widget, slider );

                return true;
            case LocalNames.Handle or WidgetKinds.DragRow or WidgetKinds.DropLine:
                Reorder( canvas, bounds, widget );

                return true;
            case WidgetKinds.ValueField:
                ValueField( canvas, bounds, widget );

                return true;
            case WidgetKinds.PageCard:
                PageCard( canvas, bounds, widget );

                return true;
            case WidgetKinds.SearchField:
                SearchFieldPainter.Field( canvas, bounds, widget, _context, _paint );

                return true;
            case WidgetKinds.TextField when widget.Look == WidgetLook.Search:
                SearchFieldPainter.Query( canvas, bounds, widget, _context, _paint );

                return true;
        }

        return LookWidget( canvas, bounds, widget );
    }

    /// <summary>A row label in the label column, or, centred, a grid column's heading; the current column's is tinted and in the accent.</summary>
    private const float KeyRowFontSize = 11;

    private const float KeyRowLabelSize = 12;

    private const float KeyRowChipPadding = 8;

    private const float KeyRowChipInset = 4;

    private const float KeyRowChipRadius = 4;

    private const float KeyRowInset = 8;

    private void Caption( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        if ( widget.Shortcut is { Length: > 0 } keys )
        {
            KeyRow( canvas, bounds, widget.Label, keys );

            return;
        }

        if ( !widget.Centered )
        {
            _context.Text( canvas, _paint, widget.Label, LabelColumn( bounds ), widget.Enabled ? Soft : Muted, 12 );

            return;
        }

        ColumnTint( canvas, bounds, widget );
        var ink = !widget.Enabled ? Muted : widget.Current ? Accent : Soft;
        _context.Text( canvas, _paint, widget.Label, bounds, ink, 12, LabelAlign.Center, widget.Current ? 700 : 400 );
    }

    /// <summary>A line of a key list: what the key does, and the key in its chip.</summary>
    private void KeyRow( SKCanvas canvas, SKRect bounds, string label, string keys )
    {
        var width = _context.Measure( keys, KeyRowFontSize, 400 ) + 2 * KeyRowChipPadding;
        var chip = new SKRect( bounds.Right - width - KeyRowInset, bounds.Top + KeyRowChipInset, bounds.Right - KeyRowInset, bounds.Bottom - KeyRowChipInset );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = KeyChip;
        canvas.DrawRoundRect( chip, KeyRowChipRadius, KeyRowChipRadius, _paint );
        _context.Text( canvas, _paint, keys, chip, Soft, KeyRowFontSize, LabelAlign.Center );
        _context.Text( canvas, _paint, label, new( bounds.Left + KeyRowInset, bounds.Top, chip.Left - KeyRowInset, bounds.Bottom ), Soft, KeyRowLabelSize );
    }

    /// <summary>
    /// A slider's value typed in place: the digits typed so far, or the current value dimmed until the first one, with a caret
    /// where the next digit goes.
    /// </summary>
    private void ValueField( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var height = MathF.Min( bounds.Height - 2, 22 );
        var field = new SKRect( bounds.Left + 1, bounds.MidY - height / 2, bounds.Right - 2, bounds.MidY + height / 2 );
        ChromeContext.Plate( canvas, _paint, field, RaisedHover, 4 );
        FocusRing( canvas, ChromeContext.Inset( field, 1, 1 ), radius: 3 );
        var typing = widget.Label.Length > 0;
        var shown = typing ? widget.Label : widget.Detail ?? "";
        var box = ChromeContext.Inset( field, 3, 0 );
        _context.Text( canvas, _paint, shown, box, typing ? Ink : Muted, 12, LabelAlign.Center );
        var width = shown.Length == 0
            ? 0
            : _context.TextEngine.Layout( shown, _context.Style( 12, 400 ), null, _context.Language ).Size.Width;

        // Whole pixels keep the thin caret crisp instead of smearing it into grey.
        var caret = MathF.Round( Math.Clamp( typing ? box.MidX + width / 2 + 1 : box.MidX - width / 2 - 3, box.Left, box.Right - 2 ) );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = Ink;
        canvas.DrawRect( caret, MathF.Round( field.MidY - 7 ), 2, 14, _paint );
    }

    private bool LookWidget( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        switch ( widget.Look )
        {
            case WidgetLook.PresetSlot:
                PresetSlot( canvas, bounds, widget );

                return true;
            case WidgetLook.Segment:
                Segment( canvas, bounds, widget );

                return true;
            case WidgetLook.Link:
                Link( canvas, bounds, widget );

                return true;
            case WidgetLook.Action:
                Action( canvas, bounds, widget );

                return true;
            case WidgetLook.Pill when widget.Opens:
                Dropdown( canvas, bounds, widget );

                return true;
            case WidgetLook.Pill:
                Pill( canvas, bounds, widget );

                return true;
            case WidgetLook.Icon:
                IconButton( canvas, bounds, widget );

                return true;
            case WidgetLook.Chip:
                Chip( canvas, bounds, widget );

                return true;
            case WidgetLook.Paper:
                PaperTile( canvas, bounds, widget );

                return true;
            case WidgetLook.Check:
                Check( canvas, bounds, widget );

                return true;
            case WidgetLook.RowLabel:
                RowLabel( canvas, bounds, widget );

                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Reordering a list: a row's grip of three short bars, the tint of the row being dragged, and an accent line with a dot at its
    /// start where it would land.
    /// </summary>
    private void Reorder( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        _paint.Style = SKPaintStyle.Fill;
        switch ( widget.Kind )
        {
            case LocalNames.Handle:
                _paint.Color = widget is { Hovered: true } or { Pressed: true } ? Ink : Muted;
                for ( var bar = -1; bar <= 1; bar++ )
                {
                    canvas.DrawRoundRect( new SKRect( bounds.MidX - 5, bounds.MidY + bar * 4 - 0.75f, bounds.MidX + 5, bounds.MidY + bar * 4 + 0.75f ), 0.75f,
                        0.75f, _paint );
                }

                break;
            case WidgetKinds.DragRow:
                _paint.Color = Accent.WithAlpha( 48 );
                canvas.DrawRoundRect( bounds, 6, 6, _paint );

                break;
            default:
                _paint.Color = Accent;
                canvas.DrawRoundRect( new SKRect( bounds.Left, bounds.MidY - 1, bounds.Right, bounds.MidY + 1 ), 1, 1, _paint );
                canvas.DrawCircle( bounds.Left, bounds.MidY, 3, _paint );

                break;
        }
    }

    private static SKRect LabelColumn( SKRect row ) =>
        new( row.Left + PanelGrid.TextInset, row.Top, row.Left + PanelGrid.ValueColumn - 4, row.Bottom );

    private void PanelHeader( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var detail = widget.Detail ?? "";
        var detailWidth = detail.Length == 0 ? 0 : MathF.Min( _context.Measure( detail, 12, 400 ), (bounds.Width - 32) * 0.5f );
        var title = new SKRect( bounds.Left + 16, bounds.Top, bounds.Right - 16 - (detailWidth > 0 ? detailWidth + 12 : 0), bounds.Bottom );
        _context.Text( canvas, _paint, widget.Label, title, Ink, 14, weight: 600 );
        if ( detailWidth > 0 )
        {
            _context.Text( canvas, _paint, detail,
                new( bounds.Right - 16 - detailWidth, bounds.Top, bounds.Right - 16, bounds.Bottom ), Muted, 12, LabelAlign.End );
        }
    }

    /// <summary>A rule with 8 px above it, then the muted name in sentence case, centred in the rest of the row.</summary>
    private void SectionHeader( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        PanelRule( canvas, bounds.Left, bounds.Right, bounds.Top + 8 );
        _context.Text( canvas, _paint, widget.Label,
            new( bounds.Left + PanelGrid.TextInset, bounds.Top + 12, bounds.Right, bounds.Bottom ), Heading, 11, weight: 600 );
    }

    private void PanelRule( SKCanvas canvas, float left, float right, float y )
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = Rule;
        canvas.DrawRect( left, MathF.Floor( y ), MathF.Max( 0, right - left ), 1, _paint );
    }

    private void FocusRing( SKCanvas canvas, SKRect plate, SKColor? color = null, float radius = 6 ) =>
        _context.FocusRing( canvas, _paint, plate, color, radius );

    private void ColorField( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 0, 2 );
        if ( widget is { Pressed: true } or { Hovered: true } )
        {
            ChromeContext.Plate( canvas, _paint, plate, widget.Pressed ? PressedPlate : Hover );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        _context.Text( canvas, _paint, widget.Label, LabelColumn( bounds ), widget.Enabled ? Soft : Muted, 12 );
        var half = PanelGrid.SwatchSize / 2;
        var swatch = new SKRect( bounds.Left + PanelGrid.ValueColumn, bounds.MidY - half, bounds.Left + PanelGrid.ValueColumn + PanelGrid.SwatchSize,
            bounds.MidY + half );

        Swatch( canvas, swatch, widget.Color, widget.Enabled );
        var known = widget is { Color: not null, Mixed: false };
        _context.Text( canvas, _paint, widget.Detail ?? "",
            new( bounds.Left + PanelGrid.ColorText, bounds.Top, bounds.Right - PanelGrid.TextInset, bounds.Bottom ),
            known && widget.Enabled ? Ink : Muted, 12 );
    }

    /// <summary>A colour swatch over a checkerboard, or an empty swatch struck through for no colour.</summary>
    private void Swatch( SKCanvas canvas, SKRect swatch, Rgba? color, bool enabled )
    {
        using ( var clip = new CanvasScope( canvas ) )
        {
            using var outline = new SKRoundRect( swatch, 5, 5 );
            canvas.ClipRoundRect( outline, antialias: true );
            if ( color is { } value )
            {
                Checker( canvas, swatch );
                _paint.Color = RenderPrimitives.Color( value );
                canvas.DrawRect( swatch, _paint );
            }
            else
            {
                _paint.Color = Raised;
                canvas.DrawRect( swatch, _paint );
                _paint.Style = SKPaintStyle.Stroke;
                _paint.StrokeWidth = 1.5f;
                _paint.Color = Danger;
                canvas.DrawLine( swatch.Left, swatch.Bottom, swatch.Right, swatch.Top, _paint );
            }

            if ( !enabled )
            {
                _paint.Style = SKPaintStyle.Fill;
                _paint.Color = Panel.WithAlpha( 150 );
                canvas.DrawRect( swatch, _paint );
            }
        }

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        _paint.Color = Edge( 70 );
        canvas.DrawRoundRect( swatch, 5, 5, _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>One row: label, a track from the value column with the filled part in the accent, and the value at the right.</summary>
    private void InlineSlider( SKCanvas canvas, SKRect bounds, WidgetVisual widget, SliderVisual slider )
    {
        if ( widget is { Hovered: true } or { Pressed: true } )
        {
            ChromeContext.Plate( canvas, _paint, ChromeContext.Inset( bounds, 0, 2 ), Hover );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, ChromeContext.Inset( bounds, 0, 2 ) );
        }

        _context.Text( canvas, _paint, widget.Label, LabelColumn( bounds ), widget.Enabled ? Soft : Muted, 12 );
        var track = SharpMarker.Interaction.Widgets.Slider.Track( new( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ), inline: true );
        var knob = track.Left + Math.Clamp( slider.Fraction, 0, 1 ) * (track.Right - track.Left);
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeWidth = 4;
        _paint.Color = _context.Palette.FieldTrack;
        canvas.DrawLine( track.Left, track.Top, track.Right, track.Top, _paint );
        if ( !slider.Mixed && widget.Enabled )
        {
            _paint.Color = Accent.WithAlpha( 170 );
            canvas.DrawLine( track.Left, track.Top, knob, track.Top, _paint );
        }

        _paint.StrokeCap = SKStrokeCap.Butt;
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = !widget.Enabled ? Muted : slider.Mixed ? Soft : SKColors.White;
        canvas.DrawCircle( knob, track.Top, 6, _paint );
        if ( widget.Enabled && !slider.Mixed )
        {
            _paint.Color = Accent;
            canvas.DrawCircle( knob, track.Top, 3, _paint );
        }

        var entry = SharpMarker.Interaction.Widgets.Slider.Entry( new( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom ), inline: true );
        _context.Text( canvas, _paint, slider.Readout, new( entry.Left, entry.Top, entry.Right - PanelGrid.TextInset, entry.Bottom ),
            slider.Mixed || !widget.Enabled ? Muted : Ink, 12, LabelAlign.End );
    }

    private void Segment( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 0, 4 );
        var chosen = widget.Checked == true;
        ChromeContext.Plate( canvas, _paint, plate,
            !widget.Enabled ? Raised : chosen ? Accent : widget.Pressed ? PressedPlate : widget.Hovered ? RaisedHover : Raised );
        if ( widget.Focused )
        {
            FocusRing( canvas, plate, chosen ? SKColors.White : null );
        }

        var ink = !widget.Enabled ? Muted : chosen ? SKColors.White : InkSoft;
        if ( widget.IconKey is { } icon && _context.Icon( canvas, _paint, icon, new( plate.MidX, plate.MidY ), 18, ink ) )
        {
            return;
        }

        _context.Text( canvas, _paint, widget.Label, plate, ink, 12, LabelAlign.Center );
    }
}

file static class LocalNames
{
    internal const string Caption = "Caption";

    internal const string CaptionHint = "CaptionHint";

    internal const string ColorField = "ColorField";

    internal const string Handle = "Handle";

    internal const string Slider = "Slider";
}
