using SharpMarker.Config;
using SharpMarker.Domain;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Widgets;

/// <summary>What happens to a widget surface's gesture.</summary>
internal enum WidgetGestureChange
{
    /// <summary>A left press on an enabled widget, or a Ctrl+Shift press on a command that asks for its shortcut.</summary>
    Pressed,

    /// <summary>A left press on a disabled widget, which nothing draws pressed.</summary>
    PressedDisabled,

    /// <summary>A left press on the grip of a toolbar that is not pinned.</summary>
    GrabbedGrip,

    /// <summary>A left press on a slider's track, with the edit it previews into, if any, and how far from the knob it took hold.</summary>
    GrabbedSlider,

    /// <summary>A slider's value is to be typed, with the edit it commits into, if any.</summary>
    BeganEntry,

    /// <summary>The pointer moved while the grip is held.</summary>
    Moved,

    /// <summary>A dragged slider took a new place along its track.</summary>
    Adjusted,

    /// <summary>The typed value changed.</summary>
    Typed,

    /// <summary>The left button was released.</summary>
    Released,

    /// <summary>The typed value was committed.</summary>
    Finished,

    /// <summary>Escape, a lost focus or a cancelled interaction: whatever the gesture held is given back.</summary>
    Canceled,

    /// <summary>A rebuild laid out no slider for the value being typed; its edit waits to be given back outside the frame build.</summary>
    SliderLost
}

/// <summary>One change of a widget surface's gesture, with what it concerns; a value, so a drag allocates nothing for it.</summary>
internal readonly record struct WidgetGestureEvent(
    WidgetGestureChange Change,
    string? Widget = null,
    bool Rebind = false,
    Point2 At = default,
    ToolbarConfig? Start = null,
    Rect2 Bounds = default,
    Slider? Slider = null,
    IPropertyEdit? Edit = null,
    float Offset = 0,
    float Raw = 0,
    string? Buffer = null )
{
    internal static readonly WidgetGestureEvent PressedDisabled = new( WidgetGestureChange.PressedDisabled );

    internal static readonly WidgetGestureEvent Released = new( WidgetGestureChange.Released );

    internal static readonly WidgetGestureEvent Finished = new( WidgetGestureChange.Finished );

    internal static readonly WidgetGestureEvent Canceled = new( WidgetGestureChange.Canceled );

    internal static readonly WidgetGestureEvent SliderLost = new( WidgetGestureChange.SliderLost );

    internal static WidgetGestureEvent Pressed( string widget, bool rebind = false ) => new( WidgetGestureChange.Pressed, widget, rebind );

    internal static WidgetGestureEvent GrabbedGrip( Point2 at, ToolbarConfig start, Rect2 bounds ) =>
        new( WidgetGestureChange.GrabbedGrip, At: at, Start: start, Bounds: bounds );

    internal static WidgetGestureEvent GrabbedSlider( Slider slider, IPropertyEdit? edit, float offset ) =>
        new( WidgetGestureChange.GrabbedSlider, Slider: slider, Edit: edit, Offset: offset );

    internal static WidgetGestureEvent BeganEntry( Slider slider, IPropertyEdit? edit ) => new( WidgetGestureChange.BeganEntry, Slider: slider, Edit: edit );

    internal static WidgetGestureEvent Moved( Point2 at ) => new( WidgetGestureChange.Moved, At: at );

    internal static WidgetGestureEvent Adjusted( float raw ) => new( WidgetGestureChange.Adjusted, Raw: raw );

    internal static WidgetGestureEvent Typed( string buffer ) => new( WidgetGestureChange.Typed, Buffer: buffer );
}

/// <summary>
/// What a widget surface's pointer or value entry is in the middle of: nothing, a press on a widget, the toolbar's grip held, a slider
/// dragged or a slider's value typed. <see cref="After"/> is its only transition. While a value is typed, presses are the entry's and a
/// release changes nothing; only typing, a commit, a cancel or a rebuild that lays out no slider for it move it. After such a rebuild the
/// entry is lost: it takes nothing and holds its edit until a cancel gives it back. While the grip or a slider is held, another press or
/// entry leaves it held, so its edit is never dropped unreleased. Otherwise a press starts what it pressed, a release or a cancel ends
/// what was held, a move goes on with the grip and an adjustment with the slider. A pair it does not name leaves it as it is, since a
/// stray release or move can reach the surface on the owner thread. The grip's place, the slider's place and the typed text change in
/// place, so a drag and typing allocate no new state; the states are classes, as their identity, not their changing values, is what
/// they are.
/// </summary>
internal abstract class WidgetGesture
{
    internal static readonly WidgetGesture Idle = new IdleGesture( );

    /// <summary>The widget drawn pressed until the release; none while idle or typing.</summary>
    internal virtual string? Pressed => null;

    /// <summary>The slider whose value is dragged or typed.</summary>
    internal virtual Slider? Slider => null;

    /// <summary>The edit a dragged or typed value previews into and commits, when the surface began one.</summary>
    internal virtual IPropertyEdit? Edit => null;

    /// <summary>Where along its track a dragged slider is, from 0 to 1, until the release.</summary>
    internal virtual float? Raw => null;

    internal WidgetGesture After( WidgetGestureEvent change ) => (this, change.Change) switch
    {
        (TypingValue typing, WidgetGestureChange.Typed ) => typing.Type( change.Buffer ?? "" ),
        (TypingValue typing, WidgetGestureChange.SliderLost ) => new LostEntry( typing.Edit ),
        (TypingValue, WidgetGestureChange.Finished or WidgetGestureChange.Canceled ) => Idle,
        (TypingValue, _ ) => this,
        (LostEntry, WidgetGestureChange.Canceled ) => Idle,
        (LostEntry, _ ) => this,
        (MovingGrip or DraggingSlider, WidgetGestureChange.Pressed or WidgetGestureChange.GrabbedGrip or WidgetGestureChange.GrabbedSlider ) => this,
        (MovingGrip or DraggingSlider, WidgetGestureChange.BeganEntry ) => this,
        (_, WidgetGestureChange.Pressed ) => new PressingWidget( change.Widget ?? "", change.Rebind ),
        (IdleGesture or PressingWidget, WidgetGestureChange.PressedDisabled ) => Idle,
        (_, WidgetGestureChange.GrabbedGrip ) when change.Start is { } start => new MovingGrip( change.At, start, change.Bounds ),
        (_, WidgetGestureChange.GrabbedSlider ) when change.Slider is { } slider => new DraggingSlider( slider, change.Edit, change.Offset ),
        (_, WidgetGestureChange.BeganEntry ) when change.Slider is { } slider => new TypingValue( slider, change.Edit ),
        (MovingGrip grip, WidgetGestureChange.Moved ) => grip.MoveTo( change.At ),
        (DraggingSlider dragging, WidgetGestureChange.Adjusted ) => dragging.AdjustTo( change.Raw ),
        (_, WidgetGestureChange.Released or WidgetGestureChange.Canceled ) => Idle,
        _ => this
    };

    private sealed class IdleGesture : WidgetGesture;
}

/// <summary>A left press on <see cref="Widget"/>, which its release activates over the same widget; <see cref="Rebind"/> asks for its shortcut.</summary>
internal sealed class PressingWidget( string widget, bool rebind ) : WidgetGesture
{
    internal string Widget { get; } = widget;

    internal bool Rebind { get; } = rebind;

    internal override string Pressed => Widget;
}

/// <summary>The toolbar's grip is held: it moves with the pointer from <see cref="Last"/>, and a cancel puts it back at its start.</summary>
internal sealed class MovingGrip( Point2 last, ToolbarConfig start, Rect2 startBounds ) : WidgetGesture
{
    internal override string Pressed => TokenNames.Grip;

    /// <summary>The pointer's place the grip last moved from.</summary>
    internal Point2 Last { get; private set; } = last;

    internal ToolbarConfig Start { get; } = start;

    internal Rect2 StartBounds { get; } = startBounds;

    internal MovingGrip MoveTo( Point2 at )
    {
        Last = at;

        return this;
    }
}

/// <summary>A slider's track is held: its value follows the pointer, kept <see cref="KnobOffset"/> from where it took hold.</summary>
internal sealed class DraggingSlider( Slider dragged, IPropertyEdit? edit, float knobOffset ) : WidgetGesture
{
    private float? _raw;

    internal Slider Dragged { get; } = dragged;

    internal float KnobOffset { get; } = knobOffset;

    internal override string Pressed => Dragged.Id;

    internal override Slider Slider => Dragged;

    internal override IPropertyEdit? Edit { get; } = edit;

    internal override float? Raw => _raw;

    internal DraggingSlider AdjustTo( float raw )
    {
        _raw = raw;

        return this;
    }
}

/// <summary>A slider's value is typed into <see cref="Buffer"/>, to be committed into its edit.</summary>
internal sealed class TypingValue( Slider typed, IPropertyEdit? edit ) : WidgetGesture
{
    internal Slider Typed { get; } = typed;

    internal override Slider Slider => Typed;

    internal override IPropertyEdit? Edit { get; } = edit;

    internal string Buffer { get; private set; } = "";

    internal TypingValue Type( string buffer )
    {
        Buffer = buffer;

        return this;
    }
}

/// <summary>
/// A typed value whose slider a rebuild no longer lays out: nothing is typed, pressed or drawn, and the entry's edit is held only until
/// the surface's next input or settle cancels it, since the rebuild may run while a frame is built.
/// </summary>
internal sealed class LostEntry( IPropertyEdit? edit ) : WidgetGesture
{
    internal override IPropertyEdit? Edit { get; } = edit;
}
