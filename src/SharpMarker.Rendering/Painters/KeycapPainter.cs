using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A row's keys, each in a keycap of its own: Help, the palette and the canvas menu draw keys alike, as a sunken plate with the key in
/// the secondary ink, so a command with two keys shows two before anyone changes one of them.
/// </summary>
internal static class KeycapPainter
{
    /// <summary>A keycap's height at the chrome's own text size.</summary>
    internal const float Height = 20;

    private const float FontSize = 11;

    private const int FontWeight = 400;

    private const float Padding = 6;

    private const float Radius = 5;

    /// <summary>The space between two keys of one command.</summary>
    private const float Gap = 4;

    /// <summary>The space between the first key and whatever the row shows before it.</summary>
    private const float LeadingGap = 8;

    /// <summary>What stands for the keys left out, as it ends a label shortened to fit.</summary>
    private const string Ellipsis = "…";

    /// <summary>
    /// Draws the keys at the right of <paramref name="room"/>, as tall as the room, and answers where the rest of the row must end. When
    /// they do not all fit, the first keys stay, the first being the command's main key, and a keycap with an ellipsis takes the place of
    /// the rest, as the single key pill Help drew before ended its list in one. A first key with no room for the ellipsis beside it is
    /// shown alone, shortened to fit if it must be.
    /// </summary>
    internal static float Draw( SKCanvas canvas, SKPaint paint, ChromeContext context, string shortcut, SKRect room, bool enabled )
    {
        var keys = context.Keys( shortcut );
        var whole = WholeKeys( context, keys, room.Width );
        var ink = enabled ? context.Palette.Soft : context.Palette.Muted;
        if ( whole == 0 )
        {
            return Keycap( canvas, paint, context, keys[0], room, room.Right, ink ) - LeadingGap;
        }

        var right = room.Right;
        if ( whole < keys.Length )
        {
            right = Keycap( canvas, paint, context, Ellipsis, room, right, ink ) - Gap;
        }

        for ( var index = whole - 1; index >= 0; index-- )
        {
            right = Keycap( canvas, paint, context, keys[index], room, right, ink ) - (index == 0 ? LeadingGap : Gap);
        }

        return right;
    }

    /// <summary>
    /// How many keys from the first fit whole in <paramref name="width"/>: all of them, or else as many as leave room for the ellipsis
    /// after them, which may be none.
    /// </summary>
    private static int WholeKeys( ChromeContext context, string[] keys, float width )
    {
        var ellipsisRoom = Gap + KeycapWidth( context, Ellipsis );
        var used = 0f;
        var withEllipsis = 0;
        for ( var index = 0; index < keys.Length; index++ )
        {
            used += KeycapWidth( context, keys[index] ) + (index == 0 ? 0 : Gap);
            if ( used > width )
            {
                return withEllipsis;
            }

            if ( used + ellipsisRoom <= width )
            {
                withEllipsis = index + 1;
            }
        }

        return keys.Length;
    }

    /// <summary>Draws one keycap ending at <paramref name="right"/>, shortened at the room's left edge, and answers where it starts.</summary>
    private static float Keycap( SKCanvas canvas, SKPaint paint, ChromeContext context, string key, SKRect room, float right, SKColor ink )
    {
        var left = MathF.Max( room.Left, right - KeycapWidth( context, key ) );
        var cap = new SKRect( left, room.Top, right, room.Bottom );
        ChromeContext.Plate( canvas, paint, cap, context.Palette.Badge, Radius );
        context.Text( canvas, paint, key, cap, ink, FontSize, LabelAlign.Center );

        return left;
    }

    private static float KeycapWidth( ChromeContext context, string key ) => context.Measure( key, FontSize, FontWeight ) + 2 * Padding;
}
