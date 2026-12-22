using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>Wayscriber's way home, Info and Clear, on the session-file worker.</summary>
internal static partial class SessionFileWork
{
    /// <summary>
    /// Saves the active session, then opens home, as Open does. A home that was never saved starts as a new session at its path, as it
    /// would at startup. Neither the active session nor home joins the recent list unless it is already a catalogued session, so the
    /// configured default session stays out of it, as it does when it is saved.
    /// </summary>
    private static SessionOperationResult GoHome( SessionFileInput input, SessionOperations operations, Func<string, bool> reserve )
    {
        var quiet = Quiet( input, reserve );
        var activeOperations = ActiveOperations( input, operations, quiet );
        using var current = new SessionStore( input.ActivePath, input.Files, policy: input.Policy );
        var saved = input.Unused ? null : activeOperations.SaveOrConflict( current, input.Snapshot, input.Assets );
        if ( saved is { Success: false } )
        {
            return saved;
        }

        var home = input.Home!;
        var homeOperations = home.Catalogued ? operations : quiet;
        var opened = homeOperations.Open( home.Path );
        if ( opened.LoadError == LoadError.NotFound )
        {
            opened = homeOperations.Create( home.Path, initial: input.Initial );
        }

        if ( !opened.Success )
        {
            opened.Active?.Value.Dispose( );

            return (saved ?? new( null )) with
            {
                Error = opened.Error ?? SessionOperationError.LoadFailed,
                LoadError = opened.LoadError,
                SaveError = opened.SaveError,
                Failure = opened.Failure
            };
        }

        saved?.Active!.Value.Dispose( );

        return opened with { ConflictPath = saved?.ConflictPath };
    }

    /// <summary>
    /// Saves the active session, moves it aside to a recovery copy as <c>--clear-session</c> does, and continues in an empty session at
    /// the same path that keeps its identity, catalogue label and tools; an uncatalogued session, such as the default one, stays out of the
    /// recent list. A failure at any step keeps the drawing open and saved.
    /// </summary>
    private static (SessionOperationResult Result, string? Recovery) ClearActive( SessionFileInput input, SessionOperations operations,
        Func<string, bool> reserve )
    {
        var quiet = Quiet( input, reserve );
        var activeOperations = ActiveOperations( input, operations, quiet );
        using var current = new SessionStore( input.ActivePath, input.Files, policy: input.Policy );
        var saved = activeOperations.SaveOrConflict( current, input.Snapshot, input.Assets );
        if ( saved.ConflictCopy )
        {
            // The drawing went to a conflict copy, so the file at the active path is not this session's to clear.
            return (saved with { Error = SessionOperationError.SourceChanged }, null);
        }

        if ( !saved.Success )
        {
            return (saved, null);
        }

        var active = saved.Active!;
        SessionClearResult cleared;
        using ( var source = new SessionStore( active.Path, input.Files, policy: input.Policy ) )
        {
            cleared = SessionClearing.Clear( source, active.Value, quiet, preserveOriginal: true );
        }

        if ( !cleared.Cleared )
        {
            if ( cleared.Result.Active is { } recovery && !File.Exists( active.Path ) )
            {
                active.Value.Dispose( );

                return (cleared.Result with { Error = cleared.Result.Error ?? SessionOperationError.Io }, recovery.Path);
            }

            cleared.Result.Active?.Value.Dispose( );
            var refused = cleared.Result;
            var failed = saved with { Error = refused.Error ?? SessionOperationError.Io, SaveError = refused.SaveError, Failure = refused.Failure };

            return (failed, cleared.Result.Active?.Path);
        }

        var fresh = activeOperations.Create( active.Path, active.Value.Session.Info.Id, input.Initial );
        if ( !fresh.Success )
        {
            quiet.DiscardFailedCreate( fresh );
            fresh.Active?.Value.Dispose( );

            return (RestoreAfterFailedClear( input, quiet, active, cleared, fresh ), cleared.RecoveryPath);
        }

        cleared.Result.Active?.Value.Dispose( );
        active.Value.Dispose( );

        return (fresh with { Created = false }, cleared.RecoveryPath);
    }

    /// <summary>Refuses Clear on the fully saved original, or on the recovery copy if restoration did not fully succeed.</summary>
    private static SessionOperationResult RestoreAfterFailedClear( SessionFileInput input, SessionOperations operations, ActiveSession original,
        SessionClearResult cleared, SessionOperationResult failure )
    {
        using var recovery = new SessionStore( cleared.RecoveryPath, input.Files, policy: input.Policy );
        var restored = operations.RestoreMove( recovery, cleared, original );
        original.Value.Dispose( );
        var kept = cleared.Result;
        if ( restored.Success )
        {
            cleared.Result.Active?.Value.Dispose( );
            kept = restored;
        }
        else
        {
            restored.Active?.Value.Dispose( );
        }

        return kept with { Error = failure.Error ?? SessionOperationError.SaveFailed, SaveError = failure.SaveError, Failure = failure.Failure };
    }

    /// <summary>Operations that keep a session out of the recent list, except a conflict copy.</summary>
    private static SessionOperations Quiet( SessionFileInput input, Func<string, bool> reserve ) =>
        new( input.Files, reserveDestination: reserve, policy: input.Policy ) { Conflicts = input.Catalogue };

    /// <summary>
    /// The operations that save the active session: the catalogue's only when the session is already in the recent list, or joins it with its
    /// first save. Membership is read before anything is saved, since saving through the catalogue would record the session first.
    /// </summary>
    private static SessionOperations ActiveOperations( SessionFileInput input, SessionOperations catalogued, SessionOperations quiet ) =>
        input.StartsNew || IsCatalogued( input ) ? catalogued : quiet;

    private static bool IsCatalogued( SessionFileInput input ) => input
        .Catalogue.Load( )
        .Entries.Any( item => item.Entry.Path == input.ActivePath );

    /// <summary>
    /// Info reads the published roots without locks, recovery or writes and classifies them with <c>--session-info</c>'s
    /// <see cref="SessionStore.InspectSaved"/>, so both report each case alike; the session stays as it is.
    /// </summary>
    private static SessionFileDelivery Inspect( SessionFileInput input )
    {
        using var store = new SessionStore( input.ActivePath, input.Files, policy: input.Policy );
        using var inspection = store.InspectSaved( );
        var summary = Summarize( Path.GetFileNameWithoutExtension( input.ActivePath ), inspection );
        var kept = new SessionOperationResult( new( input.ActivePath, input.Snapshot.Retain( ) ) );

        return Deliver( input, kept, null ) with { Summary = summary, SummaryError = UnreadableRoot( inspection ) };
    }

    private static SessionFileSummary Summarize( string name, SessionInspection inspection )
    {
        var summary = new SessionFileSummary( name, inspection.PrimaryBytes, inspection.BackupBytes )
        {
            State = State( inspection.State ),
            RootMissing = inspection.Primary.Error is LoadError.NotFound
        };

        if ( inspection.Summary is not { } chosen )
        {
            return summary;
        }

        var document = chosen.Session.Document;

        return summary with
        {
            Boards = document.Boards.Length,
            Pages = document.Scenes.Length,
            Shapes = document.Scenes.Sum( page => page.Shapes.Length ),
            History = chosen.Session.Histories.Values.Any( history => !history.Undo.IsEmpty || !history.Redo.IsEmpty ),
            SavedAtUtc = chosen.SavedAtUtc,
            ImageBytes = inspection.ImageBytes,
            MissingImages = inspection.MissingImages
        };
    }

    /// <summary>Why the root could not be read, when it exists but neither it nor, for an unreadable session, its backup could be.</summary>
    private static LoadError? UnreadableRoot( SessionInspection inspection ) => inspection.State switch
    {
        SavedSessionState.Unreadable => inspection.Error,
        SavedSessionState.BackupOnly when inspection.Primary.Error is not LoadError.NotFound => inspection.Primary.Error,
        _ => null
    };

    private static SavedFileState State( SavedSessionState state ) => state switch
    {
        SavedSessionState.Saved => SavedFileState.Saved,
        SavedSessionState.BackupOnly => SavedFileState.BackupOnly,
        SavedSessionState.Unreadable => SavedFileState.Unreadable,
        _ => SavedFileState.NoFile
    };
}
