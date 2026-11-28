using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// What a text halo contrasts with when the view asks for the background, as Wayscriber's text halo does: black over a light background and
/// white over a dark one, from the text's card over the board's colour or the picture or frozen desktop pixels under the text. Over the
/// live desktop, whose pixels are unknown, or wherever the ground under the text is not opaque and known, the halo contrasts with the
/// text's own colour, as it always does in the ink view.
/// </summary>
public sealed partial class ShapePainter
{
    /// <summary>Whether a shape has a text halo, which in the background view reads the ground under the text.</summary>
    internal static bool HasTextHalo( Shape shape ) => shape is TextShape { TextStyle.Halo: true };

    /// <summary>The colour a text halo contrasts with: what lies under the glyphs in the background view, where known; else the text's colour.</summary>
    private Rgba TextHaloContrast( TextShape text, Rect2 frame, Rgba ink )
    {
        if ( !Colors.TextHaloOverBackground )
        {
            return ink;
        }

        var under = _halo.GroundUnder( text, frame );
        if ( text.TextStyle.Background is not { } card )
        {
            return under ?? ink;
        }

        return CardOver( Ink( card ), text.Style.Opacity, under ) ?? ink;
    }

    /// <summary>
    /// The text's card as it shows over what lies under it, painted as translucent as its colour's alpha and the text's opacity make it: a
    /// transparent card shows what is under it, an opaque one itself. Any card that lets something through, over nothing known, shows nothing
    /// known.
    /// </summary>
    private static Rgba? CardOver( Rgba card, float opacity, Rgba? under )
    {
        var cover = card.A / 255f * Math.Clamp( opacity, 0, 1 );
        if ( under is { } ground )
        {
            return new Rgba( HaloSampler.Over( card.R, ground.R, cover ), HaloSampler.Over( card.G, ground.G, cover ),
                HaloSampler.Over( card.B, ground.B, cover ) );
        }

        return cover >= 1 ? card : null;
    }
}
