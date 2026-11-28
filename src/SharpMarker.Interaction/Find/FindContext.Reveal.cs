using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Find;

internal sealed partial class FindContext
{
    private Rect2 FreeArea
    {
        get
        {
            var free = Panels.FloatingFreeArea;

            return new( free.Left, MathF.Min( free.Bottom, free.Top + FindNames.BarHeight + FindNames.Margin ), free.Right, free.Bottom );
        }
    }

    private void Reveal( Rect2 bounds )
    {
        var free = FreeArea;
        var shown = Viewport.ToScreen( bounds );
        if ( free.IsEmpty || Contains( free, shown ) )
        {
            return;
        }

        var delta = new Vector2( RevealDistance( shown.Left, shown.Width, free.Left, free.Width ),
            RevealDistance( shown.Top, shown.Height, free.Top, free.Height ) );
        Glide( delta );
    }

    private static float RevealDistance( float start, float size, float freeStart, float freeSize )
    {
        if ( size > freeSize )
        {
            return freeStart - start;
        }

        return freeStart + freeSize / 2 - start - size / 2;
    }

    private static bool Contains( Rect2 outer, Rect2 inner )
    {
        return inner.Left >= outer.Left && inner.Right <= outer.Right && inner.Top >= outer.Top && inner.Bottom <= outer.Bottom;
    }
}
