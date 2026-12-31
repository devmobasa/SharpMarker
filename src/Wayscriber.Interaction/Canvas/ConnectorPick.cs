using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Canvas;

/// <summary>The hovered target and the fixed end's attachment, outlined during drawing or endpoint dragging. Alt draws without attaching.</summary>
internal sealed class ConnectorPick( IArrowAttachment app, Scene scene, int indexThreshold = ConnectorPick.DefaultIndexThreshold )
{
    private const string Key = "connector-target";

    private const long HoveredLocal = 0;

    private const long AttachedLocal = 1;

    private const int DefaultIndexThreshold = 32;

    private const float DiagonalToleranceScale = 1.4142136f;

    private const float QueryEpsilon = 0.05f;

    private readonly SpatialCandidates? _index = scene.Shapes.Length >= indexThreshold
        ? new( scene, app.Kinds, app.ShapeContext, Connectors.IsTarget, painted: true )
        : null;

    internal Shape? Hovered { get; private set; }

    internal Shape? Attached { get; set; }

    internal ShapeId? Target => Hovered?.Id != Attached?.Id ? Hovered?.Id : null;

    internal void Hover( Point2 point, Modifiers mods )
    {
        if ( mods.HasFlag( Modifiers.Alt ) )
        {
            Hovered = null;

            return;
        }

        var tolerance = app.HitTolerance / app.Viewport.Zoom;
        Hovered = _index is null
            ? Connectors.TargetAt( scene, point, null, app.Kinds, app.ShapeContext, tolerance )
            : TargetAtIndexed( point, tolerance );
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

    private Shape? TargetAtIndexed( Point2 point, float tolerance )
    {
        var reach = tolerance * DiagonalToleranceScale + QueryEpsilon;
        var candidates = _index!.Query( Rect2
            .FromPoints( point, point )
            .Inflate( reach ) );

        Shape? nearest = null;
        var nearestDistance = float.PositiveInfinity;
        var nearestIndex = -1;
        for ( var candidate = 0; candidate < candidates.Count; candidate++ )
        {
            var index = candidates[candidate];
            if ( nearestDistance == 0 && index < nearestIndex )
            {
                continue;
            }

            var shape = scene.Shapes[index];
            var local = app
                .Kinds.For( shape )
                .LocalBounds( shape, app.ShapeContext );

            var toWorld = shape.Placement.Transform( local );
            if ( !toWorld
                    .Transform( local.Inflate( tolerance + shape.Style.Width / 2 ) )
                    .Contains( point ) )
            {
                continue;
            }

            var distance = DistanceToBounds( local, toWorld, point );
            if ( !float.IsFinite( distance ) )
            {
                continue;
            }

            if ( distance == 0 )
            {
                if ( nearestDistance > 0 || index > nearestIndex )
                {
                    nearest = shape;
                    nearestDistance = 0;
                    nearestIndex = index;
                }

                continue;
            }

            if ( (distance < nearestDistance || distance == nearestDistance && index > nearestIndex) &&
                 app.Kinds.WorldHitTest( shape, point, tolerance, app.ShapeContext ) )
            {
                nearest = shape;
                nearestDistance = distance;
                nearestIndex = index;
            }
        }

        return nearest;
    }

    private static float DistanceToBounds( Rect2 local, Affine2 toWorld, Point2 point )
    {
        if ( !toWorld.TryInverse( out var toLocal ) )
        {
            return float.PositiveInfinity;
        }

        var position = toLocal.Transform( point );
        var nearest = new Point2( Math.Clamp( position.X, local.Left, local.Right ), Math.Clamp( position.Y, local.Top, local.Bottom ) );

        return (position - nearest).Length;
    }

    private void AddOutline( DisplayListBuilder builder, Viewport view, Shape shape, long local )
    {
        var bounds = view.ToScreen( app.Kinds.WorldBounds( shape, app.ShapeContext ) );
        builder.Add( new( new( NodeLayer.Overlay, Key, local ), bounds, NodeSpace.Screen, new GuideVisual( Outline: true ) ) );
    }
}
