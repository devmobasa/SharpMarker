using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class CanvasCommands
{
    private Outcome RotateSelection( string name )
    {
        var selected = State
            .Index.ExpandGroups( State.Selection )
            .ToHashSet( );

        var shapes = State
            .Scene.Shapes.Where( shape => selected.Contains( shape.Id ) )
            .ToArray( );

        var pivot = SelectionFrame.For( shapes, State.Kinds, State.ShapeContext )!.Center;
        var radians = name == CommandNames.RotateSelectionClockwise ? MathF.PI / 2 : -MathF.PI / 2;
        var edit = SceneEdits.Transform( State.Scene, selected, shape => name == CommandNames.ResetSelectionRotation
            ? shape with { Placement = shape.Placement with { Rotation = 0 } }
            : ShapeTransforms.RotateAbout( shape, State
                .Kinds.For( shape )
                .LocalBounds( shape, State.ShapeContext ), pivot, radians, State
                .Kinds.For( shape )
                .Capabilities.HasFlag( ShapeCapabilities.Rotate ) ) );

        return _owner.Publisher.Apply( edit, "Rotate" );
    }
}
