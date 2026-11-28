using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Bounded admitted contacts and coalesced motion. Physical quarantine remains in TouchSequence.</summary>
internal sealed class TouchFrameBuffer
{
    private readonly Contact[] _contacts = new Contact[TouchSequence.MaximumFingers];

    private readonly TouchSample[] _motions = new TouchSample[TouchSequence.MaximumFingers];

    private int _count;

    private int _motionCount;

    private bool _boundaryPending;

    internal long Sequence { get; private set; }

    internal long CoordinateEpoch { get; private set; }

    internal void CoordinatesChanged( ) => CoordinateEpoch++;

    internal bool HasContacts => _count > 0;

    internal bool Contains( int id ) => IndexOf( id ) >= 0;

    internal TouchFrame Down( int id, long surface, Vector2 place, Point2 position, long now, Modifiers mods )
    {
        if ( _count == 0 )
        {
            Sequence++;
        }

        _contacts[_count++] = new( id, surface, place, position, position, 0 );
        _boundaryPending = true;
        var sample = new TouchSample( id, surface, position, TouchPhase.Down, now, 0 );

        return Frame( now, mods, [sample], boundary: false );
    }

    internal void Motion( int id, Point2 local, long now )
    {
        var index = IndexOf( id );
        if ( index < 0 )
        {
            return;
        }

        var contact = _contacts[index];
        Move( index, local + contact.Place, now );
    }

    /// <summary>Where the finger is; the pointer keeps its own position meanwhile, for when the finger lifts.</summary>
    internal Point2 PositionOf( int id ) => _contacts[IndexOf( id )].Position;

    internal void MoveToEdge( int id, Point2 edge, long now ) => Move( IndexOf( id ), edge, now );

    private void Move( int index, Point2 position, long now )
    {
        var contact = _contacts[index];
        var excursion = MathF.Max( contact.GreatestExcursion, (position - contact.Down).Length );
        contact = contact with { Position = position, GreatestExcursion = excursion };
        _contacts[index] = contact;
        var motionIndex = MotionIndexOf( contact.Id );
        if ( motionIndex < 0 )
        {
            motionIndex = _motionCount++;
        }

        _motions[motionIndex] = new( contact.Id, contact.Surface, position, TouchPhase.Motion, now, excursion );
    }

    internal TouchFrame Up( int id, long now, Modifiers mods )
    {
        var index = IndexOf( id );
        var contact = _contacts[index];
        _contacts[index] = _contacts[--_count];
        _boundaryPending = true;
        var sample = new TouchSample( id, contact.Surface, contact.Position, TouchPhase.Up, now, contact.GreatestExcursion );

        return Frame( now, mods, [sample], boundary: false );
    }

    internal TouchFrame? Flush( long now, Modifiers mods, bool boundary )
    {
        if ( _motionCount == 0 && (!boundary || _count == 0 && !_boundaryPending) )
        {
            return null;
        }

        var changes = _motions
            .AsSpan( 0, _motionCount )
            .ToImmutableArray( );

        _motionCount = 0;
        if ( boundary )
        {
            _boundaryPending = false;
        }

        return Frame( now, mods, changes, boundary );
    }

    internal void Clear( )
    {
        _count = 0;
        _motionCount = 0;
        _boundaryPending = false;
    }

    private TouchFrame Frame( long now, Modifiers mods, ImmutableArray<TouchSample> changes, bool boundary ) =>
        new( now, Sequence, CoordinateEpoch, changes, mods, boundary );

    private int IndexOf( int id )
    {
        for ( var index = 0; index < _count; index++ )
        {
            if ( _contacts[index].Id == id )
            {
                return index;
            }
        }

        return -1;
    }

    private int MotionIndexOf( int id )
    {
        for ( var index = 0; index < _motionCount; index++ )
        {
            if ( _motions[index].ContactId == id )
            {
                return index;
            }
        }

        return -1;
    }

    private readonly record struct Contact( int Id, long Surface, Vector2 Place, Point2 Down, Point2 Position, float GreatestExcursion );
}
