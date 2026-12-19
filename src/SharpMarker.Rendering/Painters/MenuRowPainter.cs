using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A menu row, as the palette, the canvas menu and the other list menus draw it: an icon column (the icon, or a check for a chosen row
/// without one), the label, then right-aligned the muted summary and chevron of a submenu and the row's keys in keycaps. The row the
/// keyboard or the pointer has chosen is filled with the accent and its text drawn in the accent's own ink, so it stands out without a
/// ring; a destructive row is filled with the danger colour instead. A chosen row that cannot run keeps the quiet plate and the ring.
/// </summary>
internal static class MenuRowPainter
{
    private const float PlateInsetX = 8;

    private const float PlateInsetY = 1;

    private const float IconCenter = 26;

    private const float IconSize = 18;

    private const float CheckSize = 16;

    private const float LabelInset = 46;

    private const float EndInset = 16;

    private const float ChevronCenter = 6;

    private const float ChevronSize = 14;

    private const float ChevronRoom = 18;

    private const float DetailShare = 0.45f;

    private const float DetailGap = 8;

    private const float DetailSize = 12;

    private const float LabelSize = 13;

    private const int Regular = 400;

    private const int SemiBold = 600;

    /// <summary>How strongly a chosen row's keycaps and summary show its ink against the fill.</summary>
    private const byte KeycapPlateAlpha = 46;

    private const byte DetailAlpha = 210;

    private const string MenuChevron = "menu.chevron";

    internal static void Paint( SKCanvas canvas, SKRect bounds, WidgetVisual widget, ChromeContext context, SKPaint paint )
    {
        var plate = ChromeContext.Inset( bounds, PlateInsetX, PlateInsetY );
        var chosen = IsChosen( widget );
        PaintPlate( canvas, plate, widget, chosen, context, paint );

        var ink = Ink( widget, chosen, context );
        var accentInk = chosen ? ink : context.LinkInk;
        PaintIcon( canvas, bounds, widget, ink, accentInk, context, paint );

        var right = bounds.Right - EndInset;
        if ( widget.Opens )
        {
            var chevron = widget.Enabled ? Quiet( ink, chosen, context.Palette.Soft ) : context.Palette.Muted;
            context.Icon( canvas, paint, MenuChevron, new( right - ChevronCenter, bounds.MidY ), ChevronSize, chevron );
            right -= ChevronRoom;
        }

        if ( widget.Shortcut is { Length: > 0 } shortcut )
        {
            right = Keys( canvas, bounds, widget, shortcut, right, chosen ? ink : null, context, paint );
        }

        if ( widget.Detail is { Length: > 0 } detail )
        {
            var width = MathF.Min( context.Measure( detail, DetailSize, Regular ), (bounds.Width - 40) * DetailShare );
            var box = new SKRect( right - width, bounds.Top, right, bounds.Bottom );
            context.Text( canvas, paint, detail, box, Quiet( ink, chosen, context.Palette.Muted ), DetailSize, LabelAlign.End );
            right -= width + DetailGap;
        }

        if ( TextRowPainter.TryDraw( context, canvas, paint, bounds, widget, right, ink ) )
        {
            return;
        }

        var label = new SKRect( bounds.Left + LabelInset, bounds.Top, right, bounds.Bottom );
        if ( TryDrawEmphasised( canvas, widget.Emphasis, widget.Label, label, ink, widget.Enabled ? accentInk : ink, context, paint ) )
        {
            return;
        }

        context.Text( canvas, paint, widget.Label, label, ink, LabelSize, weight: widget.Look == WidgetLook.Back ? SemiBold : Regular );
    }

    /// <summary>The row the keyboard or the pointer has chosen, when it can run: only such a row is filled.</summary>
    private static bool IsChosen( WidgetVisual widget ) => widget is { Enabled: true } and ({ Focused: true } or { Hovered: true });

    private static void PaintPlate( SKCanvas canvas, SKRect plate, WidgetVisual widget, bool chosen, ChromeContext context, SKPaint paint )
    {
        var danger = widget is { Destructive: true, Enabled: true };
        if ( chosen )
        {
            ChromeContext.Plate( canvas, paint, plate, danger ? context.Palette.Danger : context.Accent );

            return;
        }

        if ( widget is { Focused: true } or { Hovered: true } )
        {
            ChromeContext.Plate( canvas, paint, plate, danger ? context.Palette.DangerPlate : context.Palette.Hover );
        }

        if ( widget.Focused )
        {
            context.FocusRing( canvas, paint, plate );
        }
    }

    /// <summary>The label's ink: the accent's own text colour on the accent, the panel's on the danger fill, else the row's usual ink.</summary>
    private static SKColor Ink( WidgetVisual widget, bool chosen, ChromeContext context )
    {
        if ( !widget.Enabled )
        {
            return context.Palette.Muted;
        }

        if ( chosen )
        {
            return widget.Destructive ? context.Palette.Panel : context.AccentText;
        }

        return widget.Destructive ? context.Palette.Danger : context.Ink;
    }

    /// <summary>Secondary text: the chosen row's ink a little softened, or the quieter colour an unchosen row uses.</summary>
    private static SKColor Quiet( SKColor ink, bool chosen, SKColor quiet ) => chosen ? ink.WithAlpha( DetailAlpha ) : quiet;

    private static void PaintIcon( SKCanvas canvas, SKRect bounds, WidgetVisual widget, SKColor ink, SKColor accentInk, ChromeContext context,
        SKPaint paint )
    {
        var checkedRow = widget.Checked == true;
        var icon = widget.Look == WidgetLook.Back ? ProtocolNames.MenuBack : widget.IconKey ?? (checkedRow ? ProtocolNames.MenuCheck : null);
        if ( icon is null )
        {
            return;
        }

        var size = widget.IconKey is null ? CheckSize : IconSize;
        var tint = checkedRow && widget.Enabled ? accentInk : ink;
        context.Icon( canvas, paint, icon, new( bounds.Left + IconCenter, bounds.MidY ), size, tint );
    }

    /// <summary>The row's keys at the right, on caps that show the chosen row's ink faintly over its fill; answers where the rest ends.</summary>
    private static float Keys( SKCanvas canvas, SKRect bounds, WidgetVisual widget, string shortcut, float right, SKColor? chosenInk,
        ChromeContext context, SKPaint paint )
    {
        var room = new SKRect( bounds.Left, bounds.MidY - KeycapPainter.Height / 2, right, bounds.MidY + KeycapPainter.Height / 2 );
        if ( chosenInk is not { } ink )
        {
            return KeycapPainter.Draw( canvas, paint, context, shortcut, room, widget.Enabled );
        }

        return KeycapPainter.Draw( canvas, paint, context, shortcut, room, ink.WithAlpha( KeycapPlateAlpha ), ink );
    }

    /// <summary>
    /// Draws the label with the parts the query matched semi-bold and in <paramref name="emphasis"/>, on the plain label's baseline, and
    /// reports whether it did. A label too long for its box is left to the plain painter, which shortens it with an ellipsis: cutting the
    /// pieces could hide what matched. The pieces come with the row, so hovering it lays out and allocates nothing new.
    /// </summary>
    private static bool TryDrawEmphasised( SKCanvas canvas, ImmutableArray<LabelRun> runs, string label, SKRect box, SKColor ink, SKColor emphasis,
        ChromeContext context, SKPaint paint )
    {
        if ( runs.IsDefaultOrEmpty || RunsWidth( runs, context ) > box.Width )
        {
            return false;
        }

        var line = context.TextEngine.Layout( label, context.Style( LabelSize, Regular ), null, context.Language );
        var baseline = box.MidY - line.Size.Height / 2 + FirstBaseline( line );
        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( box );
        paint.Style = SKPaintStyle.Fill;
        var x = box.Left;
        foreach ( var run in runs )
        {
            var style = RunStyle( run, context );
            var layout = context.TextEngine.Layout( run.Text, style, null, context.Language );
            paint.Color = context.HelpInk( run.Emphasised ? emphasis : ink );
            context.TextEngine.Draw( canvas, run.Text, style, null, new( x, baseline - FirstBaseline( layout ) ), paint, context.Language );
            x += layout.Size.Width;
        }

        return true;
    }

    private static float RunsWidth( ImmutableArray<LabelRun> runs, ChromeContext context )
    {
        var width = 0f;
        foreach ( var run in runs )
        {
            width += context.TextEngine
                .Layout( run.Text, RunStyle( run, context ), null, context.Language ).Size.Width;
        }

        return width;
    }

    private static TextStyle RunStyle( LabelRun run, ChromeContext context ) => context.Style( LabelSize, run.Emphasised ? SemiBold : Regular );

    private static float FirstBaseline( TextLayout layout ) => layout.Lines.IsDefaultOrEmpty ? layout.Size.Height : layout.Lines[0].Baseline;
}
