using SharpMarker.Domain;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Wayscriber's radial menu in this chrome's colours: wedges of the panel's colour with a hairline edge, lighter under the pointer and accent for the
/// current tool; the colours as a ring of their own; the size as an accent arc on a gauge across the top; and in the centre the
/// current tool, ringed in its colour as thick as its size, over the size.
/// </summary>
internal sealed class RadialMenuPainter( ChromeContext context ) : IDisposable
{
    /// <summary>The arc between neighbouring wedges, in pixels.</summary>
    private const float WedgeGap = 2;

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKColor Panel => context.Panel;

    private SKColor Ink => context.Ink;

    private SKColor Accent => context.Accent;

    private SKColor AccentText => context.AccentText;

    /// <summary>The accent's own hue, moved away from the panel: the edge of the current tool's wedge and the gauge's knob.</summary>
    private SKColor AccentEdge => context.LinkInk;

    private SKColor Raised => context.Palette.Raised;

    private SKColor RaisedHover => context.Palette.RaisedHover;

    private SKColor Soft => context.Palette.Soft;

    private SKColor Keycap => context.Palette.Keycap;

    internal void Paint( SKCanvas canvas, RadialMenuVisual menu )
    {
        context.ResetPaint( _paint );

        // On an output too small for it the whole menu shrinks about its centre, as its hit test does.
        canvas.Save( );
        canvas.Scale( menu.Scale, menu.Scale, menu.Center.X, menu.Center.Y );
        RadialDial( canvas, menu );
        canvas.Restore( );
    }

    private void RadialDial( SKCanvas canvas, RadialMenuVisual menu )
    {
        var center = new SKPoint( menu.Center.X, menu.Center.Y );

        // A translucent disc under the rings joins them into one dial; the band a group opens on shows through it.
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor( 0, 0, 0, 50 );
        canvas.DrawCircle( center.X, center.Y + 2, RadialMenuLayout.ColorRingOuterRadius + 2, _paint );
        _paint.Color = Panel.WithAlpha( 200 );
        canvas.DrawCircle( center, RadialMenuLayout.ChildBandOuterRadius, _paint );
        RadialColors( canvas, center, menu );
        for ( var index = 0; index < menu.Tools.Length; index++ )
        {
            var (start, sweep) = RadialMenuLayout.ToolArc( index );
            var tool = menu.Tools[index];
            Wedge( canvas, center, RadialMenuLayout.ToolRingInnerRadius, RadialMenuLayout.ToolRingOuterRadius, start, sweep,
                tool, Panel );

            var toolMiddle = (RadialMenuLayout.ToolRingInnerRadius + RadialMenuLayout.ToolRingOuterRadius) / 2;
            WedgeContent( canvas, RadialMenuLayout.At( menu.Center, start + sweep / 2, toolMiddle ), tool, 20, 11 );

            if ( tool.Opens )
            {
                GroupMark( canvas, menu.Center, start + sweep / 2, tool is { Active: true } or { Hovered: true } || menu.Expanded == index );
            }
        }

        if ( menu.Expanded is { } parent )
        {
            for ( var index = 0; index < menu.Children.Length; index++ )
            {
                var (start, sweep) = RadialMenuLayout.ChildArc( parent, index, menu.Children.Length );
                var child = menu.Children[index];
                Wedge( canvas, center, RadialMenuLayout.ToolRingOuterRadius + 1, RadialMenuLayout.ChildBandOuterRadius - 1, start, sweep,
                    child, Raised );

                var childMiddle = (RadialMenuLayout.ToolRingOuterRadius + RadialMenuLayout.ChildBandOuterRadius) / 2;
                WedgeContent( canvas, RadialMenuLayout.At( menu.Center, start + sweep / 2, childMiddle ), child, 17, 10 );
            }
        }

        if ( menu.Size is { } size )
        {
            SizeGauge( canvas, center, size );
        }

        RadialCenter( canvas, center, menu );
    }

    /// <summary>The colours share their ring; recent ones are a little shorter, the pointer's is lighter and the current one ringed.</summary>
    private void RadialColors( SKCanvas canvas, SKPoint center, RadialMenuVisual menu )
    {
        for ( var index = 0; index < menu.Colors.Length; index++ )
        {
            var swatch = menu.Colors[index];
            var (start, sweep) = RadialMenuLayout.ColorArc( index, menu.Colors.Length );
            var outer = RadialMenuLayout.ColorRingOuterRadius - (swatch.Recent ? 5 : 0);
            using var path = Sector( center, RadialMenuLayout.ChildBandOuterRadius + 1, outer, start, sweep, WedgeGap );
            _paint.Style = SKPaintStyle.Fill;
            _paint.Color = Panel;
            canvas.DrawPath( path, _paint );
            _paint.Color = RenderPrimitives.Color( swatch.Color );
            canvas.DrawPath( path, _paint );
            if ( swatch.Hovered )
            {
                _paint.Color = new SKColor( 255, 255, 255, 90 );
                canvas.DrawPath( path, _paint );
            }

            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = swatch.Active ? 2.5f : 1;

            // A dark colour would vanish into the chrome, so its edge is light.
            _paint.Color = swatch.Active ? Ink.WithAlpha( 230 ) :
                Dark( swatch.Color ) ? new SKColor( 255, 255, 255, 70 ) : new SKColor( 0, 0, 0, 100 );

            canvas.DrawPath( path, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }
    }

    private static bool Dark( Rgba color ) => 0.2126f * color.R + 0.7152f * color.G + 0.0722f * color.B < 60;

    private void Wedge( SKCanvas canvas, SKPoint center, float inner, float outer, float start, float sweep, RadialChoiceVisual choice, SKColor rest )
    {
        using var path = Sector( center, inner, outer, start, sweep, WedgeGap );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = choice.Active ? Accent : choice.Hovered ? RaisedHover : rest;
        canvas.DrawPath( path, _paint );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = choice.Active ? 2 : 1;
        _paint.Color = choice.Active ? AccentEdge : context.Edge( choice.Hovered ? ( byte ) 60 : ( byte ) 30 );
        canvas.DrawPath( path, _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>The icon over the name, and under it the key that chooses the tool, all centred on the wedge.</summary>
    private void WedgeContent( SKCanvas canvas, Point2 anchor, RadialChoiceVisual choice, float icon, float label )
    {
        var ink = RadialInk( choice );
        var top = choice.Key is null ? anchor.Y - 7 : anchor.Y - 12;

        // The icon's layer takes the paint's alpha, so it starts opaque.
        _paint.Color = SKColors.White;
        context.Icon( canvas, _paint, choice.Icon, new SKPoint( anchor.X, top ), icon, ink );
        var line = top + icon / 2 + 2;
        context.Text( canvas, _paint, choice.Label, new SKRect( anchor.X - 31, line, anchor.X + 31, line + label + 4 ), ink, label, LabelAlign.Center,
            choice.Active ? 600 : 400 );

        if ( choice.Key is not { } key )
        {
            return;
        }

        var width = context.Measure( key, 9, 600 ) + 8;
        var cap = new SKRect( anchor.X - width / 2, line + label + 5, anchor.X + width / 2, line + label + 18 );
        _paint.Color = Keycap;
        canvas.DrawRoundRect( cap, 3, 3, _paint );
        context.Text( canvas, _paint, key, cap, Ink.WithAlpha( 235 ), 9, LabelAlign.Center, 600 );
    }

    /// <summary>The accent's own text colour on the wedge of the current tool; the chrome's ink under the pointer, and a little fainter elsewhere.</summary>
    private SKColor RadialInk( RadialChoiceVisual choice )
    {
        if ( choice.Active )
        {
            return AccentText;
        }

        return choice.Hovered ? Ink : Ink.WithAlpha( 225 );
    }

    /// <summary>A small caret just outside a group points to where its tools open.</summary>
    private void GroupMark( SKCanvas canvas, Point2 center, float angle, bool lit )
    {
        var tip = RadialMenuLayout.At( center, angle, RadialMenuLayout.ToolRingOuterRadius + 9 );
        var left = RadialMenuLayout.At( center, angle - 0.06f, RadialMenuLayout.ToolRingOuterRadius + 3 );
        var right = RadialMenuLayout.At( center, angle + 0.06f, RadialMenuLayout.ToolRingOuterRadius + 3 );
        using var builder = new SKPathBuilder( );
        builder.MoveTo( tip.X, tip.Y );
        builder.LineTo( left.X, left.Y );
        builder.LineTo( right.X, right.Y );
        builder.Close( );
        using var caret = builder.Detach( );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = lit ? Ink : context.Edge( 140 );
        canvas.DrawPath( caret, _paint );
    }

    /// <summary>A track across the top, the size up to its knob in accent; lighter under the pointer and while dragged.</summary>
    private void SizeGauge( SKCanvas canvas, SKPoint center, RadialSizeVisual size )
    {
        var radius = (RadialMenuLayout.ColorRingOuterRadius + RadialMenuLayout.SizeGaugeOuterRadius) / 2;
        var oval = new SKRect( center.X - radius, center.Y - radius, center.X + radius, center.Y + radius );
        var lit = size is { Hovered: true } or { Dragging: true };
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeCap = SKStrokeCap.Round;
        _paint.StrokeWidth = 8;
        _paint.Color = lit ? RaisedHover : Raised;
        canvas.DrawArc( oval, SkiaAngle( RadialMenuLayout.SizeGaugeStartAngle ), SkiaSweep( RadialMenuLayout.SizeGaugeSweepAngle ), false, _paint );
        _paint.Color = Accent;
        var fraction = Math.Clamp( size.Fraction, 0, 1 );
        if ( fraction > 0 )
        {
            var filled = fraction * RadialMenuLayout.SizeGaugeSweepAngle;
            canvas.DrawArc( oval, SkiaAngle( RadialMenuLayout.SizeGaugeStartAngle ), SkiaSweep( filled ), false, _paint );
        }

        _paint.StrokeCap = SKStrokeCap.Butt;
        _paint.Style = SKPaintStyle.Fill;
        var knob = RadialMenuLayout.At( new( center.X, center.Y ), RadialMenuLayout.SizeAngle( fraction ), radius );
        _paint.Color = AccentEdge;
        canvas.DrawCircle( knob.X, knob.Y, lit ? 6 : 5, _paint );
    }

    /// <summary>The well that closes the menu: the current tool ringed in its colour, as thick as its size, over the size.</summary>
    private void RadialCenter( SKCanvas canvas, SKPoint center, RadialMenuVisual menu )
    {
        var radius = RadialMenuLayout.CenterRadius;
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = menu.CenterHovered ? RaisedHover : Panel;
        canvas.DrawCircle( center, radius, _paint );
        var ring = 1.5f + Math.Clamp( menu.Size?.Fraction ?? 0, 0, 1 ) * 3.5f;
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = ring;
        _paint.Color = RenderPrimitives
            .Color( menu.ToolColor )
            .WithAlpha( 255 );

        canvas.DrawCircle( center, radius - 2 - ring / 2, _paint );
        _paint.StrokeWidth = 1;
        _paint.Color = context.Edge( 40 );
        canvas.DrawCircle( center, radius - 0.5f, _paint );
        _paint.Style = SKPaintStyle.Fill;
        var label = menu.Size?.Value;
        _paint.Color = SKColors.White;
        context.Icon( canvas, _paint, menu.ToolIcon, new SKPoint( center.X, center.Y - (label is null ? 0 : 5) ), 20, Ink );
        if ( label is not null )
        {
            context.Text( canvas, _paint, label, new SKRect( center.X - 20, center.Y + 7, center.X + 20, center.Y + 19 ), Soft, 9, LabelAlign.Center,
                600 );
        }
    }

    /// <summary>
    /// A ring's slice between two radii, with half the gap taken off each side along both arcs, so neighbours sit an even gap apart.
    /// Angles turn clockwise from straight up, as <see cref="RadialMenuLayout"/> measures them.
    /// </summary>
    private static SKPath Sector( SKPoint center, float inner, float outer, float start, float sweep, float gap )
    {
        var outerInset = MathF.Min( sweep / 4, gap / 2 / outer );
        var innerInset = MathF.Min( sweep / 4, gap / 2 / MathF.Max( 1, inner ) );
        using var builder = new SKPathBuilder( );
        builder.ArcTo( Oval( center, outer ), SkiaAngle( start + outerInset ), SkiaSweep( sweep - 2 * outerInset ), true );
        builder.ArcTo( Oval( center, inner ), SkiaAngle( start + sweep - innerInset ), -SkiaSweep( sweep - 2 * innerInset ), false );
        builder.Close( );

        return builder.Detach( );
    }

    private static SKRect Oval( SKPoint center, float radius ) => new( center.X - radius, center.Y - radius, center.X + radius, center.Y + radius );

    /// <summary>Skia measures from three o'clock in degrees; the layout from twelve in radians, both clockwise.</summary>
    private static float SkiaAngle( float angle ) => angle * 180 / MathF.PI - 90;

    private static float SkiaSweep( float sweep ) => sweep * 180 / MathF.PI;

    public void Dispose( ) => _paint.Dispose( );
}
