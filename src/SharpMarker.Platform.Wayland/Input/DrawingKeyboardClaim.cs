using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>The seat's confirmed drawing keyboard and a deliberate yield to an external application.</summary>
internal sealed class DrawingKeyboardClaim
{
    internal bool Focused { get; set; }

    internal bool Yielded { get; private set; }

    internal Func<bool> ReclaimAllowed { get; set; } = static ( ) => true;

    internal void Yield( ) => Yielded = true;

    internal OverlayKeyboard Mode( bool passthrough, bool drawing, bool holdUnderPointer, bool pointed )
    {
        if ( Yielded || passthrough && !drawing )
        {
            return OverlayKeyboard.None;
        }

        if ( holdUnderPointer )
        {
            return pointed ? OverlayKeyboard.Exclusive : OverlayKeyboard.OnDemand;
        }

        return passthrough ? OverlayKeyboard.Exclusive : OverlayKeyboard.Normal;
    }

    internal void OnInput( InputEvent input )
    {
        if ( IsOverlayPress( input ) )
        {
            Yielded = false;
        }
    }

    private static bool IsOverlayPress( InputEvent input ) => input is PointerButton { Pressed: true } or KeyEvent { Pressed: true, Repeat: false } ||
        input is TouchFrame frame && frame.Changes.Any( sample => sample.Phase == TouchPhase.Down );
}
