using System.Collections.Immutable;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Operations;

/// <summary>An observation of an overlay-holding operation's lifetime, not additional operation state.</summary>
public enum OperationLifetimeChange
{
    Started,
    Ended
}

/// <summary>
/// The owner-thread admission authority. Every start asks <see cref="Admit"/> and every busy question asks this policy; it reads
/// the rules from <see cref="OperationSpecs"/> and the live identities from its table.
/// </summary>
public sealed class OperationPolicy( InteractionClock clock )
{
    private readonly OperationTable _table = new( );

    /// <summary>Owner-thread observations of admissions and retirements, including hide, cancel, replace and expiry.</summary>
    public event Action<OperationId, OperationSlot, OperationLifetimeChange> OverlayLifetimeChanged
    {
        add => _table.OverlayLifetimeChanged += value;
        remove => _table.OverlayLifetimeChanged -= value;
    }

    public ActivityHistory History { get; } = new( clock );

    /// <summary>A synchronous Result has a history identity but no worker, hold or deadline.</summary>
    internal OperationId RememberResult( string message )
    {
        var id = _table.NextIdentity( );
        History.Start( id, null, message, null );
        History.Change( id, ActivityChange.Done );

        return id;
    }

    public long? NextDeadline => _table.NextDeadline;

    internal bool HasPending => _table.HasPending;

    public bool IsBusy( OperationSlot slot ) => _table.IsBusy( slot );

    /// <summary>The operation live in <paramref name="slot"/>, if one is; a slot that replaces holds at most one.</summary>
    public OperationId? LiveIn( OperationSlot slot ) => _table.LiveIn( slot );

    /// <summary>Whether a running operation holds any of <paramref name="hold"/>; one a hide kept holds nothing past its deadline.</summary>
    public bool IsHeld( OperationHold hold ) => _table.Holds( hold, clock.Timestamp );

    /// <summary>The first operation currently holding any requested resource; uses exactly the same rule as <see cref="IsHeld"/>.</summary>
    public (OperationId Id, OperationSlot Slot)? Holding( OperationHold hold ) => _table.Holding( hold, clock.Timestamp );

    /// <summary>Whether a running operation holds something <paramref name="slot"/> needs, so it cannot start.</summary>
    public bool IsBlocked( OperationSlot slot ) => _table.Holds( OperationSpecs.For( slot )
        .Needs, clock.Timestamp );

    /// <summary>
    /// Admits a start, or refuses it when the slot already runs and refuses, or when a running operation holds what it needs.
    /// A slot that replaces cancels its running operation, whose late result is then rejected.
    /// </summary>
    /// <param name="choosing">The request waits for the user's choice of a file, region or session.</param>
    public OperationAdmission Admit( OperationSlot slot, OperationText text, bool choosing = false, string? retryCommand = null )
    {
        var spec = OperationSpecs.For( slot );
        if ( spec.Busy == BusyPolicy.Refuse && _table.IsBusy( slot ) )
        {
            return OperationAdmission.Refused( text.BusyLabels[slot] );
        }

        if ( IsBlocked( slot ) )
        {
            return OperationAdmission.Refused( text.Finish );
        }

        var deadline = spec.Deadline is { } limit && !(choosing && spec.UnboundedWhileChoosing) ? clock.After( limit ) : long.MaxValue;

        var admission = _table.Admit( slot, spec.Busy, deadline );
        End( admission.Canceled, ActivityChange.Cancelled );
        History.Start( admission.Id, slot, text.Activity.Name( slot ), retryCommand );

        return admission;
    }

    /// <summary>Whether the operation's worker unmaps the overlay: its slot's row decides, given whether the request waits for a choice.</summary>
    public bool Unmaps( OperationId id, bool choosing ) => _table.TrySlot( id, out var slot ) &&
                                                           OperationSpecs.For( slot )
                                                                   .Unmaps switch
                                                           {
                                                               OperationUnmap.Always => true,
                                                               OperationUnmap.WhileChoosing => choosing,
                                                               _ => false
                                                           };

    /// <summary>Retires an identity. False means the result is stale: canceled, expired, replaced or never admitted.</summary>
    public bool Complete( OperationId id, out OperationSlot? slot, string? failure = null )
    {
        var accepted = _table.Complete( id, out slot );
        if ( accepted )
        {
            History.Change( id, failure is null ? ActivityChange.Done : ActivityChange.Failed, failure );
        }

        return accepted;
    }

    /// <summary>
    /// Retires an identity whose worker answered, as <see cref="Complete"/> does, but leaves its activity row running for the caller, which
    /// ends it once it knows how the completion ended. False means the result is stale.
    /// </summary>
    internal bool Retire( OperationId id, out OperationSlot? slot ) => _table.Complete( id, out slot );

    public bool TrySlot( OperationId id, out OperationSlot slot ) => _table.TrySlot( id, out slot );

    /// <summary>A bounded acquisition now waits for the person's portal response, where its slot permits that wait.</summary>
    public void WaitForChoice( OperationId id )
    {
        if ( _table.TrySlot( id, out var slot ) && OperationSpecs.For( slot ).UnboundedWhileChoosing )
        {
            _table.RemoveDeadline( id );
        }
    }

    /// <summary>A chooser ended: processing gets its slot's budget, starting now, without extending an existing deadline.</summary>
    public bool TryFinishChoosing( OperationId id, out OperationSlot slot )
    {
        if ( !_table.TrySlot( id, out slot ) )
        {
            return false;
        }

        if ( OperationSpecs.For( slot ) is { UnboundedWhileChoosing: true, Deadline: { } limit } )
        {
            _table.FinishChoosing( id, clock.After( limit ) );
        }

        return true;
    }

    public ImmutableArray<OperationId> Cancel( OperationSlot slot ) => End( _table.Cancel( slot ), ActivityChange.Cancelled );

    /// <summary>Marks the slot's operations canceled while their workers stop; their results are then rejected.</summary>
    public void RequestCancel( OperationSlot slot )
    {
        _table.RequestCancel( slot );
        End( _table.CancelRequests( slot ), ActivityChange.Cancelled );
    }

    public ImmutableArray<OperationId> CancelRequests( OperationSlot slot ) => _table.CancelRequests( slot );

    /// <summary>Retires the operations whose deadline has come; their rows fail with <paramref name="reason"/>.</summary>
    public ImmutableArray<OperationId> Expire( long now, string? reason = null ) => End( _table.Expire( now ), ActivityChange.Failed, reason );

    private static readonly FixedWorkerNotice TimedOut = new( WorkerNoticeId.OperationTimeout );

    internal ImmutableArray<OperationId> ExpireWithNotice( long now, UiText text ) =>
        End( _table.Expire( now ), ActivityChange.Failed, TimedOut.Format( text ), TimedOut );

    public ImmutableArray<OperationId> CancelAll( OperationSlot? preserve = null, bool background = false ) =>
        End( _table.CancelAll( preserve, background ), ActivityChange.Cancelled );

    private ImmutableArray<OperationId> End( ImmutableArray<OperationId> ids, ActivityChange change, string? reason = null, WorkerNotice? feedback = null )
    {
        foreach ( var id in ids )
        {
            History.Change( id, change, reason, feedback );
        }

        return ids;
    }
}
