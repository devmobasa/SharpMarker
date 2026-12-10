using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Operations;

public enum ActivityState
{
    Running,
    Done,
    Failed,
    Cancelled
}

/// <summary>One runtime-only job. Times come from the owner's injected clock; progress changes only for its original identity.</summary>
public readonly record struct ActivityEntry( OperationId Id, OperationSlot? Kind, string Name, DateTimeOffset Started, long StartTick )
{
    public ActivityState State { get; init; }

    public DateTimeOffset? Ended { get; init; }

    public long? EndTick { get; init; }

    public int Done { get; init; }

    public int Total { get; init; }

    public string? Reason { get; init; }

    public WorkerNotice? Feedback { get; init; }

    public bool Unread { get; init; }

    internal NoticeAction? First { get; init; }

    internal NoticeAction? Second { get; init; }

    internal string? RetryCommand { get; init; }
}

/// <summary>The last twenty jobs, newest first. Add, progress, retirement and seen changes allocate nothing.</summary>
public sealed class ActivityHistory( InteractionClock clock )
{
    public const int Capacity = 20;

    private readonly ActivityEntry[] _entries = new ActivityEntry[Capacity];

    private int _head;

    public int Count { get; private set; }

    public long Version { get; private set; }

    internal bool Open { get; private set; }

    public ActivityEntry this[int index] => _entries[Offset( index )];

    public int RunningCount => CountWhere( ActivityState.Running, unread: false );

    public int UnreadCount => CountWhere( ActivityState.Running, unread: true );

    private int CountWhere( ActivityState state, bool unread )
    {
        var count = 0;
        for ( var index = 0; index < Count; index++ )
        {
            var entry = this[index];
            if ( unread ? entry.Unread : entry.State == state )
            {
                count++;
            }
        }

        return count;
    }

    private int Offset( int index ) => (_head - index + Capacity) % Capacity;

    internal void Start( OperationId id, OperationSlot? kind, string name, string? retryCommand )
    {
        MakeRoom( );
        _head = (_head + 1) % Capacity;
        _entries[_head] = new( id, kind, name, clock.UtcNow, clock.Timestamp ) { RetryCommand = retryCommand };
        Count = Math.Min( Capacity, Count + 1 );
        Version++;
    }

    /// <summary>Running jobs stay findable while newer short jobs finish; the oldest finished row gives up its place first.</summary>
    private void MakeRoom( )
    {
        if ( Count < Capacity )
        {
            return;
        }

        for ( var index = Count - 1; index >= 0; index-- )
        {
            if ( this[index].State == ActivityState.Running )
            {
                continue;
            }

            for ( var older = index; older < Count - 1; older++ )
            {
                _entries[Offset( older )] = _entries[Offset( older + 1 )];
            }

            return;
        }
    }

    public ActivityEntry? Entry( OperationId id ) => Find( id ) is { } index ? _entries[index] : null;

    internal void Describe( OperationId id, string? name, string? retry = null )
    {
        if ( Find( id ) is { } index )
        {
            _entries[index] = _entries[index] with { Name = name ?? _entries[index].Name, RetryCommand = retry ?? _entries[index].RetryCommand };
            Version++;
        }
    }

    internal void Progress( OperationId id, int done, int total )
    {
        if ( Find( id ) is { } index && _entries[index].State == ActivityState.Running )
        {
            _entries[index] = _entries[index] with { Done = Math.Clamp( done, 0, Math.Max( 0, total ) ), Total = Math.Max( 0, total ) };
            Version++;
        }
    }

    /// <summary>
    /// The only writer of a row's state, which takes only the changes <see cref="ActivityRow.After"/> allows. A row that ends keeps the
    /// first time it ended and the latest reason given; one that runs again to wait for publication forgets both.
    /// </summary>
    internal void Change( OperationId id, ActivityChange change, string? reason = null, WorkerNotice? feedback = null )
    {
        if ( Find( id ) is not { } index || _entries[index].State.After( change ) is not { } state )
        {
            return;
        }

        var entry = _entries[index];
        if ( state == ActivityState.Running )
        {
            _entries[index] = entry with { State = state, Ended = null, EndTick = null, Reason = null, Feedback = null, Unread = false };
        }
        else
        {
            _entries[index] = entry with
            {
                State = state,
                Reason = reason ?? entry.Reason,
                Feedback = reason is null ? entry.Feedback : feedback,
                Ended = entry.Ended ?? clock.UtcNow,
                EndTick = entry.EndTick ?? clock.Timestamp,
                Unread = entry.Unread || !Open
            };
        }

        Version++;
    }

    internal void Actions( OperationId id, NoticeAction first, NoticeAction? second )
    {
        if ( Find( id ) is { } index )
        {
            _entries[index] = _entries[index] with { First = first, Second = second };
            Version++;
        }
    }

    internal void SetOpen( bool open )
    {
        Open = open;
        if ( open )
        {
            for ( var index = 0; index < Count; index++ )
            {
                var offset = Offset( index );
                _entries[offset] = _entries[offset] with { Unread = false };
            }

            Version++;
        }
    }

    private int? Find( OperationId id )
    {
        for ( var index = 0; index < Count; index++ )
        {
            var offset = Offset( index );
            if ( _entries[offset].Id == id )
            {
                return offset;
            }
        }

        return null;
    }
}
