using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Presentation;

/// <summary>
/// Where passthrough's chip is and how it shows, from the output size and the passthrough settings: the one source for the chip's drawing,
/// its pointer claims, the input region while input passes through, the size refusal and the input HUD's obstacle, so they never disagree.
/// </summary>
/// <param name="Chip">The chip, in surface coordinates with whole edges; none when the chip is hidden.</param>
/// <param name="Compact">A compact pill: the buttons without the label.</param>
internal readonly record struct PassthroughLayout( Rect2? Chip, bool Compact )
{
    private const float FullWidth = 340;

    private const float CompactWidth = 112;

    private const float Height = 36;

    private const float Margin = 8;

    internal static PassthroughLayout For( Size2 size, PassthroughConfig config )
    {
        if ( config.Chip == PassthroughChip.Hidden )
        {
            return new( null, false );
        }

        var compact = config.Chip == PassthroughChip.Compact;
        var width = MathF.Floor( MathF.Max( 0, MathF.Min( compact ? CompactWidth : FullWidth, size.Width - 2 * Margin ) ) );
        var height = MathF.Floor( MathF.Max( 0, MathF.Min( Height, size.Height - 2 * Margin ) ) );
        var left = config.ChipPosition switch
        {
            PassthroughChipPosition.TopLeft or PassthroughChipPosition.BottomLeft => Margin,
            PassthroughChipPosition.TopRight or PassthroughChipPosition.BottomRight => MathF.Floor( size.Width - Margin - width ),
            _ => MathF.Floor( (size.Width - width) / 2 )
        };

        var top = config.ChipPosition is PassthroughChipPosition.Bottom or PassthroughChipPosition.BottomLeft or PassthroughChipPosition.BottomRight
            ? MathF.Floor( size.Height - Margin - height )
            : Margin;

        return new( new Rect2( left, top, left + width, top + height ), compact );
    }

    /// <summary>Whether passthrough fits the output with its chip and buttons; a hidden chip always does.</summary>
    internal static bool Fits( Size2 size, PassthroughConfig config ) =>
        config.Chip == PassthroughChip.Hidden || size.Width >= (config.Chip == PassthroughChip.Compact ? 100 : 120) && size.Height >= 60;

    /// <summary>The input region while input passes through: the chip, or nothing at all when it is hidden.</summary>
    internal Rect2 InputArea => Chip ?? default;
}
