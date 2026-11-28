using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Rendering;

/// <summary>
/// The copy flash paints only its outline, and exactly under any clip, so each of its frames, as it appears, fades, follows the view or goes,
/// damages the bands along its edges and never the area inside them, however large what was copied is.
/// </summary>
public sealed partial class FrameComposer
{
    /// <summary>
    /// Damages the edges of a copy flash that appeared, changed or went, before and after. Answers false where either node is something else
    /// or is drawn shifted or scaled, and its whole bounds are damaged as for other chrome.
    /// </summary>
    private static bool CopyFlashDamage( DisplayNode? old, DisplayNode? node, float scale, DamageRegions damage )
    {
        if ( !IsFlashChange( old, node ) )
        {
            return false;
        }

        FlashEdges( old, scale, damage );
        FlashEdges( node, scale, damage );

        return true;
    }

    /// <summary>Whether a copy flash is before or after, and each is a plain flash or absent.</summary>
    private static bool IsFlashChange( DisplayNode? old, DisplayNode? node ) =>
        (old is not null || node is not null) && IsPlainFlashOrNone( old ) && IsPlainFlashOrNone( node );

    /// <summary>Whether a node is absent, or a copy flash drawn exactly where its corners say: in screen space, unshifted and unscaled.</summary>
    private static bool IsPlainFlashOrNone( DisplayNode? node ) =>
        node is null or { Payload: CopyFlashVisual, Space: NodeSpace.Screen, Offset: { X: 0, Y: 0 }, CoordinateScale: 1 };

    /// <summary>The band along each edge of a flash's outline, as far as its glow reaches.</summary>
    private static void FlashEdges( DisplayNode? node, float scale, DamageRegions damage )
    {
        if ( node?.Payload is not CopyFlashVisual flash )
        {
            return;
        }

        for ( var index = 0; index < 4; index++ )
        {
            var edge = Rect2.FromPoints( flash.Outline.Corner( index ), flash.Outline.Corner( (index + 1) % 4 ) );
            damage.Add( Painted( edge.Inflate( CopyFlashValues.Reach ), scale ) );
        }
    }
}
