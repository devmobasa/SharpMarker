using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Notices;

internal sealed record InlinePrompt( Rect2 Anchor, string Initial, int MaximumCharacters, string Placeholder, string Hint, string LengthHint );

internal sealed partial class PromptSurface
{
    private const float InlineGapPixels = 4;

    private const float InlineHeightPixels = 40;

    private static Rect2 InlineBounds( Rect2 free, Rect2 anchor, float width )
    {
        var height = MathF.Min( InlineHeightPixels, free.Height );
        var top = anchor.Bottom + InlineGapPixels;
        if ( top + height > free.Bottom )
        {
            top = anchor.Top - InlineGapPixels - height;
        }

        var x = Math.Clamp( anchor.Left, free.Left, free.Right - width );
        var y = Math.Clamp( top, free.Top, free.Bottom - height );

        return new( x, y, x + width, y + height );
    }
}
