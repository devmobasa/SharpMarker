namespace Wayscriber.Services.Persistence;

// Every action reads its source only through SessionStore.ReadVerified, never SessionStore.Load: a damaged root or backup, or a missing or
// altered image, is refused with every file left exactly as it was, because loading would run recovery and set the damaged file aside.
public sealed partial class SessionLibrary
{
    /// <summary>
    /// Copies the saved session to <paramref name="target"/> as a new session with its own identity and images, catalogued under the
    /// source's display name, written as <paramref name="policy"/> asks. The source is unchanged.
    /// </summary>
    public SessionLibraryResult Duplicate( string path, string target, SessionStorePolicy policy ) => Transfer( path, target, move: false, policy );

    /// <summary>
    /// Moves the saved session, with its images, to <paramref name="target"/>, keeping its identity and display name and writing it as
    /// <paramref name="policy"/> asks.
    /// </summary>
    public SessionLibraryResult Move( string path, string target, SessionStorePolicy policy ) => Transfer( path, target, move: true, policy );

    /// <summary>
    /// Moves the saved session aside to a recovery copy, then removes its root, backup and image folder, as <c>--clear-session</c> does.
    /// The recovery copy is written as <paramref name="policy"/> asks, and the catalogue entry stays, showing no saved files.
    /// </summary>
    public SessionLibraryResult Clear( string path, SessionStorePolicy policy )
    {
        if ( Find( path ) is null )
        {
            return Refuse( SessionLibraryError.NotInCatalogue );
        }

        try
        {
            using var leases = new SessionLeases( files: _files );
            if ( !leases.Reserve( path ) )
            {
                return Refuse( SessionLibraryError.InUse );
            }

            using var store = new SessionStore( path, _files, _time, policy );
            var loaded = store.ReadVerified( );
            using var state = loaded.Value;
            if ( loaded.Error == LoadError.NotFound )
            {
                return Load( ) with { NothingSaved = true };
            }

            if ( !loaded.Success )
            {
                return Refuse( SessionLibraryError.Unreadable );
            }

            var operations = new SessionOperations( _files, _time, reserveDestination: leases.Reserve, policy: policy );
            var cleared = SessionClearing.Clear( store, state!, operations );
            using var recovery = cleared.Result.Active?.Value;
            if ( !cleared.Result.Success )
            {
                return RefusePublication( cleared.Result );
            }

            return Load( ) with { Path = cleared.Result.Active!.Path, Partial = !cleared.Cleared };
        }
        catch ( ArgumentException )
        {
            return Refuse( SessionLibraryError.InvalidTarget );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return Refuse( SessionLibraryError.Failed );
        }
    }

    private SessionLibraryResult Transfer( string path, string target, bool move, SessionStorePolicy policy )
    {
        var entry = Find( path );
        if ( entry is null )
        {
            return Refuse( SessionLibraryError.NotInCatalogue );
        }

        var destination = ResolveTarget( path, target );
        if ( destination is null || destination == path || !Directory.Exists( System.IO.Path.GetDirectoryName( destination ) ) )
        {
            return Refuse( SessionLibraryError.InvalidTarget );
        }

        try
        {
            return TransferOwned( entry, destination, move, policy );
        }
        catch ( ArgumentException )
        {
            return Refuse( SessionLibraryError.InvalidTarget );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return Refuse( SessionLibraryError.Failed );
        }
    }

    private SessionLibraryResult TransferOwned( CatalogueEntry entry, string destination, bool move, SessionStorePolicy policy )
    {
        using var leases = new SessionLeases( files: _files );
        if ( !leases.Reserve( entry.Path ) || !leases.Reserve( destination ) )
        {
            return Refuse( SessionLibraryError.InUse );
        }

        using var store = new SessionStore( entry.Path, _files, _time, policy );
        var loaded = store.ReadVerified( );
        using var state = loaded.Value;
        if ( !loaded.Success )
        {
            return Refuse( loaded.Error == LoadError.NotFound ? SessionLibraryError.Missing : SessionLibraryError.Unreadable );
        }

        var operations = new SessionOperations( _files, _time, catalogue: _catalogue, reserveDestination: leases.Reserve, policy: policy );
        var result = move ? operations.Rename( store, state!, destination ) : operations.SaveAs( store, state!, destination );
        using var published = result.Active?.Value;
        if ( !result.Success )
        {
            return RefusePublication( result );
        }

        var labelled = _catalogue.RenameDisplayName( result.Active!.Path, entry.DisplayName );
        var finished = result is { Success: true, CleanupPending: false, CatalogueDeferred: false } && labelled.Success;

        return Load( ) with { Path = result.Active.Path, Partial = !finished };
    }

    /// <summary>Refreshes the recent list and exposes an unconfirmed destination without recording it as a completed operation.</summary>
    private SessionLibraryResult RefusePublication( SessionOperationResult result )
    {
        var refused = Refuse( Refusal( result ), result.Active?.Path );
        if ( result.Active is not { } active )
        {
            return refused;
        }

        var info = active.Value.Session.Info;
        var entry = new CatalogueEntry( info.Id, info.Name, active.Path, info.CreatedUtc, null, active.Value.SavedAtUtc );

        return refused with { Partial = true, UnconfirmedPublication = new( entry, Inspect( active.Path ) ) };
    }

    private static SessionLibraryError Refusal( SessionOperationResult result )
    {
        if ( result.SaveError is SaveError.TooLarge or SaveError.FileSizeCap )
        {
            return SessionLibraryError.TooLarge;
        }

        return OperationRefusal( result.Error );
    }

    private static SessionLibraryError OperationRefusal( SessionOperationError? error ) => error switch
    {
        SessionOperationError.DestinationExists => SessionLibraryError.DestinationExists,
        SessionOperationError.Locked => SessionLibraryError.InUse,
        SessionOperationError.InvalidName => SessionLibraryError.InvalidTarget,
        SessionOperationError.SourceChanged or SessionOperationError.LoadFailed => SessionLibraryError.Unreadable,
        _ => SessionLibraryError.Failed
    };
}
