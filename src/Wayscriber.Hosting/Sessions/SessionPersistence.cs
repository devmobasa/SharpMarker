using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Sessions;
using Wayscriber.Services;
using Wayscriber.Services.Persistence;
using ConfigTokens = global::Wayscriber.Config;

namespace Wayscriber.Hosting;

/// <summary>One in-flight save, snapshot leases owned by the worker, and revision publication owned by the UI thread.</summary>
public sealed partial class SessionPersistence : IDisposable
{
    private readonly TimeProvider _time;

    private readonly Action<OwnerResult> _post;

    private readonly SessionOperations _operations;

    private SessionCatalogue? _catalogue;

    private readonly string _recoveryDirectory;

    private SessionOwnership? _ownership;

    private SessionOwnership? _pendingOwnership;

    private ImmutableDictionary<AssetId, byte[]> _newAssets = ImmutableDictionary<AssetId, byte[]>.Empty;

    public ImmutableDictionary<AssetId, byte[]> PendingAssets => _newAssets;

    private Session? _observed;

    private StoredSession? _stored;

    private SessionVersions _versions;

    /// <summary>Where the save lifecycle stands; <see cref="Apply"/> is its one lifecycle writer.</summary>
    private SaveState _state = new SaveState.Clean( 0, null );

    public SessionPersistence( string path, TimeProvider time, Action<OwnerResult> post, SessionCatalogue? catalogue = null,
        string? recoveryDirectory = null )
    {
        ActivePath = path;
        _time = time;
        _post = post;
        _operations = new( time: time, catalogue: catalogue, policy: SessionStorePolicy.Default ); // Records recent-list entries only; it writes no session.
        _catalogue = catalogue;
        _recoveryDirectory = recoveryDirectory ?? Path.GetDirectoryName( Path.GetFullPath( path ) )!;
    }

    /// <summary>The recent list, which gets every conflict copy, also when the session in use stays out of it.</summary>
    public SessionCatalogue? Recent { get; init; }

    /// <summary>The file steps that saves take; fault tests wrap the real ones.</summary>
    public FileOperations Files { get; init; } = FileOperations.Durable;

    /// <summary>Describes a failed save result for recovery-exception diagnostics; hosts supply localized or diagnostic wording.</summary>
    public Func<SessionOperationResult, string> DescribeFailure { get; init; } = DefaultDescribeFailure;

    private static string DefaultDescribeFailure( SessionOperationResult result ) => SessionFailureReason.Of( result ).Name;

    public DateTimeOffset? SavedAtUtc => _stored?.SavedAtUtc;

    public string? OwnedPath => _ownership?.Path;

    public void PrepareAdoption( string path, SessionOwnership? ownership )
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

    public void CancelAdoption( )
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

    public void Adopt( ActiveSession active, DamagedSessionCopies? damagedCopies = null )
    {
        if ( Saving )
        {
            throw new InvalidOperationException( "The previous save must complete before switching sessions." );
        }

        AdoptOwnership( active.Path );
        var retained = active.Value.Retain( );
        _stored?.Dispose( );
        _stored = retained;
        StartsNew = false;
        _observed = retained.Session;
        ClearPendingAssets( );
        _versions = default;
        Apply( new SaveEvent.Adopted( ) );
        DamagedCopies = damagedCopies ?? DamagedSessionCopies.None;
    }

    public string ActivePath { get; private set; }

    public bool Dirty => !_versions.IsConfirmed;

    public bool Saving => _state is SaveState.InFlight;

    /// <summary>Whether the last save failed, with no save or switch of session since that succeeded.</summary>
    public bool SaveFailed => _state.Failure is not null;

    private Task? Running => (_state as SaveState.InFlight)?.Work;

    private void Apply( SaveEvent change ) => _state = _state.After( change );

    /// <summary>Replaces the running save's task, for tests that keep worker cleanup alive after completion arrives.</summary>
    internal void ReplaceRunning( Task work )
    {
        if ( _state is not SaveState.InFlight flight )
        {
            throw new InvalidOperationException( "No save is in flight." );
        }

        _state = flight with { Work = work };
    }

    /// <summary>Startup only, before the owner loop exists. Storage work runs on a worker; adoption only changes memory.</summary>
    public LoadResult Restore( bool load = true )
    {
        var path = ActivePath;
        var ownedPath = OwnedPath;
        var policy = Policy;
        var files = Files;
        var initialized = Task
            .Run( ( ) =>
            {
                using var reservations = new SessionReservations( ownedPath, files );
                if ( !reservations.Reserve( path ) )
                {
                    throw new InvalidOperationException( "The session is active in another Wayscriber instance." );
                }

                using var store = new SessionStore( path, files, time: _time, policy: policy );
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

    public void Start( Session session )
    {
        _observed = session;
        _stored ??= new( session, 0, Path.GetFileNameWithoutExtension( ActivePath ) + ConfigTokens.StorageNames.Assets, _time.GetUtcNow( ) );
    }

    public void Observe( Session session, ImmutableArray<AssetId> missing = default )
    {
        CheckPendingAssets( session, missing );
        if ( _observed == session )
        {
            return;
        }

        Apply( new SaveEvent.Edited( _time.GetTimestamp( ) ) );
        _versions = _versions with { Edited = _versions.Edited + 1 };
        _observed = session;
    }

    public void Save( Session snapshot, bool force = false, TaskCompletionSource<WorkerNotice?>? report = null )
    {
        if ( Saving )
        {
            if ( force )
            {
                Apply( new SaveEvent.ExplicitRequested( report ) );
            }

            return;
        }

        if ( !force && (!Dirty || IsUnused( snapshot )) )
        {
            return;
        }

        // Forcing a clean session dirty starts its unsaved period, as a first edit does, instead of keeping the start of one that ended.
        var forced = force && !Dirty;
        if ( forced )
        {
            _versions = _versions with { Edited = _versions.Edited + 1 };
        }

        if ( force )
        {
            Apply( new SaveEvent.RetryRestarted( ) );
        }

        var work = StartSaving( snapshot, _versions.Edited );
        Apply( new SaveEvent.Started( _time.GetTimestamp( ), forced, work, report ) );
    }

    private Task StartSaving( Session snapshot, long version )
    {
        var captured = RetainSnapshot( snapshot );
        var path = ActivePath;
        var ownedPath = OwnedPath;
        var newAssets = _newAssets;
        var installs = _installs;
        var policy = Policy;
        var files = Files;
        var startsNew = StartsNew;

        return Task.Run( ( ) =>
        {
            using var owned = captured;
            var reservations = new SessionReservations( ownedPath, files );
            SessionOperationResult result;
            try
            {
                if ( startsNew )
                {
                    files.CreatePrivateDirectory( Path.GetDirectoryName( path )! );
                }

                if ( !reservations.Reserve( path ) )
                {
                    result = new( null, SessionOperationError.Locked );
                }
                else
                {
                    using var store = new SessionStore( path, files, _time, policy );
                    var operations = new SessionOperations( files, _time, _catalogue, reservations.Reserve, policy ) { Conflicts = Recent };
                    result = operations.SaveOrConflict( store, captured, newAssets );
                }
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                result = new( null, SessionOperationError.SaveFailed ) { SaveError = SaveError.Io, Failure = StorageFailure.From( path, error ) };
            }

            var copies = SessionStore.InspectDamagedCopies( result.Active?.Path ?? path );
            _post( new SaveCompleted( version, result )
            {
                Reservations = reservations,
                Sent = newAssets,
                Installs = installs,
                DamagedCopies = copies,
                Recent = ListAfter( result, startsNew, Recent )
            } );
        } );
    }

    /// <summary>
    /// Saves <paramref name="snapshot"/> if it holds edits that neither the file nor the save in flight has. An unchanged session writes
    /// nothing, because each save replaces the backup with the file before it, and the backup must keep the earlier state. A session opened
    /// from its backup has no file of its own until a save writes one.
    /// </summary>
    public void SaveUnsaved( Session snapshot )
    {
        if ( _state is SaveState.InFlight { FirstEditSinceStart: null } )
        {
            return;
        }

        Save( snapshot, force: Saving || OpenedBackup is not null );
    }

    public Task<WorkerNotice?> SaveAndReport( Session snapshot )
    {
        var report = (_state as SaveState.InFlight)?.QueuedCompletion ?? new( TaskCreationOptions.RunContinuationsAsynchronously );
        Save( snapshot, force: true, report );

        return report.Task;
    }

    private WorkerNotice? _reportedStorageWarning;

    public WorkerNotice? Accept( SaveCompleted completion )
    {
        var flight = _state as SaveState.InFlight;
        try
        {
            var notice = AcceptSave( completion, flight );
            flight?.Completion?.TrySetResult( completion.Result.Success ? null : SaveFailure( completion.Result ) );

            return notice;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            var failure = new SessionSaveFailedNotice( null );
            flight?.Completion?.TrySetResult( failure );
            flight?.QueuedCompletion?.TrySetResult( failure );

            throw;
        }
    }

    private WorkerNotice? AcceptSave( SaveCompleted completion, SaveState.InFlight? flight )
    {
        // The save ends first: a step below that throws, such as an adoption with no lease, must not leave it in flight.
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
            StartsNew = false;
            _versions = _versions with { InPlace = completion.Version };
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

        return Path.GetFileName( completion.Result.ConflictPath ) is { } copy ? new SessionConflictNotice( copy ) : newWarning;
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
            Apply( new SaveEvent.Completed( _time.GetTimestamp( ), completion.Version == _versions.Edited, failure, NeedsChange( completion.Result ) ) );

            return notice;
        }

        _versions = _versions with { Confirmed = completion.Version };
        Apply( new SaveEvent.Completed( _time.GetTimestamp( ), !Dirty, null ) );

        return null;
    }

    /// <summary>Whether the same drawing would fail again under the same settings, however long a retry waits.</summary>
    private static bool NeedsChange( SessionOperationResult result ) =>
        result.SaveError is SaveError.FileSizeCap or SaveError.TooLarge or SaveError.InvalidDocument or SaveError.MissingAsset;

    /// <summary>An explicit save asked for while one ran starts once it ends, with the latest session observed.</summary>
    private void RunQueuedExplicit( SaveState.InFlight? flight )
    {
        if ( flight is { ExplicitQueued: true } && _observed is { } latest )
        {
            Save( latest, force: true, flight.QueuedCompletion );
        }
    }

    public void Wait( ) => ShutdownWait.For( Running, TimeSpan.FromSeconds( 30 ) );

    /// <summary>
    /// The drawing as the next save writes it. It carries the identity of the file in use, which a conflict copy, or the first save of a
    /// session without an image folder of its own, gives a new id while the drawing on screen keeps the one it was opened with.
    /// </summary>
    public StoredSession RetainSnapshot( Session snapshot ) => _stored! with { Session = WithFileIdentity( snapshot, _stored.Session.Info ) };

    private static Session WithFileIdentity( Session snapshot, SessionInfo file ) => snapshot.Info.Id == file.Id ? snapshot : snapshot with { Info = file };

    public ReadOnlyMemory<byte>? ReadAsset( AssetId id )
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
            if ( Running is { IsCompleted: true } work )
            {
                work
                    .GetAwaiter( )
                    .GetResult( );
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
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
