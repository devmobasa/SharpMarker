using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Hosting;
using Wayscriber.Interaction;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Desktop;

/// <summary>Worker result owns its retained pixels and destination leases until the engine accepts it.</summary>
internal sealed class PreviewSessionFileDelivery( SessionOperationResult result, Dictionary<string, IDisposable> leases,
    ImmutableArray<RecentSessionItem> recent ) : IDisposable
{
    internal SessionOperationResult Result { get; } = result;

    internal ImmutableArray<RecentSessionItem> Recent { get; } = recent;

    internal bool Adopt { get; init; } = true;

    internal SessionFileAction? Action { get; init; }

    internal SessionFileSummary? Summary { get; init; }

    internal DamagedSessionCopies DamagedCopies { get; init; } = DamagedSessionCopies.None;

    internal void RequirePublished( )
    {
        if ( Result.Active is null )
        {
            throw new IOException( SessionNotice( ) );
        }
    }

    internal OperationCompletion Completion( UiText text )
    {
        var adopts = Adopt && Result.Active is not null;
        var session = Action == SessionFileAction.RemoveDamagedCopies ? null : Result.Active?.Value.Session;
        var resolved = new SessionFileResolved( session, adopts, IsSuccessful, Notice( text ) ) { Created = Result.Created };

        return OperationCompletion.Of( resolved );
    }

    private bool IsSuccessful => Result.Success || Action is SessionFileAction.ForgetRecent or SessionFileAction.Info && Result.Error is null;

    private string Notice( UiText text )
    {
        if ( Action == SessionFileAction.RemoveDamagedCopies )
        {
            return SessionErrorNotices.DamagedCopyCleanup( Result ).Format( text );
        }

        return Summary is { } summary ? text.Sessions.Describe( summary ) : SessionNotice( );
    }

    private string SessionNotice( )
    {
        if ( Result.Error is { } error )
        {
            return $"Session action failed: {error} ({Result.SaveError?.ToString( ) ?? Result.LoadError?.ToString( )}).";
        }

        return Result.ConflictCopy ? "Saved a conflict copy; the changed original was preserved." : "Session action completed.";
    }

    internal bool Accepted { get; set; }

    /// <summary>Storage-only cleanup does not turn the automatically saved default session into an explicitly named drawing.</summary>
    internal string? DrawingPathAfter( string? currentPath, string defaultPath )
    {
        if ( (OperatingSystem.IsWindows( ) || Action == SessionFileAction.RemoveDamagedCopies && currentPath is null) &&
             SessionStore.PathComparer.Equals( Result.Active?.Path, defaultPath ) )
        {
            return null;
        }

        return Result.Active?.Path ?? currentPath;
    }

    internal IDisposable? TakeLease( string path ) => leases.Remove( path, out var lease ) ? lease : null;

    internal SessionOwnership? TakeOwnership( string path ) =>
        TakeLease( path ) is { } lease ? new( SessionStore.ResolvePath( path ), lease ) : null;

    public void Dispose( )
    {
        Result.Active?.Value.Dispose( );
        foreach ( var lease in leases.Values )
        {
            lease.Dispose( );
        }

        leases.Clear( );
    }
}

/// <summary>Session files and their ownership for an explicit preview profile.</summary>
internal sealed partial class PreviewSessionFiles( string root, Func<ImmutableDictionary<AssetId, byte[]>>? pending = null,
    bool deferredDefault = false, FileOperations? files = null ) : IDisposable
{
    private readonly FileOperations _files = files ?? FileOperations.Durable;

    internal AppPaths Paths { get; } = AppPaths.ForProfile( NativeFiles.ResolvePath( root ) );

    /// <summary>A panel's session files, made on first use. While its Windows profile is unavailable, every access is refused.</summary>
    internal static PreviewSessionFiles RequireProfile( bool profileAvailable, ref PreviewSessionFiles? files, string root,
        Func<ImmutableDictionary<AssetId, byte[]>> pending, FileOperations? fileOperations = null )
    {
        if ( !profileAvailable )
        {
            throw new IOException( "The Windows profile is unavailable for session files." );
        }

        return files ??= new( root, pending, deferredDefault: OperatingSystem.IsWindows( ), files: fileOperations );
    }

    private ActiveSession? _active;

    private IDisposable? _ownership;

    private string? _configuredDefaultPath;

    private string? _newSessionPath;

    private IDisposable? _defaultOwnership;

    internal string? ResolvedDefaultPath => deferredDefault ? _configuredDefaultPath : Paths.DefaultSession;

    internal string DefaultPath
    {
        get
        {
            var path = ResolvedDefaultPath;
            if ( path is null )
            {
                throw new IOException( "Waiting for the Windows settings to identify the default session file." );
            }

            return path;
        }
    }

    internal string ActivePath => _active?.Path ?? _newSessionPath ?? DefaultPath;

    internal bool StartsNew => _active is null && _newSessionPath is not null;

    internal void StartNew( string path ) => _newSessionPath = path;

    // A conflict copy changes the path and stored ID without replacing the live drawing.
    internal long DrawingGeneration { get; private set; }

    internal static bool ReplacesDrawing( SessionFileAction? action ) =>
        action is SessionFileAction.New or SessionFileAction.Open or SessionFileAction.Home or SessionFileAction.Clear;

    internal bool AtDefault => IsDefault( ActivePath );

    /// <summary>Whether an active named session (not the default session) is owned according to <paramref name="ownsPath"/>.</summary>
    internal bool IsOwnedNamedSession( Func<string, bool> ownsPath ) =>
        _active is { } active &&
        (ResolvedDefaultPath is null || !SessionStore.PathComparer.Equals( active.Path, ResolvedDefaultPath )) &&
        ownsPath( active.Path );

    internal bool IsActiveSave( string? chosenPath, bool saveAs ) =>
        !saveAs &&
        (chosenPath is null || SessionStore.PathComparer.Equals( chosenPath, ActivePath ));

    internal bool DefaultReady { get; private set; } = !deferredDefault;

    internal bool IsDefault( string? path ) => SessionStore.PathComparer.Equals( path, DefaultPath );

    internal bool OwnsDefault( string path ) => _defaultOwnership is not null && IsDefault( path );

    internal SessionOwnership? DefaultOwnershipFor( string path ) =>
        OwnsDefault( path ) ? new( SessionStore.ResolvePath( path ), NoopLease.Instance ) : null;

    // An untitled drawing keeps its Save prompt. An explicit Home drawing follows a conflict copy just like a named drawing.
    internal bool ShouldAdoptDrawingPath( string? currentPath, bool explicitFile ) =>
        explicitFile || !AtDefault && (currentPath is not null || OperatingSystem.IsWindows( ));

    internal void SetDefaultPath( string path )
    {
        _configuredDefaultPath = path;
        HeldDefaultChanged?.Invoke( );
    }

    internal void AdoptDefaultOwnership( IDisposable ownership )
    {
        _defaultOwnership = ownership;
        HeldDefaultChanged?.Invoke( );
    }

    /// <summary>The default session file while this preview holds its live lease, which lasts until Quit releases it; otherwise null.</summary>
    internal string? HeldDefaultPath => _defaultOwnership is null ? null : ResolvedDefaultPath;

    /// <summary>Raised when <see cref="HeldDefaultPath"/> may have changed; a release raises it before the lease ends.</summary>
    internal event Action? HeldDefaultChanged;

    internal void CompleteDefaultRecovery( ) => DefaultReady = true;

    internal void ReleaseDefaultOwnership( )
    {
        var ownership = _defaultOwnership;
        _defaultOwnership = null;
        DefaultReady = !deferredDefault;
        if ( ownership is null )
        {
            return;
        }

        try
        {
            // Withdraw the report first, so Settings does not take the lease for this preview's once it has ended.
            HeldDefaultChanged?.Invoke( );
        }
        finally
        {
            ownership.Dispose( );
        }
    }

    internal StoredSession Capture( Session snapshot )
    {
        if ( _active is { } active )
        {
            return active.Value with { Session = snapshot with { Info = active.Value.Session.Info } };
        }

        return new( snapshot, 0, Path.GetFileNameWithoutExtension( ResolvedDefaultPath ?? Paths.DefaultSession ) + StorageNames.Assets,
            DateTimeOffset.MinValue );
    }

    internal StoredSession CaptureFor( string canonicalPath, Session snapshot )
    {
        if ( _active is { } active && SessionStore.PathComparer.Equals( SessionStore.ResolvePath( active.Path ), canonicalPath ) )
        {
            return active.Value with { Session = snapshot with { Info = active.Value.Session.Info } };
        }

        return new( snapshot, 0, Path.GetFileNameWithoutExtension( canonicalPath ) + StorageNames.Assets,
            DateTimeOffset.MinValue );
    }

    internal void SyncActive( ActiveSession active, bool replacesDrawing = false )
    {
        var next = new ActiveSession( active.Path, active.Value.Retain( ) );
        _newSessionPath = null;
        _active?.Value.Dispose( );
        _active = next;
        if ( replacesDrawing )
        {
            DrawingGeneration++;
        }
    }

    internal void Adopt( PreviewSessionFileDelivery delivery )
    {
        if ( delivery.Result.Active is not { } active )
        {
            return;
        }

        var next = new ActiveSession( active.Path, active.Value.Retain( ) );
        var lease = delivery.TakeLease( active.Path );
        if ( !SessionStore.PathComparer.Equals( active.Path, _active?.Path ) || _ownership is null )
        {
            _ownership?.Dispose( );
            _ownership = lease;
        }
        else
        {
            lease?.Dispose( );
        }

        _newSessionPath = null;
        _active?.Value.Dispose( );
        _active = next;

        if ( ReplacesDrawing( delivery.Action ) )
        {
            DrawingGeneration++;
        }
    }

    internal PreviewSessionFileDelivery Save( StoredSession snapshot, string destination, SessionStorePolicy policy, CancellationToken stop ) =>
        Run( snapshot, null, destination, null, policy, stop );

    internal PreviewSessionFileDelivery Run( StoredSession snapshot, SessionFileAction? action, string? target, Session? initial,
        SessionStorePolicy policy, CancellationToken stop, Size2? canvas = null, DamagedSessionCopies? damagedCopies = null ) =>
        Prepare( snapshot, action, target, initial, policy, stop, canvas, damagedCopies )( );

    /// <summary>Capture every mutable ownership value on the owner before handing immutable inputs to a worker.</summary>
    internal Func<PreviewSessionFileDelivery> Prepare( StoredSession snapshot, SessionFileAction? action, string? target, Session? initial,
        SessionStorePolicy policy, CancellationToken stop, Size2? canvas = null, DamagedSessionCopies? damagedCopies = null,
        bool startup = false, bool saveAs = false, bool sourceOwned = false )
    {
        var source = new FileSource( ActivePath, _ownership is not null || sourceOwned, saveAs,
            DefaultPath, !deferredDefault || _defaultOwnership is not null && (DefaultReady || startup), deferredDefault,
            pending?.Invoke( ) ?? ImmutableDictionary<AssetId, byte[]>.Empty )
        {
            DamagedCopies = damagedCopies ?? DamagedSessionCopies.None,
            StartsNew = StartsNew
        };

        return ( ) => RunPrepared( source, snapshot, action, target, initial, policy, stop, canvas );
    }

    private PreviewSessionFileDelivery RunPrepared( FileSource source, StoredSession snapshot, SessionFileAction? action, string? target,
        Session? initial, SessionStorePolicy policy, CancellationToken stop, Size2? canvas )
    {
        stop.ThrowIfCancellationRequested( );
        Directory.CreateDirectory( Paths.StateDirectory );
        var activePath = source.Path;
        var catalogue = new SessionCatalogue( Paths.Catalogue, _files );
        var leases = new Dictionary<string, IDisposable>( SessionStore.PathComparer );

        bool Reserve( string path )
        {
            var canonical = SessionStore.ResolvePath( path );
            if ( source.DeferredDefault && SessionStore.PathComparer.Equals( canonical, source.DefaultPath ) )
            {
                return source.DefaultReady;
            }

            if ( SessionStore.PathComparer.Equals( canonical, activePath ) && source.Owned || leases.ContainsKey( canonical ) )
            {
                return true;
            }

            var lease = SessionStore.TryAcquireOwnership( canonical, _files );
            if ( lease is null )
            {
                return false;
            }

            leases.Add( canonical, lease );

            return true;
        }

        try
        {
            var destination = Destination( action, target, activePath, source.DefaultPath );
            var quiet = SessionStore.PathComparer.Equals( destination, source.DefaultPath ) &&
                action is null or SessionFileAction.Open or SessionFileAction.Home or SessionFileAction.RemoveDamagedCopies;
            var operations = new SessionOperations( _files, catalogue: quiet ? null : catalogue, reserveDestination: Reserve, policy: policy );
            var result = RunCore( operations, snapshot, source, action, target, destination, initial, policy, Reserve, stop, canvas );
            if ( source.DeferredDefault && quiet && result.ConflictCopy && result.Active is { } conflict )
            {
                var info = conflict.Value.Session.Info;
                var recorded = catalogue.Record( new( info.Id, info.Name, conflict.Path, info.CreatedUtc, null, conflict.Value.SavedAtUtc ) );
                result = result with { CatalogueDeferred = !recorded.Success };
            }

            var recent = Recent( catalogue );

            return new( result, leases, recent )
            {
                Adopt = action is not (SessionFileAction.ForgetRecent or SessionFileAction.Info or SessionFileAction.Sanitized),
                Action = action,
                Summary = action == SessionFileAction.Info ? InspectSession( activePath ) : null,
                DamagedCopies = SessionStore.InspectDamagedCopies( result.Active?.Path ?? activePath )
            };
        }
        catch
        {
            foreach ( var lease in leases.Values )
            {
                lease.Dispose( );
            }

            throw;
        }
    }

    private SessionOperationResult RunCore( SessionOperations operations, StoredSession snapshot, FileSource fileSource, SessionFileAction? action,
        string? target, string destination, Session? initial, SessionStorePolicy policy, Func<string, bool> reserve, CancellationToken stop, Size2? canvas )
    {
        if ( action == SessionFileAction.ForgetRecent )
        {
            var forgotten = new SessionCatalogue( Paths.Catalogue, _files ).Remove( target! );

            return new( null, forgotten.Success ? null : SessionOperationError.Io );
        }

        var activePath = fileSource.Path;
        var sameFile = SessionStore.PathComparer.Equals( destination, activePath );
        var sourceRequired = RequiresSource( fileSource, action, sameFile );
        if ( fileSource.DeferredDefault && !fileSource.DefaultReady &&
             (SessionStore.PathComparer.Equals( destination, fileSource.DefaultPath ) ||
              sourceRequired && SessionStore.PathComparer.Equals( activePath, fileSource.DefaultPath )) )
        {
            throw new IOException( "Waiting for the default session. Choose a distinct named file or try again after recovery finishes." );
        }

        Directory.CreateDirectory( Path.GetDirectoryName( destination )! );
        if ( action != SessionFileAction.Info && (!reserve( destination ) || sourceRequired && !reserve( activePath )) )
        {
            return new( null, SessionOperationError.Locked );
        }

        using var source = sourceRequired ? new SessionStore( activePath, _files, policy: policy ) : null;
        if ( action == SessionFileAction.RemoveDamagedCopies )
        {
            return operations.RemoveDamagedCopies( source!, snapshot, fileSource.DamagedCopies, fileSource.Assets );
        }

        // Only a save back to the active file can conflict with its revision. Both Save As commands require a free destination.
        if ( action is null && sameFile && !fileSource.SaveAs )
        {
            return operations.SaveOrConflict( source!, snapshot, fileSource.Assets );
        }

        if ( action is null or SessionFileAction.SaveAs )
        {
            return SaveCopy( operations, source, snapshot, destination, fileSource.Assets );
        }

        if ( fileSource.StartsNew && action == SessionFileAction.Rename )
        {
            return operations.SaveAs( snapshot, destination, fileSource.Assets );
        }

        if ( fileSource.StartsNew && action == SessionFileAction.Clear && !HoldsDrawing( snapshot.Session ) )
        {
            return operations.Create( destination, initial: initial );
        }

        if ( action == SessionFileAction.Open )
        {
            return operations.Open( destination );
        }

        if ( action == SessionFileAction.New )
        {
            return operations.Create( destination, initial: initial );
        }

        stop.ThrowIfCancellationRequested( );

        return RunAdditionalAction( operations, source, snapshot, action.Value, destination, initial, stop, canvas, fileSource.Assets );
    }

    private static bool RequiresSource( FileSource source, SessionFileAction? action, bool sameFile )
    {
        if ( source.StartsNew && action is null or SessionFileAction.SaveAs or SessionFileAction.Rename or SessionFileAction.New && !sameFile )
        {
            return false;
        }

        return sameFile || action is SessionFileAction.Rename or SessionFileAction.Clear or SessionFileAction.RemoveDamagedCopies ||
            !source.DeferredDefault && source.Owned;
    }

    private static bool HoldsDrawing( Session session ) =>
        !session.Document.Assets.IsEmpty ||
        session.Histories.Values.Any( history => !history.Undo.IsEmpty || !history.Redo.IsEmpty ) ||
        session.Document.Scenes.Any( scene => !scene.Shapes.IsEmpty );

    private static SessionOperationResult SaveCopy( SessionOperations operations, SessionStore? source, StoredSession snapshot, string destination,
        IReadOnlyDictionary<AssetId, byte[]> assets ) => source is null
        ? operations.SaveAs( snapshot, destination, assets )
        : operations.SaveAs( source, snapshot, destination, assets );

    public void Dispose( )
    {
        _newSessionPath = null;
        _active?.Value.Dispose( );
        _active = null;
        _ownership?.Dispose( );
        _ownership = null;
        ReleaseDefaultOwnership( );
    }

    private sealed record FileSource( string Path, bool Owned, bool SaveAs, string DefaultPath, bool DefaultReady,
        bool DeferredDefault, ImmutableDictionary<AssetId, byte[]> Assets )
    {
        internal DamagedSessionCopies DamagedCopies { get; init; } = DamagedSessionCopies.None;

        internal bool StartsNew { get; init; }
    }
}
