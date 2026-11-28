using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal static partial class SessionFileWork
{
    private static SessionFileDelivery EditRecent( SessionFileInput input )
    {
        var request = input.Request;
        CatalogueResult edited;
        if ( request is { Action: SessionFileAction.RestoreRecent, RestoreRecent: { } receipt } )
        {
            var entry = new CatalogueEntry( receipt.Id, receipt.Name, receipt.Path, receipt.CreatedUtc, receipt.LastOpenedUtc, receipt.LastSavedUtc );
            edited = input.Catalogue.Restore( new( entry, receipt.Index ) { Revision = receipt.Revision } );
        }
        else if ( request is { Action: SessionFileAction.ForgetRecent, Target: { } path } )
        {
            edited = input.Catalogue.Remove( path );
        }
        else
        {
            edited = new( [], CatalogueError.InvalidDocument );
        }

        var result = edited.Success
            ? new SessionOperationResult( new( input.ActivePath, input.Snapshot.Retain( ) ) )
            : new( null, SessionOperationError.Io );
        var delivery = Deliver( input, result, null ) with { RecentRestored = request.Action == SessionFileAction.RestoreRecent && edited.Changed };
        if ( edited.Removed is { } removed )
        {
            var entry = removed.Entry;
            delivery = delivery with
            {
                Forgotten = new( entry.Id, entry.DisplayName, entry.Path, entry.CreatedUtc, entry.LastOpenedUtc, entry.LastSavedUtc, removed.Index )
                { Revision = removed.Revision }
            };
        }

        return delivery;
    }
}
