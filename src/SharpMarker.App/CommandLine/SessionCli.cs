using System.Globalization;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using ConfigTokens = global::SharpMarker.Config;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>Offline session commands use the same profile admission and durable file operations as the application.</summary>
internal static class SessionCli
{
    private static LoadError? InfoError( SessionInspection inspection ) =>
        Failure( inspection.Primary.Error ) ?? Failure( inspection.Backup.Error );

    private static string FailureMessage( string? language, LoadError error )
    {
        var faults = ApplicationLanguages.Shipped.ForLaunch( language ).Resolve( UiLanguageNames.Automatic ).Text.Sessions;

        return CliText.For( language ).Format( CliCaption.SessionInfoFailed, faults.LoadErrors[error] );
    }

    private static LoadError? Failure( LoadError? error ) => error == LoadError.NotFound ? null : error;

    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter? errors = null )
    {
        var loaded = new ConfigurationStore( paths, options.Config ).Load( );
        SessionConfigPolicy.RefuseInvalidConfiguration( loaded );

        var target = SessionTarget( options.Session, loaded.Config.Session, paths );
        var policy = SessionStorePolicy.From( loaded.Config );
        using var store = new SessionStore( target, policy: policy );
        if ( options.SessionAction == SessionCommand.Info )
        {
            using var inspection = store.InspectSaved( );
            PrintInfo( store, loaded.Config.Session, inspection, output );
            if ( InfoError( inspection ) is { } failure )
            {
                (errors ?? Console.Error).WriteLine( FailureMessage( options.Language, failure ) );

                return CliExit.Failed;
            }

            return CliExit.Done;
        }

        output.WriteLine( "Session file: " + EscapeValue( store.Path ) );
        using var profile = DaemonInstance.Acquire( paths.StateDirectory );
        var parentExists = Directory.Exists( Path.GetDirectoryName( store.Path )! );
        if ( !parentExists && options.SessionAction != SessionCommand.Rename )
        {
            output.WriteLine( "No session file present." );

            return 0;
        }

        using var ownership = parentExists
            ? store.TryAcquireOwnership( ) ??
              throw new InvalidOperationException( "The session is active in another Wayscriber instance; stop it before changing saved data." )
            : null;

        if ( options.SessionAction == SessionCommand.Rename )
        {
            var result = new SessionCatalogue( paths.Catalogue ).RenameDisplayName( store.Path, options.SessionName! );
            if ( result.Error == CatalogueError.NotFound )
            {
                (errors ?? Console.Error).WriteLine( CliText.For( options.Language ).Captions[CliCaption.SessionNotFound] );

                return CliExit.NotFound;
            }

            if ( !result.Success )
            {
                throw new InvalidOperationException( "Session label was not renamed: " + result.Error + ConfigTokens.StorageNames.CurrentDirectory );
            }

            output.WriteLine( "Renamed session to " + EscapeValue( options.SessionName! ) + ConfigTokens.StorageNames.CurrentDirectory );

            return 0;
        }

        RefuseInvalidRoots( store );
        var restored = store.Load( allowMissingImages: true );
        using var state = restored.Value;
        if ( restored.Error == LoadError.NotFound )
        {
            output.WriteLine( "No session file present." );

            return 0;
        }

        if ( !restored.Success )
        {
            throw new InvalidOperationException( "Session was not changed: " + restored.Error + ConfigTokens.StorageNames.CurrentDirectory );
        }

        using var reservations = new SessionReservations( store.Path );
        var operations = new SessionOperations( reserveDestination: reservations.Reserve, policy: store.Policy );

        return options.SessionAction == SessionCommand.Clear
            ? Clear( store, state!, operations, output )
            : ClearTools( store, state!, loaded.Config, operations, output );
    }

    private static void RefuseInvalidRoots( SessionStore store )
    {
        foreach ( var backup in new[] { false, true } )
        {
            var inspected = store.Inspect( backup );
            using var state = inspected.Value;
            if ( inspected.Error is not null and not LoadError.NotFound )
            {
                throw new InvalidOperationException( "Session was not changed: " + inspected.Error + ". Repair it before changing saved data." );
            }
        }
    }

    private static void PrintInfo( SessionStore store, SessionConfig config, SessionInspection inspection, TextWriter output )
    {
        output.WriteLine( "Session persistence status:" );
        output.WriteLine( "Save: " +
                          config
                              .Save.ToString( )
                              .ToLowerInvariant( ) );

        output.WriteLine( "Restore on start: " +
                          config
                              .RestoreOnStart.ToString( )
                              .ToLowerInvariant( ) );

        output.WriteLine( "Session file: " + EscapeValue( store.Path ) );
        var primary = inspection.Primary;
        var backup = inspection.Backup;
        var summary = inspection.FromBackup ? backup : primary;
        output.WriteLine( "Status: " + (primary.Success ? "saved" : primary.Error!.Value.ToString( )) );
        output.WriteLine( "State: " + StateToken( inspection.State ) );
        if ( inspection.Summary is { } selected )
        {
            var session = selected.Session;
            output.WriteLine( "Summary source: " + (inspection.FromBackup ? "backup" : "primary") );
            output.WriteLine( "Schema: " + summary.SchemaVersion!.Value.ToString( CultureInfo.InvariantCulture ) );
            output.WriteLine( "Name: " + EscapeValue( session.Info.Name ) );
            output.WriteLine( "Id: " + session.Info.Id.ToString( ServicesTokens.GuidFormats.Hyphenated ) );
            output.WriteLine( "Revision: " + selected.Revision.ToString( CultureInfo.InvariantCulture ) );
            output.WriteLine( "Saved UTC: " + selected.SavedAtUtc.ToString( LocalNames.O, CultureInfo.InvariantCulture ) );
            output.WriteLine( "Active board: " + EscapeValue( session.Document.ActiveBoard.Name ) );
            output.WriteLine( "Active page: " + EscapeValue( session.Document.Active.Name ) );
            output.WriteLine( "Boards: " + session.Document.Boards.Length.ToString( CultureInfo.InvariantCulture ) );
            output.WriteLine( "Pages: " + session.Document.Scenes.Length.ToString( CultureInfo.InvariantCulture ) );
            output.WriteLine( "Shapes: " +
                              session
                                  .Document.Scenes.Sum( page => page.Shapes.Length )
                                  .ToString( CultureInfo.InvariantCulture ) );

            output.WriteLine( "Undo: " +
                              session
                                  .Histories.Values.Sum( history => history.Undo.Length )
                                  .ToString( CultureInfo.InvariantCulture ) );

            output.WriteLine( "Redo: " +
                              session
                                  .Histories.Values.Sum( history => history.Redo.Length )
                                  .ToString( CultureInfo.InvariantCulture ) );

            output.WriteLine( "Assets directory: " + EscapeValue( Path.Combine( Path.GetDirectoryName( store.Path )!, selected.AssetsDir ) ) );
            output.WriteLine( "Missing images: " + (inspection.MissingImages?.ToString( CultureInfo.InvariantCulture ) ?? "unknown") );
            foreach ( var board in session.Document.Boards )
            {
                output.WriteLine( "Board: " +
                                  EscapeValue( board.Name ) +
                                  " | Pages: " +
                                  session
                                      .Document.Scenes.Count( page => page.Board == board.Id )
                                      .ToString( CultureInfo.InvariantCulture ) );
            }
        }

        output.WriteLine( "Backup file: " + EscapeValue( store.Path + ServicesTokens.StorageNames.BackupSuffix ) );
        output.WriteLine( "Backup status: " + (backup.Success ? "saved" : backup.Error!.Value.ToString( )) );
    }

    /// <summary>The saved state as one word or phrase, the classification the overlay's Session info reports too.</summary>
    private static string StateToken( SavedSessionState state ) => state switch
    {
        SavedSessionState.Saved => "saved",
        SavedSessionState.BackupOnly => "backup only",
        SavedSessionState.Unreadable => "unreadable",
        _ => "no file"
    };

    private static int Clear( SessionStore store, StoredSession state, SessionOperations operations, TextWriter output )
    {
        var cleared = SessionClearing.Clear( store, state, operations );
        var result = cleared.Result;
        using var retained = result.Active?.Value;
        if ( !cleared.Cleared )
        {
            var recovery = result.Active is null
                ? "No recovery file was published."
                : "Recovery file: " + EscapeValue( result.Active.Path ) + ConfigTokens.StorageNames.CurrentDirectory;

            throw new InvalidOperationException( "Session clear did not complete; check remaining source artifacts. " +
                                                 recovery +
                                                 " Reason: " +
                                                 (result.Error?.ToString( ) ?? "cleanup pending") +
                                                 ConfigTokens.StorageNames.CurrentDirectory );
        }

        output.WriteLine( "Recovery file: " + EscapeValue( cleared.RecoveryPath ) );
        output.WriteLine( "Cleared saved session and rotation backup; recovery copies remain." );

        return 0;
    }

    private static int ClearTools( SessionStore store, StoredSession state, AppConfig config, SessionOperations operations, TextWriter output )
    {
        using var updated = state with { Session = SessionDefaults.ClearToolState( state.Session, config ) };
        var saved = operations.SaveOrConflict( store, updated );
        using var retained = saved.Active?.Value;
        if ( !saved.Success || saved.ConflictCopy )
        {
            throw new InvalidOperationException( "Saved tool defaults were not reset: " +
                                                 (saved.Error?.ToString( ) ?? "session changed") +
                                                 ConfigTokens.StorageNames.CurrentDirectory );
        }

        output.WriteLine( "Reset saved tool defaults to configuration defaults; boards and history were preserved." );

        return 0;
    }

    private static string EscapeValue( string value )
    {
        var escaped = new StringBuilder( value.Length );
        foreach ( var ch in value )
        {
            escaped.Append( ch switch
            {
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ when char.IsControl( ch ) || ch is '\u2028' or '\u2029' => "\\u" + (( int ) ch).ToString( LocalNames.X4, CultureInfo.InvariantCulture ),
                _ => ch.ToString( )
            } );
        }

        return escaped.ToString( );
    }

    /// <summary>
    /// The session file a launch or a session command uses, resolved once: the command line's path, which it resolved when it read it, else
    /// the configured one, expanded here, else the profile's default. A resolved path is never expanded again, as its text may itself hold a
    /// <c>$</c>.
    /// </summary>
    internal static string SessionTarget( string? commandLine, SessionConfig session, AppPaths paths )
    {
        if ( commandLine is not null )
        {
            return commandLine;
        }

        return session.Path is { } configured ? ConfigPaths.Expand( configured ) : paths.DefaultSession;
    }
}

file static class LocalNames
{
    internal const string O = "O";

    internal const string X4 = "x4";
}
