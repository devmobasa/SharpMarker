using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Input;

public enum PointerOrigin : byte
{
    Unspecified, Touch
}

[Flags]
public enum PointerButtons : ushort
{
    None = 0, Left = 1, Right = 2, Middle = 4, Back = 8, Forward = 16, Extra1 = 32, Extra2 = 64, Extra3 = 128, Extra4 = 256,
    StylusPrimary = 512, StylusSecondary = 1024
}

public enum MouseButton : byte
{
    Left, Right, Middle, Back, Forward, Extra1, Extra2, Extra3, Extra4, StylusPrimary, StylusSecondary
}

public enum ScrollAxis : byte
{
    Vertical, Horizontal
}

public enum ScrollSource : byte
{
    Unknown, Wheel, Finger, Continuous, WheelTilt
}

/// <summary>Owner-issued operation identity, which operation admission and retirement track.</summary>
public readonly record struct OperationId( ulong Value );

/// <summary>Timestamp uses the injected TimeProvider's monotonic units, never protocol milliseconds or wall time.</summary>
public abstract record InputEvent( long Timestamp );

public sealed record PointerMoved( long Timestamp, Point2 Position, PointerButtons Held, Modifiers Mods ) : InputEvent( Timestamp )
{
    public float? Pressure { get; init; }

    public PointerOrigin Origin { get; init; }
}

public sealed record PointerButton( long Timestamp, Point2 Position, MouseButton Button, bool Pressed, Modifiers Mods ) : InputEvent( Timestamp )
{
    public float? Pressure { get; init; }

    public PointerOrigin Origin { get; init; }

    /// <summary>The source of a tablet barrel shortcut; null for ordinary pointer buttons.</summary>
    public long? StylusTool { get; init; }
}

/// <summary>A physical press was rejected while touch contacts remain. Host consumes it to interrupt a tap; it is never routed or broadcast.</summary>
public sealed record PointerPressRejected( long Timestamp ) : InputEvent( Timestamp );

/// <summary>A tablet tool entered or left the overlay, including abnormal removal or seat loss.</summary>
public sealed record StylusProximity( long Timestamp, long Tool, bool Near, bool Eraser ) : InputEvent( Timestamp );

/// <summary>
/// The mouse's held side buttons can no longer be released here, as when the pointer leaves or the mouse goes away. Their holds are
/// forgotten, neither a tap nor a choice assumed; it is not a release, a pointer departure or a canceled contact.
/// </summary>
public sealed record MouseShortcutsLost( long Timestamp ) : InputEvent( Timestamp );

public sealed record PointerFrame( long Timestamp ) : InputEvent( Timestamp );

/// <summary>Steps are wheel notches: vertical steps are positive upward, away from the user, and horizontal steps positive rightward.</summary>
public sealed record Scrolled( long Timestamp, Point2 Position, ScrollAxis Axis, float Steps, ScrollSource Source, Modifiers Mods ) : InputEvent( Timestamp );

public sealed record KeyEvent( long Timestamp, KeyCode Key, string Text, bool Pressed, bool Repeat, Modifiers Mods ) : InputEvent( Timestamp )
{
    /// <summary>
    /// What the key shows as whatever modifiers are held, for display only: its character, as the keysym gives it in any script, or a dead
    /// key's accent. Null for keys with neither, and for keys the platform did not resolve.
    /// </summary>
    public string? Symbol { get; init; }

    /// <summary>Preserves a barrel shortcut's source when it is routed as a reserved key.</summary>
    public long? StylusTool { get; init; }
}

/// <summary>The host has invalidated a held keyboard chord. Retire its press as a lost hold.</summary>
public sealed record KeyHoldCanceled( long Timestamp, KeyCode Key ) : InputEvent( Timestamp );

public sealed record TextPreedit( long Timestamp, string Text, int CursorBegin, int CursorEnd, bool ReplaceSelection = true ) : InputEvent( Timestamp )
{
    public Rect2? CandidateRect { get; init; }
}

public sealed record TextCommit( long Timestamp, string Text, int DeleteBefore, int DeleteAfter, bool ReplaceSelection = true ) : InputEvent( Timestamp );

/// <summary>An input method selects a UTF-16 range in the active editor's surrounding text.</summary>
public sealed record TextSelectionChanged( long Timestamp, int Anchor, int Caret ) : InputEvent( Timestamp );

public sealed record FocusChanged( long Timestamp, bool Keyboard, bool Pointer, bool Gained ) : InputEvent( Timestamp );

public sealed record Tick( long Timestamp ) : InputEvent( Timestamp );

/// <summary>An operation's typed result, delivered on the owner thread.</summary>
public sealed record Completed( long Timestamp, OperationId Operation, OperationCompletion Result ) : InputEvent( Timestamp );

public sealed record PointerLeft( long Timestamp ) : InputEvent( Timestamp )
{
    public PointerOrigin Origin { get; init; }
}

/// <summary>
/// A press ended without its release while a pointer stays over the overlay, as when a touch is canceled with the mouse still there: the
/// press's capture ends and its stroke is abandoned, but what the pointer shows stays, as for a pointer moving onto the chrome.
/// </summary>
public sealed record PointerCanceled( long Timestamp ) : InputEvent( Timestamp )
{
    public PointerOrigin Origin { get; init; }
}

public sealed record InputNotice( long Timestamp, WorkerNotice Feedback ) : InputEvent( Timestamp );

/// <summary>Synchronizes a held presentation modifier without replaying a shortcut press.</summary>
public sealed record HeldTabChanged( long Timestamp, bool Held ) : InputEvent( Timestamp );

/// <summary>Acquisition is over; delivery continues without owning canvas input.</summary>
public sealed record AcquisitionFinished( long Timestamp, OperationId Operation ) : InputEvent( Timestamp );

/// <summary>A worker's page or sub-step count; stale identities cannot update a later job.</summary>
public sealed record OperationProgress( long Timestamp, OperationId Operation, int Done, int Total ) : InputEvent( Timestamp );
