using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>The requesting monitor's anchor and view survive an asynchronous clipboard read.</summary>
internal sealed record PastePlacement( Point2 Anchor, Viewport View )
{
    private const float RepeatOffsetPixels = 12;

    private const float EdgeMarginPixels = 16;

    internal Rect2 Visible => Rect2.FromPoints( View.ToScene( new( 0, 0 ) ), View.ToScene( new( View.Size.Width, View.Size.Height ) ) );

    /// <summary>The middle of <paramref name="view"/>, where objects go that were asked for from no place.</summary>
    internal static PastePlacement Middle( Viewport view ) => new( new Point2( view.Size.Width / 2, view.Size.Height / 2 ), view );

    internal static PastePlacement Capture( AppState state, HeldInput held, SurfaceId canvas )
    {
        var screen = new Rect2( 0, 0, state.Viewport.Size.Width, state.Viewport.Size.Height );
        var overCanvas = !held.PointerAway && screen.Contains( held.Pointer ) &&
                         !state.Surfaces.Items.Any( surface =>
                             surface.Id != canvas && !surface.Traits.HasFlag( SurfaceTraits.HitTransparent ) &&
                             surface.Contains( SurfaceCoordinates.Local( surface, held.Pointer ) ) );

        return new( overCanvas ? held.Pointer : screen.Center, state.Viewport );
    }

    internal Vector2 Offset( Rect2 bounds, int repetition, ObjectPlacement placement )
    {
        if ( placement == ObjectPlacement.Exact )
        {
            return default;
        }

        var offset = View.ToScene( Anchor ) - bounds.Center;
        offset += new Vector2( repetition * RepeatOffsetPixels / View.Zoom, repetition * RepeatOffsetPixels / View.Zoom );
        var view = Visible;
        var placed = bounds.Translate( offset );
        var margin = EdgeMarginPixels / View.Zoom;
        offset += new Vector2( Math.Clamp( 0, view.Left + margin - placed.Right, view.Right - margin - placed.Left ),
            Math.Clamp( 0, view.Top + margin - placed.Bottom, view.Bottom - margin - placed.Top ) );

        if ( placement == ObjectPlacement.Contained )
        {
            placed = bounds.Translate( offset );
            offset += new Vector2( bounds.Width <= view.Width ? Math.Clamp( 0, view.Left - placed.Left, view.Right - placed.Right ) : 0,
                bounds.Height <= view.Height ? Math.Clamp( 0, view.Top - placed.Top, view.Bottom - placed.Bottom ) : 0 );
        }

        return offset;
    }

    internal Point2 FitCorner( float width, float height )
    {
        var point = View.ToScene( Anchor );
        var view = Visible;
        var right = width <= view.Width ? view.Right - width : view.Right;
        var bottom = height <= view.Height ? view.Bottom - height : view.Bottom;
        var x = Math.Clamp( point.X, view.Left, right );
        var y = Math.Clamp( point.Y, view.Top, bottom );

        return new( x, y );
    }
}
