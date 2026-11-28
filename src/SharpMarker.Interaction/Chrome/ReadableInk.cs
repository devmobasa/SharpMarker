using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// Whether the colour the toolbar sets, the pen's or the text's, is hard to see on the current page's board, as
/// <see cref="InkContrast"/> judges it. Only a board has a known colour: the live desktop, a frozen desktop and a picture page stay quiet.
/// </summary>
/// <remarks>
/// Ink something keeps readable stays quiet too, as <see cref="InkReadability"/> says: highlighters are meant to be pale, and text with a
/// halo or a card reads on any board. Pen strokes and shapes that take the stroke halo are rimmed everywhere while it is on, and while it
/// is auto wherever its own rule finds their ink faint on this board. Callouts and other ink without a rim are judged by colour alone.
/// </remarks>
public static class ReadableInk
{
    /// <summary>Whether ink of this colour, drawn as <paramref name="target"/> or with the current tool, is hard to see on the board.</summary>
    public static bool IsHardToSee( Rgba ink, Rgba? board, Shape? target, ToolSettings tools, StrokeHalo halo )
    {
        if ( board is not { } color || !InkContrast.IsHardToSee( ink, color ) )
        {
            return false;
        }

        var keeper = Keeper( target, tools );

        return keeper == InkKeeper.Nothing || keeper == InkKeeper.StrokeHalo && !IsRimmed( ink, color, halo );
    }

    private static InkKeeper Keeper( Shape? target, ToolSettings tools )
    {
        if ( target is not null )
        {
            return InkReadability.Of( target );
        }

        return InkReadability.Of( tools.CurrentTool, tools.Text );
    }

    /// <summary>Whether the stroke halo rims this ink on this board: always while on, and while auto where its rule finds the ink faint.</summary>
    private static bool IsRimmed( Rgba ink, Rgba board, StrokeHalo halo ) => halo switch
    {
        StrokeHalo.On => true,
        StrokeHalo.Auto => InkColors.Faint( ink, board ),
        _ => false
    };
}
