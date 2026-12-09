using SharpMarker.Domain;
using SharpMarker.Interaction.Find;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>Find on the page: the highlight over each match, the current one stronger, and the query field with its caret and selection.</summary>
internal sealed class FindPainter( ChromeContext context ) : IDisposable
{
    private static readonly TextStyle FindStyle = new( FontNames.Sans, InlineTextFieldVisual.FontSize );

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
        var value = ComposedQuery( field );
        if ( value.Length == 0 )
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

        PaintFindText( canvas, bounds, field, value );
    }

    private void PaintFindText( SKCanvas canvas, SKRect bounds, InlineTextFieldVisual field, string value )
    {
        var layout = context.TextEngine.Layout( value, FindStyle, null, context.Language );
        var caret = field.Preedit.Length > 0 ? Math.Min( field.Caret, field.Anchor ) + Math.Clamp( field.PreeditCaret, 0, field.Preedit.Length ) : field.Caret;
        var x = FindCaretX( layout, caret, field.CaretAlternative );
        var left = bounds.Left - MathF.Max( 0, x - bounds.Width + InlineTextFieldVisual.CaretRoom );
        var top = bounds.MidY - layout.Size.Height / 2;
        if ( field.Preedit.Length == 0 && field.Caret != field.Anchor )
        {
            _paint.Color = Accent.WithAlpha( LocalNames.SelectionAlpha );
            foreach ( var rectangle in TextLineGeometry.Selection( layout, Math.Min( field.Caret, field.Anchor ), Math.Max( field.Caret, field.Anchor ) ) )
            {
                canvas.DrawRect( new SKRect( left + rectangle.Left, top + rectangle.Top, left + rectangle.Right, top + rectangle.Bottom ), _paint );
            }
        }

        _paint.Color = Ink;
        context.TextEngine.Draw( canvas, value, FindStyle, null, new( left, top ), _paint, context.Language );
        if ( field.Focused )
        {
            canvas.DrawRect( left + x, top, LocalNames.CaretWidth, layout.Size.Height, _paint );
        }

        if ( field.Preedit.Length > 0 )
        {
            var start = Math.Min( field.Caret, field.Anchor );
            foreach ( var rectangle in TextLineGeometry.Selection( layout, start, start + field.Preedit.Length ) )
            {
                canvas.DrawRect( left + rectangle.Left, top + rectangle.Bottom - 1, rectangle.Width, 1, _paint );
            }
        }
    }

    private static string ComposedQuery( InlineTextFieldVisual field )
    {
        if ( field.Preedit.Length == 0 )
        {
            return field.Text;
        }

        var start = Math.Min( field.Caret, field.Anchor );
        var end = Math.Max( field.Caret, field.Anchor );

        return field.Text[..start] + field.Preedit + field.Text[end..];
    }

    private static float FindCaretX( TextLayout layout, int offset, bool alternative )
    {
        if ( layout.Lines.IsEmpty )
        {
            return 0;
        }

        return TextLineGeometry.CaretX( layout.Lines[0], offset, alternative );
    }

    public void Dispose( ) => _paint.Dispose( );
}

file static class LocalNames
{
    internal const float Radius = 4;

    internal const float CaretWidth = 1.5f;

    internal const byte SelectionAlpha = 80;

    internal const byte ErrorAlpha = 48;

    internal const byte CurrentAlpha = 68;

    internal const byte OtherAlpha = 28;

    internal const byte OtherEdgeAlpha = 120;

    internal const float CurrentEdgeWidth = 2;

    internal const float OtherEdgeWidth = 1;

    internal static readonly SKColor MatchColor = new( 255, 210, 60 );

    internal static readonly SKColor ErrorColor = new( 230, 80, 80 );
}
