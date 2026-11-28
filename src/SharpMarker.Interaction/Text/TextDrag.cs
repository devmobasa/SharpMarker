using SharpMarker.Domain;

namespace SharpMarker.Interaction.Text;

/// <summary>
/// What the left button held in the text editor does: nothing, select text, move the box from where it started or drag the wrap handle.
/// <see cref="After"/> is its only transition. A press while another drag is held keeps whichever outranks the other, wrapping before moving
/// before selecting, and a later move restarts from its own press; a release or a cancel ends any drag. No pair throws.
/// </summary>
internal abstract record TextDrag
{
    internal static readonly TextDrag None = new NoDrag( );

    internal static readonly TextDrag Selecting = new SelectingText( );

    internal static readonly TextDrag Wrapping = new WrappingText( );

    /// <summary>Whether a press holds a drag.</summary>
    internal bool Held => this is not NoDrag;

    internal TextDrag After( TextDragEvent change ) => (this, change.Pressed) switch
    {
        (_, null ) => None,
        (WrappingText, _ ) => this,
        (MovingText, SelectingText ) => this,
        (_, { } pressed ) => pressed
    };

    private sealed record NoDrag : TextDrag;

    private sealed record SelectingText : TextDrag;

    private sealed record WrappingText : TextDrag;
}

/// <summary>Moves the text box with the pointer: the scene point the press began at and the box's origin then.</summary>
internal sealed record MovingText( Point2 Start, Point2 Origin ) : TextDrag;

/// <summary>
/// What happens to the text editor's drag: a left press on the text began <see cref="Pressed"/>, or, without one, the button was released
/// or the press canceled.
/// </summary>
internal readonly record struct TextDragEvent( TextDrag? Pressed )
{
    internal static TextDragEvent End => default;
}
