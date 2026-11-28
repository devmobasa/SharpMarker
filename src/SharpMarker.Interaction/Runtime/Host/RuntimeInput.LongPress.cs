using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class RuntimeInput
{
    void ITouchRecognitionSink.LongPress( long timestamp, Point2 point, Modifiers mods )
    {
        // Use ordinary right-click routing, placement and selection, including the paired release.
        var press = new PointerButton( timestamp, point, MouseButton.Right, true, mods ) { Origin = PointerOrigin.Touch };

        HandleRecognized( new PointerMoved( timestamp, point, PointerButtons.None, mods ) { Origin = PointerOrigin.Touch } );
        HandleRecognized( press );
        HandleRecognized( press with { Pressed = false } );
    }

    internal void BuildLongPress( DisplayListBuilder builder )
    {
        if ( _recognizer?.LongPressRing( _owner.State.Clock.Timestamp ) is not { } ring )
        {
            return;
        }

        var extent = LongPressRing.FingertipClearanceRadiusLogicalPx + LongPressRing.BackingStrokeWidthLogicalPx / 2;
        var bounds = new Rect2( ring.Center.X - extent, ring.Center.Y - extent, ring.Center.X + extent, ring.Center.Y + extent );
        var visual = new LongPressVisual( ring.Center, ring.Progress );

        builder.Add( new( new( NodeLayer.Presentation, LocalNames.LongPressOwner, 0 ), bounds, NodeSpace.Screen, visual ) );
    }
}

file static class LocalNames
{
    internal const string LongPressOwner = "touch:long-press";
}
