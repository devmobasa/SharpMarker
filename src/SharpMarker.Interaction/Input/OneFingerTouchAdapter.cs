using SharpMarker.Domain;

namespace SharpMarker.Interaction.Input;

/// <summary>At most two pointer events for one physical change, with no collection allocation.</summary>
public readonly record struct TouchPointerEvents( InputEvent? First = null, InputEvent? Second = null );

/// <summary>
/// Deterministic one-finger translation. Secondary downs and their motion and lifts do nothing; a fresh down after the owner lifts may
/// own the pointer even while an ignored finger remains down. Platform alone admits devices and restores hover after the contact ends.
/// </summary>
public sealed class OneFingerTouchAdapter
{
    private int? _finger;

    private long _sequence;

    private Point2 _position;

    private bool _motion;

    /// <summary>Translates ordered samples, then completes motion only at the compositor's actual boundary.</summary>
    public void Translate( TouchFrame frame, Action<TouchPointerEvents> receive )
    {
        foreach ( var sample in frame.Changes )
        {
            receive( Translate( sample, frame.Sequence, frame.Mods ) );
        }

        if ( frame.IsBoundary )
        {
            receive( CompleteFrame( frame.Timestamp, frame.Sequence, frame.Mods ) );
        }
    }

    public TouchPointerEvents Translate( TouchSample sample, long sequence, Modifiers mods )
    {
        if ( sample.Phase == TouchPhase.Down && _finger is null )
        {
            _finger = sample.ContactId;
            _sequence = sequence;
            _position = sample.Position;
            _motion = false;

            return new( Motion( sample.Timestamp, PointerButtons.None, mods ), Button( sample.Timestamp, true, mods ) );
        }

        if ( _finger != sample.ContactId || _sequence != sequence )
        {
            return default;
        }

        if ( sample.Phase == TouchPhase.Motion )
        {
            _position = sample.Position;
            _motion = true;

            return default;
        }

        if ( sample.Phase == TouchPhase.Up )
        {
            _finger = null;

            return Release( sample.Timestamp, mods );
        }

        return default;
    }

    public TouchPointerEvents Cancel( TouchCanceled canceled )
    {
        if ( _finger is null || _sequence != canceled.Sequence )
        {
            return default;
        }

        _finger = null;
        if ( canceled.Reason == TouchCancelReason.PageEdge )
        {
            return Release( canceled.Timestamp, canceled.Mods );
        }

        _motion = false;
        if ( canceled.PointerRemains )
        {
            return new( new PointerCanceled( canceled.Timestamp ) { Origin = PointerOrigin.Touch } );
        }

        return new( new PointerLeft( canceled.Timestamp ) { Origin = PointerOrigin.Touch } );
    }

    /// <summary>Motion transported before a transition still waits for its protocol boundary or the owning lift.</summary>
    public TouchPointerEvents CompleteFrame( long timestamp, long sequence, Modifiers mods )
    {
        if ( _finger is null || _sequence != sequence || !_motion )
        {
            return default;
        }

        _motion = false;

        return new( Motion( timestamp, PointerButtons.Left, mods ) );
    }

    private TouchPointerEvents Release( long timestamp, Modifiers mods )
    {
        var release = Button( timestamp, false, mods );
        if ( !_motion )
        {
            return new( release );
        }

        _motion = false;

        return new( Motion( timestamp, PointerButtons.Left, mods ), release );
    }

    private PointerMoved Motion( long timestamp, PointerButtons held, Modifiers mods ) =>
        new( timestamp, _position, held, mods ) { Origin = PointerOrigin.Touch };

    private PointerButton Button( long timestamp, bool pressed, Modifiers mods ) =>
        new( timestamp, _position, MouseButton.Left, pressed, mods ) { Origin = PointerOrigin.Touch };
}
