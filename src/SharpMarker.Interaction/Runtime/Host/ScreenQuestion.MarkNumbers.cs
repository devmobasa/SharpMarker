using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    private DisplayNode? _markNumbers;

    private QuestionMarksVisual? MarkNumbers( )
    {
        var state = _owner.State;
        if ( _stage is not QuestionStage.Marking marking ||
             state.Viewport.Frozen is not { Verified: true } || state.Scene.Shapes.IsEmpty )
        {
            return null;
        }

        var document = state.Session.Document;
        if ( _markNumbers?.Payload is QuestionMarksVisual current && ReferenceEquals( current.Scene, state.Scene ) &&
             current.Assets == document.Assets && current.View == state.Viewport && current.Region == marking.Region )
        {
            return current;
        }

        var marks = QuestionMarksVisual.Create( state.Scene, document.Assets, DrawingOrder( ), state.Viewport, marking.Region,
            state.Kinds, state.ShapeContext );
        _markNumbers = marks is null ? null : new( new( NodeLayer.Presentation, Surface.Value, 0 ), default, NodeSpace.Screen, marks );

        return marks;
    }

    private void BuildMarkNumbers( DisplayListBuilder builder )
    {
        if ( _owner.State.Config.Daemon.ShowQuestionMarkNumbers && MarkNumbers( ) is not null )
        {
            builder.Add( _markNumbers! );
        }
    }
}
