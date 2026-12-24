using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

public sealed partial record Viewport( Size2 Size )
{
    public float Zoom { get; init; } = 1;

    /// <summary>The zoom's own pan, kept inside the magnified output; 0 at 100%.</summary>
    public Vector2 Pan { get; init; }

    /// <summary>
    /// Where a solid board has been moved to, as Wayscriber's per-page view offset: the scene point at the output's top left at 100%.
    /// Only whiteboard and blackboard scenes move; the zoom magnifies the board where it stands, and leaving the zoom keeps it there.
    /// </summary>
    public Vector2 Offset { get; init; }

    public bool Locked { get; init; }

    public FrozenBackground? Frozen { get; init; }

    /// <summary>
    /// Where this surface sits on a canvas shared by several monitors: its output's place in the desktop layout less the canvas anchor.
    /// Zero on one monitor. Scene coordinates stay the canvas's, so each monitor shows its own part of one drawing.
    /// </summary>
    public Vector2 SurfaceOffset { get; init; }

    /// <summary>
    /// The scene point at this surface's top left at 100%: where its board stands, on its own monitor's part of a shared canvas. A frozen
    /// capture of this monitor's desktop sits here, and the zoom magnifies this monitor around it.
    /// </summary>
    public Vector2 TopLeft => Offset + SurfaceOffset;

    /// <summary>Where this monitor's desktop at 100% stands in the scene: where its frozen capture is drawn and read.</summary>
    public Rect2 DesktopArea => new( TopLeft.X, TopLeft.Y, TopLeft.X + Size.Width, TopLeft.Y + Size.Height );

    /// <summary>The scene origin's position on this surface: the zoom's pan, less the surface's top left at the zoom.</summary>
    public Vector2 Origin => new( Pan.X - TopLeft.X * Zoom, Pan.Y - TopLeft.Y * Zoom );

    public Point2 ToScene( Point2 screen ) => new( (screen.X - Origin.X) / Zoom, (screen.Y - Origin.Y) / Zoom );

    /// <summary>A screen point on this monitor's own desktop at 100%, where a frozen capture of the monitor has its pixels.</summary>
    public Point2 ToDesktop( Point2 screen ) => new( (screen.X - Pan.X) / Zoom, (screen.Y - Pan.Y) / Zoom );

    public Rect2 ToDesktop( Rect2 screen ) => Rect2.FromPoints( ToDesktop( new Point2( screen.Left, screen.Top ) ),
        ToDesktop( new Point2( screen.Right, screen.Bottom ) ) );

    /// <summary>Where a place on this monitor's own desktop at 100% shows on screen.</summary>
    public Rect2 DesktopToScreen( Rect2 desktop ) => ToScreen( desktop.Translate( TopLeft ) );

    public Point2 ToScreen( Point2 scene ) => new( scene.X * Zoom + Origin.X, scene.Y * Zoom + Origin.Y );

    public Rect2 ToScreen( Rect2 scene ) => Rect2.FromPoints( ToScreen( new Point2( scene.Left, scene.Top ) ),
        ToScreen( new Point2( scene.Right, scene.Bottom ) ) );

    public const float MaxZoom = 8;

    /// <summary>How far a board moves from its start each way, where scene coordinates keep a fraction of a pixel.</summary>
    public const float MaxOffset = Session.MaxPageOffset;

    public Viewport ZoomAt( float factor, Point2 anchor )
    {
        var next = Math.Clamp( Zoom * factor, 1, MaxZoom );
        if ( next == 1 )
        {
            // Whether the freeze outlives the zoom is the caller's to decide: a blur may still need it.
            return Reset( ) with { Frozen = Frozen };
        }

        var point = ToScene( anchor );

        return (this with { Zoom = next }).WithPan( new( anchor.X - (point.X - TopLeft.X) * next, anchor.Y - (point.Y - TopLeft.Y) * next ) );
    }

    public Viewport PanBy( Vector2 delta ) => Locked || Zoom <= 1 ? this : WithPan( Pan + delta );

    /// <summary>Moves the board with the pointer, by a screen distance, at any zoom.</summary>
    public Viewport MoveBoard( Vector2 delta ) => this with
    {
        Offset = new( Math.Clamp( Offset.X - delta.X / Zoom, -MaxOffset, MaxOffset ), Math.Clamp( Offset.Y - delta.Y / Zoom, -MaxOffset, MaxOffset ) )
    };

    private Viewport WithPan( Vector2 pan ) => this with
    {
        Pan = new( Math.Clamp( pan.X, -(Zoom - 1) * Size.Width, 0 ), Math.Clamp( pan.Y, -(Zoom - 1) * Size.Height, 0 ) )
    };

    /// <summary>Back to 100% with nothing frozen; a moved board stays where it is, and so does the surface on a shared canvas.</summary>
    public Viewport Reset( ) => new( Size ) { Offset = Offset, SurfaceOffset = SurfaceOffset };
}
