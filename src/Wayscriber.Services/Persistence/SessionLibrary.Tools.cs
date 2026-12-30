using Wayscriber.Config;
using Wayscriber.Interaction.Sessions;

namespace Wayscriber.Services.Persistence;

public sealed partial class SessionLibrary
{
    /// <summary>Resets saved tools exactly as --clear-tool-state does, preserving the document, history and images.</summary>
    public SessionLibraryResult ClearToolState( string path, AppConfig config )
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

            var policy = SessionStorePolicy.From( config );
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

            using var updated = state! with { Session = SessionDefaults.ClearToolState( state.Session, config ) };
            var operations = new SessionOperations( _files, _time, catalogue: _catalogue, reserveDestination: leases.Reserve, policy: policy );
            var saved = operations.SaveOrConflict( store, updated );
            using var retained = saved.Active?.Value;
            if ( !saved.Success )
            {
                return RefusePublication( saved );
            }

            return Load( ) with { Path = saved.Active!.Path, Partial = saved.ConflictCopy || saved.CatalogueDeferred };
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
}
