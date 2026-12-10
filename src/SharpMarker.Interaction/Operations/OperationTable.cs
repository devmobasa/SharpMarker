using System.Collections.Immutable;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Operations;

public sealed record OperationAdmission( bool Accepted, OperationId Id, ImmutableArray<OperationId> Canceled )
{
    /// <summary>What the user is told about a refused start; null refuses silently.</summary>
    public string? Refusal { get; init; }

    internal static OperationAdmission Refused( string? text ) => new( false, default, [] ) { Refusal = text };
}

/// <summary>
/// Owner-thread operation identities. Retired identities never authorize a completion, even after a slot is reused. Only
/// <see cref="OperationPolicy"/> admits; it decides whether a start may run. Each identity's <see cref="OperationEntryState"/> changes
/// only through <see cref="Move"/>, and one that retires leaves the table.
/// </summary>
internal sealed class OperationTable
{
    private readonly Dictionary<OperationId, Entry> _live = [];

    private ulong _next;

    internal event Action<OperationId, OperationSlot, OperationLifetimeChange>? OverlayLifetimeChanged;

    internal bool HasPending => _live.Count > 0;

    internal long? NextDeadline
    {
        get
        {
            long? earliest = null;
            foreach ( var entry in _live.Values )
            {
                if ( earliest is null || entry.Due < earliest.Value )
                {
                    earliest = entry.Due;
                }
            }

            return earliest;
        }
    }

    internal bool IsBusy( OperationSlot slot )
    {
        foreach ( var entry in _live.Values )
        {
            if ( entry.Slot == slot )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The first processing boundary ends an unbounded choice; repeats and late boundaries do nothing.</summary>
    internal void FinishChoosing( OperationId id, long deadline )
    {
        if ( _live.TryGetValue( id, out var entry ) && entry is { State: OperationEntryState.Live, Deadline: long.MaxValue } )
        {
            _live[id] = entry with { Deadline = deadline };
        }
    }

    /// <summary>The identity live in <paramref name="slot"/>, if one is; a slot that replaces holds at most one.</summary>
    internal OperationId? LiveIn( OperationSlot slot )
    {
        foreach ( var (id, entry) in _live )
        {
            if ( entry.Slot == slot )
            {
                return id;
            }
        }

        return null;
    }

    /// <summary>
    /// Whether an operation holds any of <paramref name="hold"/> at <paramref name="now"/>. One a hide kept to finish hidden holds nothing once
    /// its own deadline has passed: nothing expires it while it owns its outcome, and a hung one must not keep the overlay from showing again.
    /// </summary>
    internal bool Holds( OperationHold hold, long now ) => Holding( hold, now ) is not null;

    internal (OperationId Id, OperationSlot Slot)? Holding( OperationHold hold, long now )
    {
        foreach ( var (id, entry) in _live )
        {
            if ( entry.IsHolding( hold, now ) )
            {
                return (id, entry.Slot);
            }
        }

        return null;
    }

    internal OperationAdmission Admit( OperationSlot slot, BusyPolicy busy, long deadline )
    {
        var existing = _live
            .Where( entry => entry.Value.Slot == slot )
            .Select( entry => entry.Key )
            .ToArray( );

        if ( existing.Length > 0 && busy == BusyPolicy.Refuse )
        {
            return OperationAdmission.Refused( null );
        }

        foreach ( var id in existing )
        {
            Move( id, OperationEntryEvent.Cancel );
        }

        var next = NextIdentity( );
        _live.Add( next, new( slot, deadline ) );
        ReportLifetime( next, slot, OperationLifetimeChange.Started );

        return new( true, next, [.. existing] );
    }

    internal OperationId NextIdentity( ) => new( checked(++_next) );

    /// <summary>Retires an identity; false when it was unknown or its cancel was requested, so its result is rejected.</summary>
    internal bool Complete( OperationId id, out OperationSlot? slot )
    {
        if ( !_live.TryGetValue( id, out var entry ) )
        {
            slot = null;

            return false;
        }

        slot = entry.Slot;
        Move( id, OperationEntryEvent.Complete );

        return !entry.State.IsCancelRequested( );
    }

    internal ImmutableArray<OperationId> Cancel( OperationSlot slot )
    {
        var ids = _live
            .Where( pair => pair.Value.Slot == slot )
            .Select( pair => pair.Key )
            .ToArray( );

        foreach ( var id in ids )
        {
            Move( id, OperationEntryEvent.Cancel );
        }

        return [.. ids];
    }

    /// <summary>Ends the operations whose deadline has come; every tick asks, and with none due it allocates nothing.</summary>
    internal ImmutableArray<OperationId> Expire( long now )
    {
        return HasExpired( now ) ? RemoveExpired( now ) : [];
    }

    private ImmutableArray<OperationId> RemoveExpired( long now )
    {
        var ids = _live
            .Where( pair => pair.Value.Due <= now )
            .Select( pair => pair.Key )
            .ToArray( );

        foreach ( var id in ids )
        {
            Move( id, OperationEntryEvent.Expire );
        }

        return [.. ids];
    }

    private bool HasExpired( long now )
    {
        foreach ( var (_, entry) in _live )
        {
            if ( entry.Due <= now )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A hide: every operation but <paramref name="preserve"/> is cancelled, except, with <paramref name="background"/>, those whose row
    /// lets them finish hidden and whose cancel was not requested. Each one kept owns its durable outcome until its worker acknowledges it.
    /// </summary>
    internal ImmutableArray<OperationId> CancelAll( OperationSlot? preserve, bool background )
    {
        var canceled = _live
            .Where( pair => pair.Value.Slot != preserve && !(background && CanFinishHidden( pair.Value )) )
            .Select( pair => pair.Key )
            .ToImmutableArray( );

        foreach ( var id in canceled )
        {
            Move( id, OperationEntryEvent.Cancel );
        }

        foreach ( var id in _live.Keys.ToArray( ) )
        {
            Move( id, OperationEntryEvent.Hide );
        }

        return canceled;
    }

    private static bool CanFinishHidden( Entry entry ) => !entry.State.IsCancelRequested( ) && OperationSpecs.For( entry.Slot )
        .FinishesHidden;

    internal bool TrySlot( OperationId id, out OperationSlot slot )
    {
        var found = _live.TryGetValue( id, out var entry );
        slot = entry?.Slot ?? default;

        return found;
    }

    /// <summary>The policy permits waiting for a person; late boundaries of retired operations do nothing.</summary>
    internal void RemoveDeadline( OperationId id )
    {
        if ( _live.TryGetValue( id, out var entry ) && !entry.State.IsCancelRequested( ) )
        {
            _live[id] = entry with { Deadline = long.MaxValue };
        }
    }

    internal ImmutableArray<OperationId> CancelRequests( OperationSlot slot ) =>
    [
        .. _live
            .Where( pair => pair.Value.Slot == slot && pair.Value.State.IsCancelRequested( ) )
            .Select( pair => pair.Key )
    ];

    internal void RequestCancel( OperationSlot slot )
    {
        foreach ( var id in _live
                     .Where( pair => pair.Value.Slot == slot )
                     .Select( pair => pair.Key )
                     .ToArray( ) )
        {
            Move( id, OperationEntryEvent.RequestCancel );
        }
    }

    /// <summary>The only writer of an identity's state: a retired identity leaves the table.</summary>
    private void Move( OperationId id, OperationEntryEvent change )
    {
        var entry = _live[id];
        var next = entry.State.After( change );
        if ( next == OperationEntryState.Retired )
        {
            _live.Remove( id );
            ReportLifetime( id, entry.Slot, OperationLifetimeChange.Ended );
        }
        else if ( next != entry.State )
        {
            _live[id] = entry with { State = next };
        }
    }

    private void ReportLifetime( OperationId id, OperationSlot slot, OperationLifetimeChange change )
    {
        if ( (OperationSpecs.For( slot ).Holds & OperationHold.Overlay) != 0 )
        {
            OverlayLifetimeChanged?.Invoke( id, slot, change );
        }
    }

    /// <summary>
    /// An identity's slot, its deadline from admission and where it stands. A hidden one owns its outcome until its worker answers, so it
    /// is never due; one that finishes hidden still holds nothing once its own deadline has passed.
    /// </summary>
    private sealed record Entry( OperationSlot Slot, long Deadline, OperationEntryState State = OperationEntryState.Live )
    {
        internal long Due => State.IsHidden( ) ? long.MaxValue : Deadline;

        /// <summary>
        /// Whether it holds any of <paramref name="hold"/> at <paramref name="now"/>: its slot holds it, unless a hide kept it to finish
        /// hidden and its own deadline has passed.
        /// </summary>
        internal bool IsHolding( OperationHold hold, long now ) => (OperationSpecs.For( Slot ).Holds & hold) != 0 && !IsOverdueFinishingHidden( now );

        private bool IsOverdueFinishingHidden( long now ) => State.IsHidden( ) && OperationSpecs.For( Slot ).FinishesHidden && Deadline <= now;
    }
}
