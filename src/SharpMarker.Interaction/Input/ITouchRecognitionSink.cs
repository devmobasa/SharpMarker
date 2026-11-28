using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

/// <summary>Host supplies policy and route validity; recognition knows no feature surfaces or host state.</summary>
internal interface ITouchRecognitionSink
{
    SurfaceId Owner { get; }

    TouchPressPolicy Classify( Point2 point, Modifiers mods );

    bool OwnsPress( Point2 point, Modifiers mods );

    bool CanLongPress { get; }

    void Pointer( TouchPointerEvents events );

    void RetractPress( );

    void View( ViewGestureEvent input );

    void Tap( TouchTap input );

    void LongPress( long timestamp, Point2 point, Modifiers mods );
}
