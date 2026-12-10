using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed record SessionListing( string Path, bool Save, bool RestoreOnStart, string State, string Status, string BackupPath, string BackupStatus,
    SessionListingSummary? Summary )
{
    public int Version => CliOutput.Version;

    internal static int Print( SessionStore store, SessionConfig config, SessionInspection inspection, LaunchOptions options, TextWriter output )
    {
        var error = InfoError( inspection );
        if ( error is { } failed )
        {
            return CliOutput.Fail( true, CliErrorCode.Refused, FailureMessage( options.Language, failed ), CliExit.Failed, output: output );
        }

        var backup = store.Path + SharpMarker.Services.StorageNames.BackupSuffix;
        var result = new SessionListing( store.Path, config.Save, config.RestoreOnStart, CliOutput.Token( inspection.State ),
            StatusToken( inspection.Primary.Error ), backup, StatusToken( inspection.Backup.Error ), SessionListingSummary.From( store, inspection ) );
        CliOutput.Write( output, result, context => context.SessionListing );

        return CliExit.Done;
    }

    internal static LoadError? InfoError( SessionInspection inspection ) =>
        Failure( inspection.Primary.Error ) ?? Failure( inspection.Backup.Error );

    internal static string FailureMessage( string? language, LoadError error )
    {
        var faults = ApplicationLanguages.Shipped.ForLaunch( language ).Resolve( UiLanguageNames.Automatic ).Text.Sessions;

        return CliText.For( language ).Format( CliCaption.SessionInfoFailed, faults.LoadErrors[error] );
    }

    private static LoadError? Failure( LoadError? error ) => error == LoadError.NotFound ? null : error;

    private static string StatusToken( LoadError? error ) => error is { } value ? CliOutput.Token( value ) : StatusNames.Saved;

    private static class StatusNames
    {
        internal const string Saved = "saved";
    }
}

internal sealed record SessionListingSummary( string Source, int Schema, string Name, Guid Id, long Revision, DateTimeOffset SavedUtc,
    string ActiveBoard, string ActivePage, int Boards, int Pages, int Shapes, int Undo, int Redo, string AssetsDirectory, int? MissingImages,
    SessionListingBoard[] BoardPages )
{
    private const string Backup = "backup";

    private const string Primary = "primary";

    internal static SessionListingSummary? From( SessionStore store, SessionInspection inspection )
    {
        if ( inspection.Summary is not { } selected )
        {
            return null;
        }

        var session = selected.Session;
        var doc = session.Document;
        var schema = (inspection.FromBackup ? inspection.Backup : inspection.Primary).SchemaVersion!.Value;
        var assets = Path.Combine( Path.GetDirectoryName( store.Path )!, selected.AssetsDir );
        var boards = doc.Boards
            .Select( board => new SessionListingBoard( board.Name, doc.Scenes.Count( page => page.Board == board.Id ) ) )
            .ToArray( );

        return new( inspection.FromBackup ? Backup : Primary, schema, session.Info.Name, session.Info.Id, selected.Revision, selected.SavedAtUtc,
            doc.ActiveBoard.Name, doc.Active.Name, doc.Boards.Length, doc.Scenes.Length, doc.Scenes.Sum( page => page.Shapes.Length ),
            session.Histories.Values.Sum( history => history.Undo.Length ), session.Histories.Values.Sum( history => history.Redo.Length ),
            assets, inspection.MissingImages, boards );
    }
}

internal sealed record SessionListingBoard( string Name, int Pages );
