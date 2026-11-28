using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;

namespace SharpMarker.Rendering;

/// <summary>The final existing segments and new tail are the only pixels changed by appending live ink.</summary>
internal static class InkDamage
{
    // Skia's compound winding fill changes antialias coverage outside a clipped tail. Pressure ink repaints its full bounds. Ink appends only
    // while it still passes where it ended: the freeform polygon's draft ends at the pointer, which a vertex added as it moves leaves behind.
    internal static bool CanAppend( InkVisual before, InkVisual after ) => !after.HasPressure && before.StableCoverage == after.StableCoverage &&
                                                                           before.Prototype == after.Prototype &&
                                                                           before.Count > 0 &&
                                                                           after.Count > before.Count &&
                                                                           after.PointAt( before.Count - 1 ) == before.PointAt( before.Count - 1 );

    /// <param name="halo">
    /// How far a halo under the ink reaches beyond it, if one shows: the stroke is measured widened by it on each side, so square caps and
    /// mitres reach as far as the rim does.
    /// </param>
    internal static Rect2 Bounds( InkVisual before, InkVisual after, float halo = 0 )
    {
        var style = after.Prototype.Style;
        var width = style.Width + 2 * halo;
        var first = Math.Max( 0, before.Count - (after.StableCoverage ? 3 : 1) );
        var guard = 2f;
        if ( !after.StableCoverage && before.Count > 1 )
        {
            var endpoint = after.PointAt( before.Count - 1 );
            var previous = after.PointAt( before.Count - 2 );
            var next = after.PointAt( before.Count );
            if ( (endpoint - previous).Length < style.Width )
            {
                guard = 8;
            }

            var cross = (endpoint.X - previous.X) * (next.Y - endpoint.Y) - (endpoint.Y - previous.Y) * (next.X - endpoint.X);
            if ( cross != 0 )
            {
                first = before.Count - 2;
            }
        }

        var bounds = Rect2.FromPoints( after.PointAt( first ), after.PointAt( first ) );
        for ( var index = first + 1; index < after.Count; index++ )
        {
            var point = after.PointAt( index );
            bounds = bounds.Union( Rect2.FromPoints( point, point ) );
        }

        var origin = after.Prototype.Placement.Origin;
        var cap = style.Cap == LineCap.Square ? width * .7072f : width / 2;
        var padding = after.StableCoverage ? width * 4 + 8 : (style.Join == LineJoin.Miter ? Math.Max( cap, width * 4 ) : cap) + guard;

        return bounds
            .Translate( new( origin.X, origin.Y ) )
            .Inflate( padding );
    }
}
