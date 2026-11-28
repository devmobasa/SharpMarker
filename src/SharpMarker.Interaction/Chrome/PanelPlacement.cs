using SharpMarker.Domain;

namespace SharpMarker.Interaction.Chrome;

internal static class PanelPlacement
{
    /// <summary>Keep every drawn animation position clear, even when other chrome changes position during a slide.</summary>
    internal static Vector2? Clear( Rect2 bounds, Vector2 shift, IReadOnlyList<Rect2> obstacles, Size2 output, bool tuck )
    {
        if ( DodgeGeometry.Clear( bounds.Translate( shift ), obstacles ) )
        {
            return shift;
        }

        var xs = Edges( bounds.Left, bounds.Right, output.Width, shift.X, obstacles, true,
            tuck );

        var ys = Edges( bounds.Top, bounds.Bottom, output.Height, shift.Y, obstacles, false,
            tuck );

        Vector2? best = null;
        var distance = float.PositiveInfinity;
        foreach ( var x in xs )
        {
            foreach ( var y in ys )
            {
                var candidate = new Vector2( x, y );
                var delta = new Vector2( x - shift.X, y - shift.Y );
                if ( delta.Length < distance && DodgeGeometry.Clear( bounds.Translate( candidate ), obstacles ) )
                {
                    best = candidate;
                    distance = delta.Length;
                }
            }
        }

        return best;
    }

    private static List<float> Edges( float start, float end, float extent, float proposed, IReadOnlyList<Rect2> obstacles, bool horizontal, bool tuck )
    {
        var minimum = tuck ? -end : 8 - start;
        var maximum = tuck ? extent - start : extent - 8 - end;
        var values = new List<float>
        {
            Math.Clamp( proposed, minimum, maximum ),
            minimum,
            maximum,
            Math.Clamp( 0, minimum, maximum )
        };

        foreach ( var obstacle in obstacles )
        {
            values.Add( Math.Clamp( (horizontal ? obstacle.Left : obstacle.Top) - end, minimum, maximum ) );
            values.Add( Math.Clamp( (horizontal ? obstacle.Right : obstacle.Bottom) - start, minimum, maximum ) );
        }

        return values;
    }

    /// <summary>A floating panel's own slide must not cross the toolbar's current drawn area.</summary>
    internal static Vector2 ClearToolbar( Rect2 bounds, Vector2 shift, Rect2? toolbar )
    {
        if ( toolbar is not { } island ||
             bounds
                 .Translate( shift )
                 .Intersect( island ) is null )
        {
            return shift;
        }

        return new( shift.X,
            bounds.Center.Y >= island.Center.Y ? MathF.Max( shift.Y, island.Bottom + 8 - bounds.Top ) : MathF.Min( shift.Y, island.Top - 8 - bounds.Bottom ) );
    }

    internal static Rect2 FreeArea( Size2 size, Rect2? toolbar, Rect2? status = null )
    {
        var bottom = MathF.Max( 0, size.Height - 32 );
        var top = 8f;
        if ( status is { } pill )
        {
            if ( pill.Center.Y < size.Height / 2 )
            {
                top = MathF.Min( bottom, pill.Bottom + 8 );
            }
            else
            {
                bottom = MathF.Min( bottom, pill.Top );
            }
        }

        if ( toolbar is not { Width: > 0, Height: > 0 } island )
        {
            return new( 8, top, MathF.Max( 8, size.Width - 8 ), MathF.Max( top, bottom - 8 ) );
        }

        var below = Math.Clamp( island.Bottom + 8, top, bottom );
        var above = Math.Clamp( island.Top - 8, top, bottom );

        return bottom - below >= above - top
            ? new( 8, below, MathF.Max( 8, size.Width - 8 ), MathF.Max( below, bottom - 8 ) )
            : new( 8, top, MathF.Max( 8, size.Width - 8 ), MathF.Max( top, above ) );
    }
}
