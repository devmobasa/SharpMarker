using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    private DisplayNode? _markNumbers;

    private void BuildMarkNumbers( DisplayListBuilder builder )
    {
        var state = _owner.State;
        if ( _stage is not QuestionStage.Marking marking || !state.Config.Daemon.ShowQuestionMarkNumbers ||
             state.Viewport.Frozen is not { Verified: true } || state.Scene.Shapes.IsEmpty )
        {
            return;
        }

        var document = state.Session.Document;
        if ( _markNumbers?.Payload is not QuestionMarksVisual current || current.Shapes != state.Scene.Shapes || current.Assets != document.Assets ||
             current.View != state.Viewport || current.Region != marking.Region )
        {
            var marks = new QuestionMarksVisual( state.Scene.Shapes, document.Assets, DrawingOrder( ), state.Viewport, marking.Region );
            _markNumbers = new( new( NodeLayer.Presentation, Surface.Value, 0 ), default, NodeSpace.Screen, marks );
        }

        builder.Add( _markNumbers );
    }
}
