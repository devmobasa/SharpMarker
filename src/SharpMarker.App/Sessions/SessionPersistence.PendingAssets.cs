using System.Collections.Immutable;
using System.Runtime.InteropServices;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Foundation;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>
/// Pasted, inserted and captured images wait here until a save holds them. The owner never walks the session for them: a successful save
/// drops those the saved session no longer reaches, and whenever none has for <see cref="PruneIntervalSeconds"/>, with saving off or
/// every save failing, a worker checks a snapshot. An image installed again after the snapshot that missed it is kept.
/// </summary>
internal sealed partial class SessionPersistence
{
    private const int PruneIntervalSeconds = 30;

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private long _installs;

    private ImmutableDictionary<AssetId, long> _installedAt = ImmutableDictionary<AssetId, long>.Empty;

    private Task? _pruning;

    /// <summary>The image check still on its worker, if any. Its posted result can arrive before the worker lets go of the session.</summary>
    internal Task? Checking => _pruning;

    /// <summary>How many sessions have been adopted; a check belongs to the one it was started for.</summary>
    private long _adopted;

    /// <summary>
    /// The last check's source, roots, installs and missing ids. Weak roots neither retain old drawings nor repeat missing-image checks
    /// when only a temporary session wrapper has been collected. Ordinary pending-pixel checks retain their source-identity policy.
    /// </summary>
    private AssetCheckMemo? _checked;

    private long? _lastPrune;

    /// <summary>Keeps an installed image, in the array that holds it when the bytes fill one, since nothing writes to it once admitted.</summary>
    internal void InstallAsset( AssetId id, ReadOnlyMemory<byte> png )
    {
        // The interval before a check starts when images begin to wait.
        if ( _newAssets.IsEmpty )
        {
            _lastPrune = _time.GetTimestamp( );
        }

        _installs++;
        Apply( new SaveEvent.RetryRestarted( ) );
        _newAssets = _newAssets.SetItem( id, Whole( png ) );
        _installedAt = _installedAt.SetItem( id, _installs );
    }

    private static byte[] Whole( ReadOnlyMemory<byte> png )
    {
        if ( MemoryMarshal.TryGetArray( png, out var held ) && FillsArray( held ) )
        {
            return held.Array!;
        }

        return png.ToArray( );
    }

    private static bool FillsArray( ArraySegment<byte> segment ) => segment is { Offset: 0, Array: { } array } && segment.Count == array.Length;

    internal bool Accept( PendingAssetsChecked completion, Session current )
    {
        if ( completion.Session != _adopted )
        {
            return false;
        }

        _pruning = null;
        if ( !HasSameImageReferences( completion.Observed, current ) )
        {
            return false;
        }

        DropUnreached( completion.Unreached, completion.Installs );

        return true;
    }

    /// <summary>Drops the sent images a published save reached neither as written nor as known to be missing.</summary>
    private void DropUnsaved( SaveCompleted completion, StoredSession saved )
    {
        var unreached = completion
            .Sent.Keys.Where( id => !saved.RetainedAssets.ContainsKey( id ) && !saved.MissingAssets.Contains( id ) )
            .ToImmutableArray( );

        DropUnreached( unreached, completion.Installs );
        _lastPrune = _time.GetTimestamp( );
    }

    private void DropUnreached( ImmutableArray<AssetId> unreached, long installs )
    {
        foreach ( var id in unreached )
        {
            if ( _installedAt.TryGetValue( id, out var installed ) && installed <= installs )
            {
                _newAssets = _newAssets.Remove( id );
                _installedAt = _installedAt.Remove( id );
            }
        }
    }

    /// <summary>Forgets the pending images of the session left behind, and any check still running for it.</summary>
    private void ClearPendingAssets( )
    {
        _newAssets = ImmutableDictionary<AssetId, byte[]>.Empty;
        _installedAt = ImmutableDictionary<AssetId, long>.Empty;
        _adopted++;
        _pruning = null;
        _checked = null;
    }

    /// <summary>
    /// One worker checks retained references. Pending pixels keep their interval; missing images are checked on changed document/history
    /// roots immediately. The owner only compares keys and queues asset ids, even after Later and while the overlay is hidden.
    /// </summary>
    internal void CheckPendingAssets( Session session, ImmutableArray<AssetId> missing = default )
    {
        if ( !ShouldStartImageCheck( session, missing ) )
        {
            return;
        }

        _lastPrune = _time.GetTimestamp( );
        _checked = new( new( session ), new( session.Document ), new( session.Histories ), session.Info.Id, _installs, missing );
        _pruning = StartCheck( session, CheckTargets( missing ), new( _adopted, _installs, [], session ) );
    }

    private ImmutableArray<AssetId> CheckTargets( ImmutableArray<AssetId> missing )
    {
        if ( missing.IsDefaultOrEmpty )
        {
            return _newAssets.Keys.ToImmutableArray( );
        }

        return _newAssets.Keys
            .Concat( missing )
            .Distinct( )
            .ToImmutableArray( );
    }

    /// <summary>
    /// Runs one check on a worker. It is a method of its own because the lambda's captures are allocated where it is declared: in the method the
    /// owner calls on every step, even a settled step would allocate them.
    /// </summary>
    private Task StartCheck( Session session, ImmutableArray<AssetId> sent, PendingAssetsChecked check ) =>
        Task.Run( ( ) => _completions.Post( check with { Unreached = Unreached( session, sent ) } ) );

    /// <summary>
    /// How long until a check of pending images against <paramref name="session"/> falls due, so the owner wakes for it when nothing else
    /// would; none while no image waits, a check runs, or the last one covered this session and every image since installed.
    /// </summary>
    internal TimeSpan? PendingImagesDelay( Session session, ImmutableArray<AssetId> missing = default )
    {
        if ( !AwaitsCheck( session, missing ) )
        {
            return null;
        }

        if ( !missing.IsDefaultOrEmpty )
        {
            return TimeSpan.Zero;
        }

        if ( _lastPrune is not { } last )
        {
            return null;
        }

        var remaining = TimeSpan.FromSeconds( PruneIntervalSeconds ) - _time.GetElapsedTime( last );

        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    private bool AwaitsCheck( Session session, ImmutableArray<AssetId> missing ) =>
        (!_newAssets.IsEmpty || !missing.IsDefaultOrEmpty) && _pruning is null && !IsChecked( session, missing );

    private bool ShouldStartImageCheck( Session session, ImmutableArray<AssetId> missing ) =>
        AwaitsCheck( session, missing ) && (!missing.IsDefaultOrEmpty || PruneDue);

    private bool IsChecked( Session session, ImmutableArray<AssetId> missing )
    {
        if ( _checked is not { } memo || memo.Installs != _installs || !IsSameMissingSet( missing, memo.Missing ) )
        {
            return false;
        }

        if ( missing.IsDefaultOrEmpty )
        {
            return memo.Session.TryGetTarget( out var known ) && ReferenceEquals( known, session );
        }

        return IsSameMissingSnapshot( memo, session );
    }

    private static bool IsSameMissingSet( ImmutableArray<AssetId> missing, ImmutableArray<AssetId> previous ) =>
        missing == previous || missing.IsDefaultOrEmpty && previous.IsDefaultOrEmpty;

    private static bool IsSameMissingSnapshot( AssetCheckMemo memo, Session session ) => memo.SessionId == session.Info.Id &&
        memo.Document.TryGetTarget( out var document ) && ReferenceEquals( document, session.Document ) &&
        memo.Histories.TryGetTarget( out var histories ) && ReferenceEquals( histories, session.Histories );

    private static bool HasSameImageReferences( Session observed, Session current ) => observed.Info.Id == current.Info.Id &&
        ReferenceEquals( observed.Document, current.Document ) && ReferenceEquals( observed.Histories, current.Histories );

    private bool PruneDue => _lastPrune is not { } last || _time.GetElapsedTime( last ) >= TimeSpan.FromSeconds( PruneIntervalSeconds );

    /// <summary>
    /// The sent images <paramref name="session"/> does not reach. A check that fails drops none, and still reports, so the next one can start;
    /// a report the stopped owner no longer takes is disposed by its queue.
    /// </summary>
    private static ImmutableArray<AssetId> Unreached( Session session, ImmutableArray<AssetId> sent )
    {
        try
        {
            var reached = ImageSceneEdits.ReferencedAssets( session, Kinds );

            return [.. sent.Where( id => !reached.Contains( id ) )];
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            return [];
        }
    }

    private sealed record AssetCheckMemo( WeakReference<Session> Session, WeakReference<Document> Document,
        WeakReference<ImmutableDictionary<SceneId, SceneHistory>> Histories, Guid SessionId, long Installs, ImmutableArray<AssetId> Missing );
}
