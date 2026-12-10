using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using ConfigTokens = global::SharpMarker.Config;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>One in-flight save, snapshot leases owned by the worker, and revision publication owned by the UI thread.</summary>
internal sealed partial class SessionPersistence : IDisposable
{
    private readonly TimeProvider _time;

    private readonly OwnerCompletionQueue<OwnerResult> _completions;

    private readonly SessionOperations _operations;

    private readonly SessionCatalogue? _catalogue;

    private readonly string _recoveryDirectory;

    private SessionOwnership? _ownership;

    private SessionOwnership? _pendingOwnership;

    private ImmutableDictionary<AssetId, byte[]> _newAssets = ImmutableDictionary<AssetId, byte[]>.Empty;

    internal ImmutableDictionary<AssetId, byte[]> PendingAssets => _newAssets;

    private Session? _observed;

    private StoredSession? _stored;

    private Task? _saving;

    private long _version;

    private long _savedVersion;

    private long _publishedVersion;

    /// <summary>Where the save lifecycle stands; <see cref="Apply"/> is its one writer.</summary>
    private SaveState _state = new SaveState.Clean( 0, null );

    internal SessionPersistence( string path, TimeProvider time, OwnerCompletionQueue<OwnerResult> completions, SessionCatalogue? catalogue = null,
        string? recoveryDirectory = null )
    {
        ActivePath = path;
        _time = time;
        _completions = completions;
        _operations = new( time: time, catalogue: catalogue, policy: SessionStorePolicy.Default ); // Records recent-list entries only; it writes no session.
        _catalogue = catalogue;
        _recoveryDirectory = recoveryDirectory ?? Path.GetDirectoryName( Path.GetFullPath( path ) )!;
    }

    internal DateTimeOffset? SavedAtUtc => _stored?.SavedAtUtc;

    internal string? OwnedPath => _ownership?.Path;

    internal void PrepareAdoption( string path, SessionOwnership? ownership )
    {
        CancelAdoption( );
        try
        {
            if ( path == OwnedPath )
            {
                return;
            }

            if ( ownership is null || ownership.Path != path )
            {
                throw new InvalidOperationException( "Session ownership was not delivered by the worker." );
            }

            _pendingOwnership = ownership;
            ownership = null;
        }
        finally
        {
            ownership?.Dispose( );
        }
    }

    internal void CancelAdoption( )
    {
        _pendingOwnership?.Dispose( );
        _pendingOwnership = null;
    }

    private void AdoptOwnership( string path )
    {
        if ( path == OwnedPath )
        {
            return;
        }

        if ( _pendingOwnership?.Path != path )
        {
            throw new InvalidOperationException( "Session ownership must be prepared before adoption." );
        }

        _ownership?.Dispose( );
        _ownership = _pendingOwnership;
        _pendingOwnership = null;
        ActivePath = path;
    }

    internal void Adopt( ActiveSession active, DamagedSessionCopies? damagedCopies = null )
    {
        if ( Saving )
        {
            throw new InvalidOperationException( "The previous save must complete before switching sessions." );
        }

        AdoptOwnership( active.Path );
        var retained = active.Value.Retain( );
        _stored?.Dispose( );
        _stored = retained;
        _observed = retained.Session;
        ClearPendingAssets( );
        _version = 0;
        _savedVersion = 0;
        _publishedVersion = 0;
        Apply( new SaveEvent.Adopted( ) );
        DamagedCopies = damagedCopies ?? DamagedSessionCopies.None;
    }

    internal string ActivePath { get; private set; }

    internal bool Dirty => _version != _savedVersion;

    internal bool Saving => _state is SaveState.InFlight;

    /// <summary>Whether the last save failed, with no save or switch of session since that succeeded.</summary>
    internal bool SaveFailed => _state.Failure is not null;

    private void Apply( SaveEvent change ) => _state = _state.After( change );

    /// <summary>Startup only, before the owner loop exists. Storage work runs on a worker; adoption only changes memory.</summary>
    internal LoadResult Restore( bool load = true )
    {
        var path = ActivePath;
        var ownedPath = OwnedPath;
        var policy = Policy;
        var initialized = Task
            .Run( ( ) =>
            {
                using var reservations = new SessionReservations( ownedPath );
                if ( !reservations.Reserve( path ) )
                {
                    throw new InvalidOperationException( "The session is active in another Wayscriber instance." );
                }

                using var store = new SessionStore( path, time: _time, policy: policy );
                var result = load ? store.Load( allowMissingImages: true ) : new LoadResult( null, LoadError.NotFound );
                using var guard = new FailureGuard<StoredSession>( result.Value );
                if ( result.Value is { } restored )
                {
                    _operations.RecordOpened( new( store.Path, restored ) );
                }

                var loaded = (store.Path, Result: result, Ownership: reservations.Take( store.Path ), DamagedCopies: store.InspectDamagedCopies( ));
                guard.Keep( );

                return loaded;
            } )
            .GetAwaiter( )
            .GetResult( );

        PrepareAdoption( initialized.Path, initialized.Ownership );
        AdoptOwnership( initialized.Path );
        if ( load )
        {
            _stored?.Dispose( );
            _stored = initialized.Result.Value;
        }

        _reportedStorageWarning = SessionStorageNotices.Storage( _stored );
        UpdateDamagedCopies( initialized.DamagedCopies );

        return initialized.Result;
    }

    internal void Start( Session session )
    {
        _observed = session;
        _stored ??= new( session, 0, Path.GetFileNameWithoutExtension( ActivePath ) + ConfigTokens.StorageNames.Assets, _time.GetUtcNow( ) );
    }

    internal void Observe( Session session, ImmutableArray<AssetId> missing = default )
    {
        CheckPendingAssets( session, missing );
        if ( _observed == session )
        {
            return;
        }

        Apply( new SaveEvent.Edited( _time.GetTimestamp( ) ) );
        _version++;
        _observed = session;
    }

    internal void Save( Session snapshot, bool force = false, TaskCompletionSource<WorkerNotice?>? report = null )
    {
        if ( Saving )
        {
            if ( force )
            {
                Apply( new SaveEvent.ExplicitRequested( report ) );
            }

            return;
        }

        if ( !Dirty && !force )
        {
            return;
        }

        // Forcing a clean session dirty starts its unsaved period, as a first edit does, instead of keeping the start of one that ended.
        var forced = force && !Dirty;
        if ( forced )
        {
            _version++;
        }

        var captured = _stored! with { Session = snapshot };
        var version = _version;
        var path = ActivePath;
        var ownedPath = OwnedPath;
        var newAssets = _newAssets;
        var installs = _installs;
        var policy = Policy;
        Apply( new SaveEvent.Started( _time.GetTimestamp( ), forced, report ) );
        _saving = Task.Run( ( ) =>
        {
            using var owned = captured;
            var reservations = new SessionReservations( ownedPath );
            SessionOperationResult result;
            try
            {
                if ( !reservations.Reserve( path ) )
                {
                    result = new( null, SessionOperationError.Locked );
                }
                else
                {
                    using var store = new SessionStore( path, time: _time, policy: policy );
                    result = new SessionOperations( time: _time, catalogue: _catalogue, reserveDestination: reservations.Reserve, policy: policy )
                        .SaveOrConflict( store, captured, newAssets );
                }
            }
            catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
            {
                result = new( null, SessionOperationError.SaveFailed ) { SaveError = SaveError.Io };
            }

            var copies = SessionStore.InspectDamagedCopies( result.Active?.Path ?? path );
            _completions.Post( new SaveCompleted( version, result )
            {
                Reservations = reservations,
                Sent = newAssets,
                Installs = installs,
                DamagedCopies = copies
            } );
        } );
    }

    internal Task<WorkerNotice?> SaveAndReport( Session snapshot )
    {
        var report = (_state as SaveState.InFlight)?.QueuedCompletion ?? new( TaskCreationOptions.RunContinuationsAsynchronously );
        Save( snapshot, force: true, report );

        return report.Task;
    }

    private WorkerNotice? _reportedStorageWarning;

    internal WorkerNotice? Accept( SaveCompleted completion )
    {
        var flight = _state as SaveState.InFlight;
        try
        {
            var notice = AcceptSave( completion, flight );
            flight?.Completion?.TrySetResult( completion.Result.Success ? null : SaveFailure( completion.Result ) );

            return notice;
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            var failure = new SessionSaveFailedNotice( null );
            flight?.Completion?.TrySetResult( failure );
            flight?.QueuedCompletion?.TrySetResult( failure );

            throw;
        }
    }

    private WorkerNotice? AcceptSave( SaveCompleted completion, SaveState.InFlight? flight )
    {
        _saving = null;

        // The save ends first: a step below that throws, such as an adoption with no lease, must not leave it in flight with no task,
        // which would stop every later autosave.
        var notice = EndFlight( completion );
        if ( completion.Result.Active is { } active )
        {
            if ( completion.TakeOwnership( ) is { } ownership )
            {
                PrepareAdoption( active.Path, ownership );
            }

            AdoptOwnership( active.Path );
            var retained = active.Value.Retain( );
            _stored?.Dispose( );
            _stored = retained;
            _publishedVersion = completion.Version;
        }

        UpdateDamagedCopies( completion.DamagedCopies );
        if ( !completion.Result.Success )
        {
            RunQueuedExplicit( flight );

            return notice;
        }

        _newAssets = _newAssets.RemoveRange( _stored!.RetainedAssets.Keys );
        _installedAt = _installedAt.RemoveRange( _stored.RetainedAssets.Keys );
        DropUnsaved( completion, _stored );
        RunQueuedExplicit( flight );
        var storageWarning = SessionStorageNotices.Storage( _stored );
        var newWarning = storageWarning == _reportedStorageWarning ? null : storageWarning;
        _reportedStorageWarning = storageWarning;

        return completion.Result.ConflictCopy ? new FixedWorkerNotice( WorkerNoticeId.SessionConflictSaved ) : newWarning;
    }

    /// <summary>
    /// Ends the save in flight. A failure is noted, and returned once as the notice to tell; a success marks its version saved, and the edits
    /// made during the flight stay unsaved, their period starting at the first of them, not when the saved one began.
    /// </summary>
    private WorkerNotice? EndFlight( SaveCompleted completion )
    {
        if ( !completion.Result.Success )
        {
            var failure = SaveFailure( completion.Result );
            var notice = failure == _state.Failure?.Notice ? null : failure;
            Apply( new SaveEvent.Completed( _time.GetTimestamp( ), completion.Version == _version, failure ) );

            return notice;
        }

        _savedVersion = completion.Version;
        Apply( new SaveEvent.Completed( _time.GetTimestamp( ), !Dirty, null ) );

        return null;
    }

    /// <summary>An explicit save asked for while one ran starts once it ends, with the latest session observed.</summary>
    private void RunQueuedExplicit( SaveState.InFlight? flight )
    {
        if ( flight is { ExplicitQueued: true } && _observed is { } latest )
        {
            Save( latest, force: true, flight.QueuedCompletion );
        }
    }

    internal string? Finish( Session snapshot, Action<OwnerResult> handle, TimeSpan timeout )
    {
        if ( !Dirty && !Saving )
        {
            return null;
        }

        var begun = System.Diagnostics.Stopwatch.GetTimestamp( );
        var recoveryReserve = TimeSpan.FromTicks( Math.Min( timeout.Ticks / 2, TimeSpan.FromSeconds( 10 )
            .Ticks ) );

        TimeSpan Remaining( bool reserveRecovery = false ) => TimeSpan.FromTicks( Math.Max( 0,
            (timeout - (reserveRecovery ? recoveryReserve : TimeSpan.Zero) - System.Diagnostics.Stopwatch.GetElapsedTime( begun )).Ticks ) );

        try
        {
            ShutdownWait.For( _saving, Remaining( reserveRecovery: true ) );
            _completions.Drain( handle );

            // All primary flights share one deadline, including a queued explicit save.
            ShutdownWait.For( _saving, Remaining( reserveRecovery: true ) );
            _completions.Drain( handle );
            if ( Dirty && !Saving )
            {
                Save( snapshot );
                ShutdownWait.For( _saving, Remaining( reserveRecovery: true ) );
                _completions.Drain( handle );
            }
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            // A completion unrelated to saving may fail after the latest revision was published.
        }

        return !Dirty || _publishedVersion >= _version ? null : SaveRecovery( snapshot, Remaining( ) );
    }

    private string SaveRecovery( Session snapshot, TimeSpan timeout )
    {
        var captured = _stored! with { Session = snapshot };
        var name = Path.GetFileNameWithoutExtension( ActivePath );
        var suffix = ServicesTokens.StorageNames.Recovery +
                     Guid
                         .NewGuid( )
                         .ToString( ConfigTokens.GuidFormats.Compact );

        var destination = Path.Combine( _recoveryDirectory, name[..Math.Min( 20, name.Length )] + suffix + ConfigTokens.PathNames.SessionExtension );
        var newAssets = _newAssets;
        var operations = new SessionOperations( time: _time, policy: Policy );
        var recovery = Task.Factory.StartNew( ( ) =>
        {
            using var owned = captured;
            SharpMarker.Config.Storage.FileOperations.Durable.CreatePrivateDirectory( _recoveryDirectory );
            using var reservations = new SessionReservations( null );
            if ( !reservations.Reserve( destination ) )
            {
                throw new IOException( "Recovery destination is active in another Wayscriber instance." );
            }

            var result = operations.SaveRecovery( captured, destination, newAssets );
            using var published = result.Active?.Value;
            if ( !result.Success )
            {
                throw new IOException( "Recovery save failed: " + result.Error );
            }

            return result.Active!.Path;
        }, CancellationToken.None, TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach, TaskScheduler.Default );

        ShutdownWait.For( recovery, timeout );

        return recovery
            .GetAwaiter( )
            .GetResult( );
    }

    internal void Wait( ) => ShutdownWait.For( _saving, TimeSpan.FromSeconds( 30 ) );

    internal StoredSession RetainSnapshot( Session snapshot ) => _stored! with { Session = snapshot };

    internal ReadOnlyMemory<byte>? ReadAsset( AssetId id )
    {
        if ( _newAssets.TryGetValue( id, out var fresh ) )
        {
            return fresh;
        }

        if ( _stored?.RetainedAssets.TryGetValue( id, out var asset ) != true )
        {
            return null;
        }

        using var stream = new MemoryStream( );
        asset!.CopyTo( stream );

        return stream.ToArray( );
    }

    public void Dispose( )
    {
        try
        {
            if ( _saving?.IsCompleted == true )
            {
                _saving
                    .GetAwaiter( )
                    .GetResult( );
            }
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            // RunLoop already made the bounded final-save attempt. Worker payloads own independent asset leases.
        }
        finally
        {
            _stored?.Dispose( );
            CancelAdoption( );
            _ownership?.Dispose( );
            _ownership = null;
        }
    }
}
