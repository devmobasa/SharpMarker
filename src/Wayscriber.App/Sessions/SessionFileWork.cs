using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Sessions;
using Wayscriber.Services;
using Wayscriber.Services.Persistence;
using ConfigTokens = global::Wayscriber.Config;
using ServicesTokens = global::Wayscriber.Services;

namespace Wayscriber.App;

internal sealed record SessionFileInput(
    SessionFileRequest Request,
    string ActivePath,
    StoredSession Snapshot,
    IReadOnlyDictionary<AssetId, byte[]> Assets,
    string SessionsDirectory,
    SessionCatalogue Catalogue,
    Session? Initial = null,
    string? OwnedPath = null )
{
    /// <summary>The session the overlay started with, which Home returns to.</summary>
    internal SessionHome? Home { get; init; }

    /// <summary>The active session has no file yet; the first save makes it, with an entry in the recent list.</summary>
    internal bool StartsNew { get; init; }

    /// <summary>The active session is new and nothing is drawn in it, so leaving it saves nothing.</summary>
    internal bool Unused { get; init; }

    /// <summary>What the sessions this action saves, opens or creates write, from the settings in force when it started.</summary>
    internal SessionStorePolicy Policy { get; init; } = SessionStorePolicy.Default;

    internal FileOperations Files { get; init; } = FileOperations.Durable;
}

internal static partial class SessionFileWork
{
    internal static SessionFileDelivery Run( SessionFileInput input, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( input.Request.Action == SessionFileAction.Info )
        {
            return Inspect( input );
        }

        if ( input.Request.Action is SessionFileAction.ForgetRecent or SessionFileAction.RestoreRecent )
        {
            return EditRecent( input );
        }

        SessionReservations? reservations = new( IsIndependentCopy( input.Request ) ? null : input.OwnedPath, input.Files );
        SessionOperationResult? result = null;
        try
        {
            var refusal = Reserve( input, reservations );
            if ( refusal is not null )
            {
                return Deliver( input, refusal, null );
            }

            var operations = new SessionOperations( input.Files, catalogue: input.Catalogue, reserveDestination: reservations.Reserve, policy: input.Policy );
            string? recovery = null;
            if ( input.Request.Action == SessionFileAction.Clear )
            {
                (result, recovery) = ClearActive( input, operations, reservations.Reserve );
            }
            else
            {
                result = RunCore( input, operations, reservations.Reserve, stop );
            }

            var delivery = Deliver( input, result, reservations ) with { RecoveryPath = recovery, HomeNamed = input.Home?.Named == true };
            reservations = null;
            result = null;

            return delivery;
        }
        finally
        {
            reservations?.Dispose( );
            result?.Active?.Value.Dispose( );
        }
    }

    private static SessionFileDelivery Deliver( SessionFileInput input, SessionOperationResult result, SessionReservations? reservations )
    {
        var recent = RecentSessions.Read( input.Catalogue );

        var visualModes = input.Request.Action == SessionFileAction.Sanitized
            ? input
                .Snapshot.Session.Document.Scenes.SelectMany( scene => scene.Shapes )
                .Select( Wayscriber.Domain.Kinds.RedactionKind.VisualOnlyMode )
                .OfType<RedactionMode>( )
                .Distinct( )
                .OrderBy( mode => mode.ToString( ), StringComparer.Ordinal )
                .ToImmutableArray( )
            : [];

        return new( result, recent, input.Request.Action )
        {
            Reservations = reservations,
            VisualOnlyModes = visualModes,
            DamagedCopies = SessionStore.InspectDamagedCopies( result.Active?.Path ?? input.ActivePath )
        };
    }

    /// <summary>Takes the target lease, then the original only when it must be saved. Independent snapshot copies need no original lease.</summary>
    private static SessionOperationResult? Reserve( SessionFileInput input, SessionReservations reservations )
    {
        var action = input.Request.Action;
        if ( action != SessionFileAction.ForgetRecent )
        {
            var target = PrepareTarget( input );
            if ( target is null )
            {
                return new( null, SessionOperationError.InvalidName );
            }

            if ( !reservations.Reserve( target ) )
            {
                return new( null, SessionOperationError.Locked );
            }
        }

        if ( !SavesActive( input ) )
        {
            return null;
        }

        if ( input.StartsNew )
        {
            input.Files.CreatePrivateDirectory( Path.GetDirectoryName( input.ActivePath )! );
        }

        return reservations.Reserve( input.ActivePath ) ? null : new( null, SessionOperationError.Locked );
    }

    /// <summary>Whether the action writes the active session's own file. Clear does even for an unused one, since it was asked for.</summary>
    private static bool SavesActive( SessionFileInput input )
    {
        if ( input.Request.Action == SessionFileAction.ForgetRecent || IsIndependentCopy( input.Request ) )
        {
            return false;
        }

        return !input.Unused || input.Request.Action is SessionFileAction.Clear or SessionFileAction.RemoveDamagedCopies;
    }

    /// <summary>
    /// The file an action opens or writes: the chosen file, home, the active session for Clear, or a named session's file in the sessions
    /// folder, which is created privately first. Null when the name is not valid.
    /// </summary>
    private static string? PrepareTarget( SessionFileInput input )
    {
        var request = input.Request;
        switch ( request.Action )
        {
            case SessionFileAction.Open:
                return request.Target;
            case SessionFileAction.Home:
                return input.Home!.Path;
            case SessionFileAction.Clear:
            case SessionFileAction.RemoveDamagedCopies:
                return input.ActivePath;
        }

        if ( !ValidName( request.Target ) )
        {
            return null;
        }

        var target = Path.Combine( input.SessionsDirectory, request.Target! + ConfigTokens.PathNames.SessionExtension );
        input.Files.CreatePrivateDirectory( input.SessionsDirectory );

        return target;
    }

    private static SessionOperationResult RunCore( SessionFileInput input, SessionOperations operations, Func<string, bool> reserve, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var request = input.Request;
        var target = request.Target;
        if ( request.Action == SessionFileAction.RemoveDamagedCopies )
        {
            return RemoveDamagedCopies( input, operations, reserve );
        }

        if ( request.Action == SessionFileAction.Home )
        {
            return GoHome( input, operations, reserve );
        }

        if ( request.Action == SessionFileAction.Open && target is not null )
        {
            if ( input.Unused )
            {
                return operations.Open( target );
            }

            using var source = new SessionStore( input.ActivePath, input.Files, policy: input.Policy );

            return operations.Switch( source, input.Snapshot, target, input.Assets );
        }

        if ( !ValidName( target ) )
        {
            return new( null, SessionOperationError.InvalidName );
        }

        if ( request.Action == SessionFileAction.Sanitized )
        {
            input.Files.CreatePrivateDirectory( input.SessionsDirectory );

            return Sanitize( input, operations, Path.Combine( input.SessionsDirectory, target! + ConfigTokens.PathNames.SessionExtension ), stop );
        }

        if ( IsIndependentCopy( request ) )
        {
            var copy = Path.Combine( input.SessionsDirectory, target! + ConfigTokens.PathNames.SessionExtension );

            return RecoverSnapshot( input, operations, copy, stop );
        }

        var destination = Path.Combine( input.SessionsDirectory, target! + ConfigTokens.PathNames.SessionExtension );
        if ( input.Unused )
        {
            return LeaveUnused( input, operations, destination );
        }

        using var current = new SessionStore( input.ActivePath, input.Files, policy: input.Policy );
        var saved = operations.SaveOrConflict( current, input.Snapshot, input.Assets );
        if ( !saved.Success )
        {
            return saved;
        }

        var active = saved.Active!;
        using var savedSource = new SessionStore( active.Path, input.Files, policy: input.Policy );
        using var guard = new FailureGuard<StoredSession>( active.Value );
        stop.ThrowIfCancellationRequested( );
        input.Files.CreatePrivateDirectory( input.SessionsDirectory );
        var changed = request.Action switch
        {
            SessionFileAction.New => operations.Create( destination, initial: input.Initial ),
            SessionFileAction.SaveAs => operations.SaveAs( savedSource, active.Value, destination ),
            SessionFileAction.Rename => operations.Rename( savedSource, active.Value, destination ),
            _ => new( null, SessionOperationError.InvalidName )
        };

        guard.Keep( );

        if ( !changed.Success )
        {
            changed.Active?.Value.Dispose( );

            return changed with { Active = active, ConflictPath = saved.ConflictPath, Created = false };
        }

        active.Value.Dispose( );

        return changed with { ConflictPath = saved.ConflictPath };
    }

    /// <summary>New, Save As and Rename from a session that has no file: nothing is saved or removed at its own path.</summary>
    private static SessionOperationResult LeaveUnused( SessionFileInput input, SessionOperations operations, string destination ) => input.Request.Action switch
    {
        SessionFileAction.New => operations.Create( destination, initial: input.Initial ),
        SessionFileAction.SaveAs or SessionFileAction.Rename => operations.SaveAs( input.Snapshot, destination, input.Assets ),
        _ => new( null, SessionOperationError.InvalidName )
    };

    private static bool ValidName( string? name ) =>
        name is { Length: >= 1 and <= SessionNames.MaximumLength } &&
        name is not (ConfigTokens.StorageNames.CurrentDirectory or LocalNames.ParentDirectory) &&
        !name.Any( char.IsControl ) &&
        name.IndexOfAny( ['/', '\\'] ) < 0;

    private static bool IsIndependentCopy( SessionFileRequest request ) =>
        request is { Action: SessionFileAction.Sanitized } or { Action: SessionFileAction.SaveAs, SaveOriginal: false };
}

file static class LocalNames
{
    internal const string ParentDirectory = "..";
}
