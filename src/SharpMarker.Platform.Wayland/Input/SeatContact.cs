using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>What happens to the contact that owns the gesture.</summary>
internal enum ContactStep
{
    /// <summary>A mouse button press the seat lets act.</summary>
    MousePressed,

    /// <summary>A mouse button was released, or its stroke ended at the edge of a monitor that shows another page.</summary>
    MouseReleased,

    /// <summary>The pointer left the overlay with no finger or pen down, the mouse went away, or the seat moved to another surface.</summary>
    MouseLost,

    /// <summary>A finger went down where it may act.</summary>
    FingerDown,

    /// <summary>The finger lifted, or its stroke ended at the edge of a monitor that shows another page.</summary>
    FingerLifted,

    /// <summary>The compositor took the touch, or the touch device or the surface went away.</summary>
    FingerCanceled,

    /// <summary>A pen's tip touched where it may act.</summary>
    PenDown,

    /// <summary>The pen's tip lifted, its stroke ended at another page's edge, or the pen left without lifting it.</summary>
    PenEnded
}

/// <summary>A change to the contact, with the button, place, finger or pen its step names; a value, so a change allocates only a new contact.</summary>
/// <param name="Button">The mouse button pressed or released.</param>
/// <param name="Place">Where the surface a press or finger began on sits relative to the toolbar's; for a mouse, null without several monitors.</param>
internal readonly record struct ContactChange( ContactStep Step, PointerButtons Button = PointerButtons.None, Vector2? Place = null, int Finger = 0,
    SeatInput.TabletTool? Pen = null );

/// <summary>
/// Which device owns the gesture: nobody, the mouse with the buttons it holds, one finger, or one pen's tip. The first contact owns the
/// gesture until its release or cancellation, and the others go nowhere meanwhile; side buttons are shortcuts and take no part. Only
/// <see cref="After"/> makes a contact, and the seat holds the one it led to. A change a contact does not take leaves it as it is: the
/// seat refuses another device's contact before it raises one, and a stray release or cancellation from the compositor, for a button,
/// finger or pen that does not own the gesture, must not end the one that does or hide the overlay.
/// </summary>
internal abstract record SeatContact
{
    private SeatContact( )
    {
    }

    /// <summary>The mouse buttons the gesture holds; none unless the mouse owns it.</summary>
    internal virtual PointerButtons Held => PointerButtons.None;

    /// <summary>The contact <paramref name="change"/> leads to.</summary>
    internal abstract SeatContact After( ContactChange change );

    /// <summary>No device owns the gesture.</summary>
    internal sealed record Nobody : SeatContact
    {
        internal static Nobody Now { get; } = new( );

        internal override SeatContact After( ContactChange change ) => change.Step switch
        {
            ContactStep.MousePressed => new Mouse( change.Button, change.Place ),
            ContactStep.FingerDown => new Finger( change.Finger, change.Place ?? default ),
            ContactStep.PenDown => new Pen( change.Pen! ),
            _ => this
        };
    }

    /// <summary>
    /// The mouse holds <paramref name="Buttons"/>; its first press fixed <paramref name="PressPlace"/>, where its surface sits for the rest of
    /// the stroke, so a layout change cannot place one stroke by two transforms.
    /// </summary>
    internal sealed record Mouse( PointerButtons Buttons, Vector2? PressPlace ) : SeatContact
    {
        internal override PointerButtons Held => Buttons;

        internal override SeatContact After( ContactChange change ) => change.Step switch
        {
            ContactStep.MousePressed => this with { Buttons = Buttons | change.Button },
            ContactStep.MouseReleased => Released( change.Button ),
            ContactStep.MouseLost => Nobody.Now,
            _ => this
        };

        /// <summary>The button goes up; the gesture ends with the last one.</summary>
        private SeatContact Released( PointerButtons button )
        {
            var held = Buttons & ~button;
            if ( held == PointerButtons.None )
            {
                return Nobody.Now;
            }

            return held == Buttons ? this : this with { Buttons = held };
        }
    }

    /// <summary>The finger <paramref name="Id"/> acts as the left button, from the surface at <paramref name="Place"/> relative to the toolbar's.</summary>
    internal sealed record Finger( int Id, Vector2 Place ) : SeatContact
    {
        internal override SeatContact After( ContactChange change ) => change.Step switch
        {
            ContactStep.FingerLifted when change.Finger == Id => Nobody.Now,
            ContactStep.FingerCanceled => Nobody.Now,
            _ => this
        };
    }

    /// <summary>The tip of <paramref name="Tool"/> draws.</summary>
    internal sealed record Pen( SeatInput.TabletTool Tool ) : SeatContact
    {
        internal override SeatContact After( ContactChange change ) => change.Step == ContactStep.PenEnded && change.Pen == Tool ? Nobody.Now : this;
    }
}
