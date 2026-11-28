using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;
using InteractionTokens = global::SharpMarker.Interaction.Names;

namespace SharpMarker.Rendering.Painters;

internal sealed partial class ChromePainter
{
    private const byte ColumnTintAlpha = 30;

    private const float RowIconInset = 20;

    private const float RowIconSize = 16;

    private const float RowIconIndent = 34;

    private const float RowLabelIconRadius = 8;

    private const float RowLabelIconSize = 16;

    private const float RowLabelIconIndent = 24;

    private readonly SKPath _checkTick = BuildCheckTick( );

    /// <summary>Checkboxes share this path at their own origin, so repainting a checked option needs no temporary native wrappers.</summary>
    private static SKPath BuildCheckTick( )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( 3.5f, 0.2f );
        builder.LineTo( 6, 2.8f );
        builder.LineTo( 10.5f, -2.8f );

        return builder.Detach( );
    }

    /// <summary>A plate only on hover or press; a 14 px box, filled with the accent and ticked when on; then the label.</summary>
    private void Check( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        ColumnTint( canvas, bounds, widget );
        var plate = ChromeContext.Inset( bounds, 0, 4 );
        if ( widget is { Enabled: true } and ({ Pressed: true } or { Hovered: true }) )
        {
            ChromeContext.Plate( canvas, _paint, plate, widget.Pressed ? PressedPlate : RaisedHover );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        var left = widget.Label.Length == 0 ? plate.MidX - 7 : plate.Left + 6;
        var box = new SKRect( left, plate.MidY - 7, left + 14, plate.MidY + 7 );
        var on = widget.Checked == true;
        if ( on && widget.Enabled )
        {
            ChromeContext.Plate( canvas, _paint, box, Accent, 3.5f );
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1.8f;
            _paint.StrokeCap = SKStrokeCap.Round;
            _paint.StrokeJoin = SKStrokeJoin.Round;
            _paint.Color = AccentText;
            using var saved = new CanvasScope( canvas );
            canvas.Translate( box.Left, box.MidY );
            canvas.DrawPath( _checkTick, _paint );
            _paint.StrokeCap = SKStrokeCap.Butt;
            _paint.StrokeJoin = SKStrokeJoin.Miter;
        }
        else
        {
            ChromeContext.Plate( canvas, _paint, box, Raised, 3.5f );
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1.5f;
            _paint.Color = widget.Enabled ? _context.Palette.CheckEdge : Muted.WithAlpha( 120 );
            var edge = ChromeContext.Inset( box, 0.75f, 0.75f );
            canvas.DrawRoundRect( edge, 2.75f, 2.75f, _paint );
        }

        _paint.Style = SKPaintStyle.Fill;
        var ink = !widget.Enabled ? Muted : widget.Hovered || on ? Ink : InkSoft;
        var label = new SKRect( box.Right + 6, plate.Top, plate.Right - 4, plate.Bottom );
        if ( widget.IconKey is { } icon && _context.Icon( canvas, _paint, icon, new( label.Left + 9, plate.MidY ), 16, ink ) )
        {
            label.Left += 24;
        }

        _context.Text( canvas, _paint, widget.Label, label, ink, 12 );
    }

    /// <summary>The current column of a grid, a faint accent band behind its cells; the rows touch, so the cells join into one band.</summary>
    private void ColumnTint( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        if ( !widget.Current )
        {
            return;
        }

        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = Accent.WithAlpha( ColumnTintAlpha );
        canvas.DrawRect( bounds, _paint );
    }

    /// <summary>A text button with an optional icon, plated only on hover or press, such as the label of a grid row.</summary>
    private void RowLabel( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 0, 4 );
        if ( widget is { Enabled: true } and ({ Pressed: true } or { Hovered: true }) )
        {
            ChromeContext.Plate( canvas, _paint, plate, widget.Pressed ? PressedPlate : RaisedHover );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        var ink = !widget.Enabled ? Muted : widget.Hovered ? Ink : InkSoft;
        var label = new SKRect( plate.Left + PanelGrid.TextInset, plate.Top, plate.Right - 4, plate.Bottom );
        var iconCenter = new SKPoint( label.Left + RowLabelIconRadius, plate.MidY );
        if ( widget.IconKey is { } icon && _context.Icon( canvas, _paint, icon, iconCenter, RowLabelIconSize, ink ) )
        {
            label.Left += RowLabelIconIndent;
        }

        _context.Text( canvas, _paint, widget.Label, label, ink, 12 );
    }

    private void Link( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 0, 4 );
        if ( widget is { Hovered: true } or { Pressed: true } )
        {
            ChromeContext.Plate( canvas, _paint, plate, widget.Pressed ? PressedPlate : Hover );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        _context.Text( canvas, _paint, widget.Label, plate, widget.Enabled ? widget.Hovered ? Ink : LinkInk : Muted, 12, LabelAlign.Center );
    }

    private void Action( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 0, 2 );
        var danger = widget is { Destructive: true, Enabled: true };
        ChromeContext.Plate( canvas, _paint, plate,
            widget.Pressed ? PressedPlate : widget.Checked == true ? CheckedPlate : widget.Hovered ? danger ? DangerPlate : RaisedHover : Raised );

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        var ink = !widget.Enabled ? Muted : danger ? Danger : Ink;
        var label = new SKRect( plate.Left + 10, plate.Top, plate.Right - 8, plate.Bottom );
        if ( widget.IconKey is { } icon && _context.Icon( canvas, _paint, icon, new( plate.Left + 19, plate.MidY ), 18, ink ) )
        {
            label.Left = plate.Left + 34;
        }

        _context.Text( canvas, _paint, widget.Label, label, ink, 13 );
    }

    /// <summary>
    /// A raised text button; a checked pill is the primary action and takes the accent. A positive pill confirms in green; a
    /// destructive one is a dark red plate with red text and a red edge, so the two read as opposites.
    /// </summary>
    private void Pill( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 0, 4 );
        var positive = widget is { Positive: true, Enabled: true };
        var danger = widget is { Destructive: true, Enabled: true };
        ChromeContext.Plate( canvas, _paint, plate, PillPlate( widget, positive, danger ) );
        if ( danger )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1;
            _paint.Color = Danger.WithAlpha( 110 );
            canvas.DrawRoundRect( ChromeContext.Inset( plate, 0.5f, 0.5f ), 5.5f, 5.5f, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        _context.Text( canvas, _paint, widget.Label, plate, PillInk( widget, positive, danger ), 12, LabelAlign.Center, positive ? 600 : 400 );
    }

    /// <summary>Contrasting text on the accent, white on confirming greens, and the panel's ink on other plates.</summary>
    private SKColor PillInk( WidgetVisual widget, bool positive, bool danger )
    {
        if ( !widget.Enabled )
        {
            return Muted;
        }

        if ( danger )
        {
            return Danger;
        }

        if ( positive )
        {
            return SKColors.White;
        }

        return widget is { Checked: true, Pressed: false } ? AccentText : Ink;
    }

    private SKColor PillPlate( WidgetVisual widget, bool positive, bool danger )
    {
        if ( widget.Pressed )
        {
            return positive ? PositivePressed : PressedPlate;
        }

        if ( positive || danger )
        {
            return positive ? widget.Hovered ? PositiveHover : Positive : widget.Hovered ? DangerHover : DangerPlate;
        }

        return widget is { Checked: true, Enabled: true } ? Accent : widget is { Hovered: true, Enabled: true } ? RaisedHover : Raised;
    }

    private void IconButton( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 2, 2 );
        ChromeContext.Plate( canvas, _paint, plate, widget.Pressed ? PressedPlate : widget is { Hovered: true, Enabled: true } ? RaisedHover : Raised );
        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        if ( widget.IconKey is { } icon )
        {
            _context.Icon( canvas, _paint, icon, new( plate.MidX, plate.MidY ), 18, widget.Enabled ? Ink : Muted );
        }
    }

    /// <summary>A square chip centred in its cell; the chosen colour has an accent ring.</summary>
    private void Chip( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var side = MathF.Min( 22, MathF.Min( bounds.Width, bounds.Height ) - 4 );
        var chip = new SKRect( bounds.MidX - side / 2, bounds.MidY - side / 2, bounds.MidX + side / 2, bounds.MidY + side / 2 );
        Swatch( canvas, chip, widget.Color, widget.Enabled );
        Ring( canvas, chip, widget );
    }

    /// <summary>
    /// A board paper tile: the board's colour with the paper its icon key names, drawn by the board painter from the tile's corner a few pixels
    /// apart so the pattern reads at that size, and ringed as a chip is when it is the board's.
    /// </summary>
    private void PaperTile( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var side = MathF.Min( 22, MathF.Min( bounds.Width, bounds.Height ) - 4 );
        var tile = new SKRect( bounds.MidX - side / 2, bounds.MidY - side / 2, bounds.MidX + side / 2, bounds.MidY + side / 2 );
        var kind = Enum.TryParse<PaperKind>( widget.IconKey?.Replace( InteractionTokens.ProtocolNames.Paper, "", StringComparison.Ordinal ), out var named )
            ? named
            : PaperKind.Plain;

        var backdrop = Backdrop.Of( BoardLook.Solid( widget.Color ?? new Rgba( 128, 128, 128 ) ) with { Paper = new( kind, 6 ) }, new InheritBackground( ) );
        using ( var scope = new CanvasScope( canvas ) )
        {
            using var outline = new SKRoundRect( tile, 5, 5 );
            canvas.ClipRoundRect( outline, antialias: true );
            canvas.Translate( tile.Left, tile.Top );
            BoardPainter.Paint( canvas, backdrop, SKRect.Create( side, side ), repeat: false );
            if ( !widget.Enabled )
            {
                _paint.Style = SKPaintStyle.Fill;
                _paint.Color = Panel.WithAlpha( 150 );
                canvas.DrawRect( SKRect.Create( side, side ), _paint );
            }
        }

        Ring( canvas, tile, widget );
    }

    /// <summary>
    /// A page card in the boards panel: a plate, ringed in the accent when it is the page shown, with the page's number and name along its
    /// foot, under the picture drawn over it. The card that adds a page has its label in the middle instead.
    /// </summary>
    private void PageCard( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        ChromeContext.Plate( canvas, _paint, bounds, widget.Pressed ? PressedPlate : widget.Hovered ? RaisedHover : Raised, 8 );
        if ( widget.Checked == true )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2;
            _paint.Color = Accent;
            canvas.DrawRoundRect( ChromeContext.Inset( bounds, 1, 1 ), 7, 7, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, bounds, radius: 8 );
        }

        var ink = widget.Enabled ? Ink : Muted;
        var label = widget.Centered ? ChromeContext.Inset( bounds, 8, 0 ) : new SKRect( bounds.Left + 8, bounds.Bottom - 22, bounds.Right - 8, bounds.Bottom );
        _context.Text( canvas, _paint, widget.Label, label, ink, 12, widget.Centered ? LabelAlign.Center : LabelAlign.Start );
    }

    /// <summary>The ring round a chosen, focused, hovered or pressed chip or tile.</summary>
    private void Ring( SKCanvas canvas, SKRect chip, WidgetVisual widget )
    {
        if ( widget.Checked == true || widget.Focused || widget.Hovered || widget.Pressed )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 2;
            _paint.Color = widget.Pressed || widget.Hovered && widget.Checked != true && !widget.Focused ? Edge( 200 ) : Accent;
            var ring = chip;
            ring.Inflate( 2.5f, 2.5f );
            canvas.DrawRoundRect( ring, 7, 7, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }
    }

    /// <summary>
    /// A canvas menu row: an icon column (the icon, or a check for a chosen row without one), the label, then right-aligned the
    /// muted summary and chevron of a submenu or the first shortcut as a badge.
    /// </summary>
    private void MenuRow( SKCanvas canvas, SKRect bounds, WidgetVisual widget )
    {
        var plate = ChromeContext.Inset( bounds, 8, 1 );
        var danger = widget is { Destructive: true, Enabled: true };
        if ( widget is { Focused: true } or { Hovered: true } )
        {
            ChromeContext.Plate( canvas, _paint, plate, danger ? DangerPlate : Hover );
        }

        if ( widget.Focused )
        {
            FocusRing( canvas, plate );
        }

        var ink = !widget.Enabled ? Muted : danger ? Danger : Ink;
        var chosen = widget.Checked == true;
        var center = new SKPoint( bounds.Left + 26, bounds.MidY );
        var icon = widget.Look == WidgetLook.Back ? ProtocolNames.MenuBack : widget.IconKey ?? (chosen ? ProtocolNames.MenuCheck : null);
        if ( icon is not null )
        {
            _context.Icon( canvas, _paint, icon, center, widget.IconKey is null ? 16 : 18, chosen && widget.Enabled ? LinkInk : ink );
        }

        var right = bounds.Right - 16;
        if ( widget.Opens )
        {
            _context.Icon( canvas, _paint, LocalNames.MenuChevron, new( right - 6, bounds.MidY ), 14, widget.Enabled ? Soft : Muted );
            right -= 18;
        }

        if ( widget.Shortcut is { Length: > 0 } shortcut )
        {
            var room = new SKRect( bounds.Left, bounds.MidY - KeycapPainter.Height / 2, right, bounds.MidY + KeycapPainter.Height / 2 );
            right = KeycapPainter.Draw( canvas, _paint, _context, shortcut, room, widget.Enabled );
        }

        if ( widget.Detail is { Length: > 0 } detail )
        {
            var width = MathF.Min( _context.Measure( detail, 12, 400 ), (bounds.Width - 40) * 0.45f );
            _context.Text( canvas, _paint, detail, new( right - width, bounds.Top, right, bounds.Bottom ), Muted, 12, LabelAlign.End );
            right -= width + 8;
        }

        if ( TextRowPainter.TryDraw( _context, canvas, _paint, bounds, widget, right, ink ) )
        {
            return;
        }

        var label = new SKRect( bounds.Left + 46, bounds.Top, right, bounds.Bottom );
        if ( TryDrawEmphasised( canvas, widget.Emphasis, widget.Label, label, ink, widget.Enabled ) )
        {
            return;
        }

        _context.Text( canvas, _paint, widget.Label, label, ink, 13, weight: widget.Look == WidgetLook.Back ? 600 : 400 );
    }
}

file static class LocalNames
{
    internal const string MenuChevron = "menu.chevron";
}
