using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

public sealed partial record Viewport
{
    /// <summary>
    /// Publishes zoom, pan and board place together. The previous centroid identifies the scene point to keep under the fingers;
    /// boards take any anchor remainder that a bounded zoom pan could not absorb. A zoom lock suppresses desktop travel only.
    /// </summary>
    public Viewport TransformTouch( Point2 previousCentroid, Point2 centroid, float zoom, bool board )
    {
        var nextZoom = Math.Clamp( zoom, 1, MaxZoom );
        var point = ToScene( previousCentroid );
        var anchor = board || Locked ? previousCentroid : centroid;
        var proposed = new Vector2( anchor.X - nextZoom * (point.X - TopLeft.X), anchor.Y - nextZoom * (point.Y - TopLeft.Y) );
        var pan = ClampTouchPan( proposed, nextZoom );
        var offset = Offset;
        if ( board )
        {
            offset = TouchBoardOffset( point, centroid, pan, nextZoom );
        }

        return this with { Zoom = nextZoom, Pan = pan, Offset = offset };
    }

    private Vector2 ClampTouchPan( Vector2 pan, float zoom ) =>
        new( Math.Clamp( pan.X, -(zoom - 1) * Size.Width, 0 ), Math.Clamp( pan.Y, -(zoom - 1) * Size.Height, 0 ) );

    private Vector2 TouchBoardOffset( Point2 point, Point2 centroid, Vector2 pan, float zoom ) => new(
        Math.Clamp( (point.X * zoom + pan.X - centroid.X) / zoom - SurfaceOffset.X, -MaxOffset, MaxOffset ),
        Math.Clamp( (point.Y * zoom + pan.Y - centroid.Y) / zoom - SurfaceOffset.Y, -MaxOffset, MaxOffset ) );
}
