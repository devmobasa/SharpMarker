using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

public sealed partial class InputRouter
{
    /// <summary>Semantic touch input is a lease to one canvas, never a broadcast or a fresh pointer claim.</summary>
    private Outcome RouteTouch( InputEvent input, SurfaceId owner )
    {
        var surfaces = _stack.Items;
        for ( var index = surfaces.Count - 1; index >= 0; index-- )
        {
            var surface = surfaces[index];
            if ( surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                return Outcome.Consumed;
            }

            if ( surface.Id == owner && IsCanvasOwner( surface.Id ) )
            {
                return surface.Handle( input );
            }
        }

        return Outcome.Consumed;
    }
}
