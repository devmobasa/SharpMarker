using SharpMarker.Domain;
using SharpMarker.Interaction.Find;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Find on the page: the highlight over each match, the current one stronger, and the box of a single-line text field.</summary>
internal sealed class FindPainter( ChromeContext context ) : IDisposable
{
    private static readonly FieldTextStyle FieldText = new( new( FontNames.Sans, InlineTextFieldVisual.FontSize ),
        LocalNames.CaretWidth, CaretGap: 0, InlineTextFieldVisual.CaretRoom );

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKColor Panel => context.Panel;

    private SKColor Ink => context.Ink;

    private SKColor Accent => context.Accent;

    private SKColor Muted => context.Palette.Muted;

    internal void Highlight( SKCanvas canvas, SKRect bounds, FindHighlightVisual highlight )
    {
        context.ResetPaint( _paint );
        _paint.Color = LocalNames.MatchColor.WithAlpha( highlight.Current ? LocalNames.CurrentAlpha : LocalNames.OtherAlpha );
        canvas.DrawRoundRect( bounds, LocalNames.Radius, LocalNames.Radius, _paint );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = highlight.Current ? LocalNames.CurrentEdgeWidth : LocalNames.OtherEdgeWidth;
        _paint.Color = LocalNames.MatchColor.WithAlpha( highlight.Current ? byte.MaxValue : LocalNames.OtherEdgeAlpha );
        bounds.Inflate( -_paint.StrokeWidth / 2, -_paint.StrokeWidth / 2 );
        canvas.DrawRoundRect( bounds, LocalNames.Radius, LocalNames.Radius, _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    internal void Field( SKCanvas canvas, SKRect bounds, InlineTextFieldVisual field )
    {
        context.ResetPaint( _paint );
        if ( field.OnSearchPlate )
        {
            SearchFieldPainter.Query( canvas, bounds, field, context, _paint );

            return;
        }

        _paint.Color = field.Error ? LocalNames.ErrorColor.WithAlpha( LocalNames.ErrorAlpha ) : Panel;
        canvas.DrawRoundRect( bounds, LocalNames.Radius, LocalNames.Radius, _paint );
        if ( field.Focused || field.Error )
        {
            _paint.Style = SKPaintStyle.Stroke;
            _paint.StrokeWidth = 1;
            _paint.Color = field.Error ? LocalNames.ErrorColor : Accent;
            canvas.DrawRoundRect( bounds, LocalNames.Radius, LocalNames.Radius, _paint );
            _paint.Style = SKPaintStyle.Fill;
        }

        using var scope = new CanvasScope( canvas );
        bounds.Inflate( -InlineTextFieldVisual.Padding, 0 );
        canvas.ClipRect( bounds );
        if ( field.Composed.Length == 0 )
        {
            context.Label( canvas, _paint, field.Placeholder, bounds, Muted );
            if ( field.Focused )
            {
                _paint.Color = Ink;
                canvas.DrawRect( bounds.Left, bounds.MidY - InlineTextFieldVisual.FontSize / 2,
                    LocalNames.CaretWidth, InlineTextFieldVisual.FontSize, _paint );
            }

            return;
        }

        FieldTextPainter.Paint( canvas, _paint, bounds, field, FieldText, context );
    }

    public void Dispose( ) => _paint.Dispose( );
}

file static class LocalNames
{
    internal const float Radius = 4;

    internal const float CaretWidth = 1.5f;

    internal const byte ErrorAlpha = 48;

    internal const byte CurrentAlpha = 68;

    internal const byte OtherAlpha = 28;

    internal const byte OtherEdgeAlpha = 120;

    internal const float CurrentEdgeWidth = 2;

    internal const float OtherEdgeWidth = 1;

    internal static readonly SKColor MatchColor = new( 255, 210, 60 );

    internal static readonly SKColor ErrorColor = new( 230, 80, 80 );
}
