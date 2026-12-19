using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A footer drawn as keys: its lead at the start in the quiet ink, then at the end each action's name followed by its key in a keycap,
/// as the palette's rows show theirs. A footer too narrow for every hint whole is left to the plain one-line footer.
/// </summary>
internal static class FooterHintsPainter
{
    /// <summary>The space between one hint's key and the next hint's name.</summary>
    private const float HintGap = 14;

    /// <summary>The space between a hint's name and its key.</summary>
    private const float NameGap = 6;

    /// <summary>The space kept between the lead and the first hint.</summary>
    private const float LeadGap = 12;

    private const int Weight = 400;

    internal static bool TryDraw( SKCanvas canvas, SKRect box, KeyHints hints, ChromeContext context, SKPaint paint )
    {
        var width = HintsWidth( hints, context );
        if ( width > box.Width )
        {
            return false;
        }

        var height = MathF.Min( KeycapPainter.Height, box.Height - 2 );
        var right = box.Right;
        for ( var index = hints.Hints.Length - 1; index >= 0; index-- )
        {
            right = DrawHint( canvas, box, hints.Hints[index], right, height, context, paint ) - HintGap;
        }

        if ( hints.Lead is { } lead )
        {
            var room = new SKRect( box.Left, box.Top, MathF.Max( box.Left, right + HintGap - LeadGap ), box.Bottom );
            context.Text( canvas, paint, lead, room, context.Palette.Muted, PanelGrid.HintFontSize );
        }

        return true;
    }

    /// <summary>Draws one hint ending at <paramref name="right"/>, the key's cap last, and answers where its name starts.</summary>
    private static float DrawHint( SKCanvas canvas, SKRect box, KeyHint hint, float right, float height, ChromeContext context, SKPaint paint )
    {
        var cap = new SKRect( right - KeycapPainter.Width( context, hint.Key ), box.MidY - height / 2, right, box.MidY + height / 2 );
        KeycapPainter.Draw( canvas, paint, context, hint.Key, cap, enabled: true );

        var name = context.Measure( hint.Label, PanelGrid.HintFontSize, Weight );
        var nameRight = cap.Left - NameGap;
        context.Text( canvas, paint, hint.Label, new( nameRight - name, box.Top, nameRight, box.Bottom ), context.Palette.Soft, PanelGrid.HintFontSize );

        return nameRight - name;
    }

    /// <summary>How wide the hints are with their gaps, and the lead's shortest useful width when there is one.</summary>
    private static float HintsWidth( KeyHints hints, ChromeContext context )
    {
        var width = 0f;
        foreach ( var hint in hints.Hints )
        {
            width += context.Measure( hint.Label, PanelGrid.HintFontSize, Weight ) + NameGap + KeycapPainter.Width( context, hint.Key ) + HintGap;
        }

        if ( hints.Lead is { } lead )
        {
            width += context.Measure( lead, PanelGrid.HintFontSize, Weight ) + LeadGap;
        }

        return width - HintGap;
    }
}
