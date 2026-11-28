using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>The hovered target and the fixed end's attachment, outlined during drawing or endpoint dragging. Alt draws without attaching.</summary>
internal sealed class ConnectorPick( IArrowAttachment app, Scene scene )
{
    private const string Key = "connector-target";

    private const long HoveredLocal = 0;

    private const long AttachedLocal = 1;

    internal Shape? Hovered { get; private set; }

    internal Shape? Attached { get; set; }

    internal ShapeId? Target => Hovered?.Id != Attached?.Id ? Hovered?.Id : null;

    internal void Hover( Point2 point, Modifiers mods )
    {
        var tolerance = app.HitTolerance / app.Viewport.Zoom;
        Hovered = mods.HasFlag( Modifiers.Alt ) ? null : Connectors.TargetAt( scene, point, null, app.Kinds, app.ShapeContext, tolerance );
    }

    internal void Build( DisplayListBuilder builder, Viewport view )
    {
        if ( Attached is { } attached )
        {
            AddOutline( builder, view, attached, AttachedLocal );
        }

        if ( Hovered is { } hovered && hovered.Id != Attached?.Id )
        {
            AddOutline( builder, view, hovered, HoveredLocal );
        }
    }

    private void AddOutline( DisplayListBuilder builder, Viewport view, Shape shape, long local )
    {
        var bounds = view.ToScreen( app.Kinds.WorldBounds( shape, app.ShapeContext ) );
        builder.Add( new( new( NodeLayer.Overlay, Key, local ), bounds, NodeSpace.Screen, new GuideVisual( Outline: true ) ) );
    }
}
