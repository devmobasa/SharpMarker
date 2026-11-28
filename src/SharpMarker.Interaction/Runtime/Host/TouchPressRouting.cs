using SharpMarker.Domain;
using SharpMarker.Interaction.Find;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal static class TouchPressRouting
{
    internal static TouchPressPolicy Classify( InteractionRuntime runtime, Point2 point, Modifiers mods )
    {
        var press = new PointerButton( runtime.State.Clock.Timestamp, point, MouseButton.Left, true, mods );
        if ( runtime.Passthrough.DropsInPassthrough( press ) || runtime.Router.IsGuarded( press ) )
        {
            return TouchPressPolicy.Ordinary;
        }

        if ( runtime.Router.ResolveLeftPressOwner( point, mods ) != runtime.Canvas.Id )
        {
            return TouchPressPolicy.Ordinary;
        }

        if ( HasPreDispatchChange( runtime ) )
        {
            return TouchPressPolicy.Deferred;
        }

        return runtime.Canvas.ClassifyTouchPress( point, mods );
    }

    private static bool HasPreDispatchChange( InteractionRuntime runtime ) => runtime.TemporaryEraser.HasPendingToolChange ||
        runtime.State.Surfaces.Find<FindTextSurface>( ) is { HasKeyboardFocus: true };
}
