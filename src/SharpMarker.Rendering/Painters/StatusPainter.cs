using SharpMarker.Interaction.Chrome;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The status bar's segments, which act when clicked, as wayscriber's status chips do.</summary>
internal sealed class StatusPainter( ChromeContext context ) : IDisposable
{
    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKColor Panel => context.Panel;

    private SKColor Ink => context.Ink;

    private SKColor PressedPlate => context.PressedPlate;

    private SKColor RaisedHover => context.Palette.RaisedHover;

    private SKColor SeparatorText => context.Edge( 170 );

    internal void Paint( SKCanvas canvas, SKRect bounds, StatusVisual status )
    {
        context.ResetPaint( _paint );
        _paint.Color = status.Background is { } background ? RenderPrimitives.Color( background, 1 ) : Panel;
        canvas.DrawRoundRect( bounds, 8, 8, _paint );
        context.Hairline( canvas, _paint, bounds, 8 );
        _paint.Style = SKPaintStyle.Fill;
        if ( status.Parts.IsEmpty )
        {
            StatusLabel( canvas, bounds, status );
        }
        else
        {
            Status( canvas, bounds, status );
        }
    }

    private void StatusLabel( SKCanvas canvas, SKRect bounds, StatusVisual status )
    {
        var ink = status.TextColor is { } color ? RenderPrimitives.Color( color, 1 ) : Ink;
        var font = status.TextStyle;
        if ( font.Family == StatusVisual.Font.Family )
        {
            context.Label( canvas, _paint, status.Line, bounds, ink, font.Size );

            return;
        }

        context.Text( canvas, _paint, status.Line, ChromeContext.Inset( bounds, status.Padding, 0 ), ink, font.Size, weight: font.Weight, family: font.Family );
    }

    /// <summary>
    /// The hovered or pressed segment sits on a plate the height of a button's, the separators are dimmer than the text, and the colour
    /// dot is ringed so that a colour like the pill's still shows on it. A segment cut short ends with an ellipsis.
    /// </summary>
    private void Status( SKCanvas canvas, SKRect bounds, StatusVisual status )
    {
        using var clip = new CanvasScope( canvas );
        canvas.ClipRect( bounds );
        var font = status.TextStyle;
        var foreground = status.TextColor is { } textColor ? RenderPrimitives.Color( textColor, 1 ) : Ink;
        var separator = status.TextColor is null ? SeparatorText : foreground.WithAlpha( ( byte ) (foreground.Alpha * 2 / 3) );
        if ( (status.Pressed ?? status.Hovered) is { } active && active < status.Parts.Length )
        {
            var plate = RenderPrimitives.Rect( status.Parts[active].Hit );
            plate = new( MathF.Max( plate.Left, bounds.Left + 3 ), plate.Top + 3, MathF.Min( plate.Right, bounds.Right - 3 ), plate.Bottom - 3 );
            ChromeContext.Plate( canvas, _paint, plate, status.Pressed is not null ? PressedPlate : RaisedHover, 5 );
        }

        var separatorWidth = context.TextEngine.Layout( StatusVisual.Separator, font, null, context.Language ).Size.Width;
        foreach ( var left in status.Separators )
        {
            context.Text( canvas, _paint, StatusVisual.Separator, new( left, bounds.Top, left + separatorWidth + 1, bounds.Bottom ),
                separator, font.Size, weight: font.Weight, family: font.Family );
        }

        foreach ( var part in status.Parts )
        {
            if ( !part.Segment.IsDot )
            {
                context.Text( canvas, _paint, part.Segment.Label, new( part.X, bounds.Top, part.X + part.Width + 1, bounds.Bottom ), foreground, font.Size,
                    weight: font.Weight, family: font.Family );

                continue;
            }

            var center = new SKPoint( part.X + part.Width / 2, bounds.MidY );
            _paint.Style = SKPaintStyle.Fill;
            if ( part.Segment.Color is not { } color )
            {
                _paint.Color = foreground;
                canvas.DrawCircle( center, 3, _paint );

                continue;
            }

            _paint.Color = RenderPrimitives.Color( color, 1 );
            canvas.DrawCircle( center, part.Width / 2, _paint );
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1;
            _paint.Color = context.Edge( 150 );
            canvas.DrawCircle( center, part.Width / 2 + 0.5f, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }
    }

    public void Dispose( ) => _paint.Dispose( );
}
