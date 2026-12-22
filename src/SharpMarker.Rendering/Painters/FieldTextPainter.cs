using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>How a single-line field draws its text and caret.</summary>
/// <param name="CaretGap">The space between the letter before the caret and the caret.</param>
/// <param name="CaretRoom">What the caret takes at the end of a text longer than its box.</param>
/// <param name="CaretHeight">A caret of its own height, on whole pixels; null for one as tall as the line.</param>
/// <param name="Ink">The colour of the text, its caret and its underline; null for the panel's ink.</param>
internal readonly record struct FieldTextStyle( TextStyle Text, float CaretWidth, float CaretGap, float CaretRoom, float? CaretHeight = null,
    SKColor? Ink = null );

/// <summary>
/// The text of a single-line field with its selection, its caret and the line under an input method's composition. A text longer than its
/// box moves left as far as it must to show the caret.
/// </summary>
internal static class FieldTextPainter
{
    private const byte SelectionAlpha = 80;

    internal static void Paint( SKCanvas canvas, SKPaint paint, SKRect box, InlineTextFieldVisual field, FieldTextStyle style, ChromeContext context )
    {
        var value = field.Composed;
        var layout = context.TextEngine.Layout( value, style.Text, null, context.Language );
        var caret = CaretX( layout, field );
        var left = box.Left - MathF.Max( 0, caret - box.Width + style.CaretRoom );
        var top = box.MidY - layout.Size.Height / 2;
        var start = Math.Min( field.Caret, field.Anchor );
        if ( field.Preedit.Length == 0 && field.Caret != field.Anchor )
        {
            paint.Color = context.Accent.WithAlpha( SelectionAlpha );
            foreach ( var part in TextLineGeometry.Selection( layout, start, Math.Max( field.Caret, field.Anchor ) ) )
            {
                canvas.DrawRect( new SKRect( left + part.Left, top + part.Top, left + part.Right, top + part.Bottom ), paint );
            }
        }

        paint.Color = style.Ink ?? context.Ink;
        context.TextEngine.Draw( canvas, value, style.Text, null, new( left, top ), paint, context.Language );
        if ( field.Focused )
        {
            canvas.DrawRect( CaretBounds( box, left + caret + style.CaretGap, layout.Size.Height, style ), paint );
        }

        foreach ( var part in TextLineGeometry.Selection( layout, start, start + field.Preedit.Length ) )
        {
            canvas.DrawRect( left + part.Left, top + part.Bottom - 1, part.Width, 1, paint );
        }
    }

    internal static SKRect CaretBounds( SKRect box, float x, float lineHeight, FieldTextStyle style )
    {
        if ( style.CaretHeight is not { } height )
        {
            return SKRect.Create( x, box.MidY - lineHeight / 2, style.CaretWidth, lineHeight );
        }

        // Whole pixels keep a thin caret crisp instead of smearing it into grey.
        return SKRect.Create( MathF.Round( x ), MathF.Round( box.MidY - height / 2 ), style.CaretWidth, height );
    }

    private static float CaretX( TextLayout layout, InlineTextFieldVisual field )
    {
        if ( layout.Lines.IsEmpty )
        {
            return 0;
        }

        if ( field.Preedit.Length == 0 )
        {
            return TextLineGeometry.CaretX( layout.Lines[0], field.Caret, field.CaretAlternative );
        }

        var composed = Math.Min( field.Caret, field.Anchor ) + Math.Clamp( field.PreeditCaret, 0, field.Preedit.Length );

        return TextLineGeometry.CaretX( layout.Lines[0], composed, field.CaretAlternative );
    }
}
