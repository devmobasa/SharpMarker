using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>Session load, save and file-operation refusals, with a separate invariant diagnostic entry point.</summary>
internal abstract class SessionFailureText
{
    internal abstract IReadOnlyDictionary<LoadError, string> LoadErrors { get; }

    internal abstract IReadOnlyDictionary<SaveError, string> SaveErrors { get; }

    internal abstract IReadOnlyDictionary<SessionOperationError, string> OperationErrors { get; }

    /// <summary>What to say when the storage failure's cause is known, in place of the plain read or write error.</summary>
    internal abstract IReadOnlyDictionary<StorageFailureCause, string> StorageCauses { get; }

    internal abstract string EditsLostTitle { get; }

    /// <summary>What a desktop notification says when the overlay has closed and no file holds the latest edits.</summary>
    internal abstract string EditsLost( string file, string reason );

    internal static string FormatOperation( SessionFileDelivery delivery, UiText text, SessionFailureText failures )
    {
        var result = delivery.Result;
        if ( delivery.Action == SessionFileAction.RemoveDamagedCopies )
        {
            return SessionErrorNotices.DamagedCopyCleanup( result ).Format( text );
        }

        if ( !result.Success )
        {
            return FormatFailure( result, SessionFailureReason.Of( result ), RefusedClearRecovery( delivery ), text, failures );
        }

        return FormatPublication( OperationSummary( delivery, text, failures ), result, text );
    }

    internal static WorkerNotice? FailureFeedback( SessionFileDelivery delivery )
    {
        var result = delivery.Result;
        if ( result.Success )
        {
            return null;
        }

        if ( delivery.Action == SessionFileAction.RemoveDamagedCopies )
        {
            return SessionErrorNotices.DamagedCopyCleanup( result );
        }

        return new FileFailureNotice( result with { Active = null, Failure = null }, SessionFailureReason.Of( result ), RefusedClearRecovery( delivery ) );
    }

    private static string? RefusedClearRecovery( SessionFileDelivery delivery ) =>
        delivery.Action == SessionFileAction.Clear && delivery.Result.Active?.Path == delivery.RecoveryPath ? delivery.RecoveryPath : null;

    private static string FormatFailure( SessionOperationResult result, SessionFailureReason reason, string? recovery, UiText text,
        SessionFailureText failures )
    {
        var notice = text.AppNotices.SessionFailed( failures.For( reason ) );

        return recovery is null ? FormatPublication( notice, result, text ) : text.Sessions.ClearRefusedAtRecovery( notice, recovery );
    }

    private static string FormatPublication( string notice, SessionOperationResult result, UiText text )
    {
        var deferred = result is { CleanupPending: true } or { CatalogueDeferred: true };
        if ( Path.GetFileName( result.ConflictPath ) is { } copy )
        {
            return deferred ? text.AppNotices.SessionConflictDeferredCleanup( notice, copy ) : text.AppNotices.SessionConflictCopy( notice, copy );
        }

        return deferred ? text.AppNotices.SessionDeferredCleanup( notice ) : notice;
    }

    private static string OperationSummary( SessionFileDelivery delivery, UiText text, SessionFailureText failures ) => delivery.Action switch
    {
        SessionFileAction.New => text.AppNotices.SessionCreated,
        SessionFileAction.Open => text.AppNotices.SessionOpened,
        SessionFileAction.SaveAs => text.AppNotices.SessionSavedAs( delivery.Result.Active?.Value.Session.Info.Name ),
        SessionFileAction.Rename => text.AppNotices.SessionRenamed( delivery.Result.Active?.Value.Session.Info.Name ),
        SessionFileAction.Sanitized => text.AppNotices.SanitizedCopySaved( Path.GetFileName( delivery.Result.Active?.Path ), VisualWarning( delivery, text ) ),
        SessionFileAction.Home => text.Sessions.ReturnedTo( HomeName( delivery, text ) ),
        SessionFileAction.Info => text.Sessions.Describe( Summary( delivery, failures ) ),
        SessionFileAction.RestoreRecent when !delivery.RecentRestored => text.RuntimeNotices.NothingToUndo,
        SessionFileAction.RestoreRecent => text.Feedback.Results[ResultTextKey.RecentRestored],
        SessionFileAction.Clear => text.Sessions.Cleared( Path.GetFileNameWithoutExtension( delivery.Result.Active?.Path ) ?? "",
            Path.GetFileName( delivery.RecoveryPath ) ?? "" ),
        _ => text.AppNotices.RecentSessionRemoved
    };

    /// <summary>What Info read, with why the root could not be read in the selected language, or nothing saved when no file was read.</summary>
    private static SessionFileSummary Summary( SessionFileDelivery delivery, SessionFailureText failures )
    {
        var summary = delivery.Summary ?? new( Path.GetFileNameWithoutExtension( delivery.Result.Active?.Path ) ?? "", null, null );

        return delivery.SummaryError is { } error ? summary with { Reason = failures.LoadErrors[error] } : summary;
    }

    /// <summary>Home as Wayscriber names it: the session chosen at launch, or the default session.</summary>
    private static string HomeName( SessionFileDelivery delivery, UiText text ) =>
        delivery.HomeNamed ? Path.GetFileNameWithoutExtension( delivery.Result.Active?.Path ) ?? "" : text.Sessions.DefaultSession;

    private static string VisualWarning( SessionFileDelivery delivery, UiText text )
    {
        if ( delivery.VisualOnlyModes.IsEmpty )
        {
            return "";
        }

        var modes = string.Join( ", ", delivery.VisualOnlyModes.Select( mode => text.Workers.Messages[
            mode == RedactionMode.Blur ? WorkerNoticeId.VisualBlur : WorkerNoticeId.VisualPixelate] ) );

        return text.AppNotices.VisualOnlyWarning( modes );
    }

    internal string For( SessionFailureReason reason )
    {
        if ( reason.Operation == SessionOperationError.SavedNotFlushed )
        {
            return OperationErrors[SessionOperationError.SavedNotFlushed];
        }

        if ( reason.IsStorage && StorageCauses.TryGetValue( reason.Cause, out var cause ) )
        {
            return cause;
        }

        if ( reason.Save is { } save )
        {
            return SaveErrors[save];
        }

        if ( reason.Load is { } load )
        {
            return LoadErrors[load];
        }

        return OperationErrors[reason.Operation ?? SessionOperationError.Io];
    }

    private sealed record FileFailureNotice( SessionOperationResult Result, SessionFailureReason Reason, string? ClearRecoveryPath ) : WorkerNotice
    {
        public override string Format( UiText text ) => FormatFailure( Result, Reason, ClearRecoveryPath, text, InLanguageOf( text ) );
    }

    /// <summary>A failed save in the words of its card, without the file name; the log gets the reason's name instead.</summary>
    internal sealed record SaveFailureNotice( SessionFailureReason Reason ) : WorkerNotice
    {
        public override string Format( UiText text ) => text.Workers.SessionSaveFailed( InLanguageOf( text ).For( Reason ) );

        protected override string FormatDiagnostic( UiText text ) => text.Workers.SessionSaveFailed( Reason.Name );
    }

    private static SessionFailureText InLanguageOf( UiText text )
    {
        var selection = ApplicationLanguages.Shipped
            .ForLaunch( text.Language )
            .Resolve( UiLanguageNames.Automatic );

        return selection.Text.Sessions;
    }
}

internal sealed class EnglishSessionFailureText : SessionFailureText
{
    private const long RootMebibytes = StorageLimits.SessionRootBytes / (1024 * 1024);

    private readonly string _editsLost;

    internal EnglishSessionFailureText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        LoadErrors = BuildLoads( transform );
        SaveErrors = BuildSaves( transform );
        OperationErrors = BuildOperations( transform );
        StorageCauses = BuildCauses( transform );
        EditsLostTitle = transform( "Latest changes not saved" );
        _editsLost = transform( "Wayscriber closed but could not save {0} or a recovery copy: {1}" );
    }

    internal override IReadOnlyDictionary<LoadError, string> LoadErrors { get; }

    internal override IReadOnlyDictionary<SaveError, string> SaveErrors { get; }

    internal override IReadOnlyDictionary<SessionOperationError, string> OperationErrors { get; }

    internal override IReadOnlyDictionary<StorageFailureCause, string> StorageCauses { get; }

    internal override string EditsLostTitle { get; }

    internal override string EditsLost( string file, string reason ) => string.Format( CultureInfo.InvariantCulture, _editsLost, file, reason );

    private static FrozenDictionary<LoadError, string> BuildLoads( Func<string, string> transform ) =>
        new Dictionary<LoadError, string>
        {
            [LoadError.InvalidJson] = transform( "the file is not valid JSON" ),
            [LoadError.WrongKind] = transform( "the file is not a Wayscriber session" ),
            [LoadError.UnsupportedSchema] = transform( "the session requires a newer version" ),
            [LoadError.UnsafeAssetsDirectory] = transform( "the session's image folder is unsafe" ),
            [LoadError.InvalidGeometry] = transform( "the session contains invalid drawing data" ),
            [LoadError.InvalidDocument] = transform( "the session contains invalid drawing data" ),
            [LoadError.MissingAsset] = transform( "a session image is missing" ),
            [LoadError.AssetLimit] = transform( "session images exceed the size limit" ),
            [LoadError.Locked] = transform( "the session is open in another instance" ),
            [LoadError.NotFound] = transform( "the session file was not found" ),
            [LoadError.TooLarge] = LoadSizeLimit( transform ),
            [LoadError.Io] = transform( "could not read session files" ),
        }.ToFrozenDictionary( );

    private static FrozenDictionary<SaveError, string> BuildSaves( Func<string, string> transform ) =>
        new Dictionary<SaveError, string>
        {
            [SaveError.Locked] = transform( "the session is open in another instance" ),
            [SaveError.Conflict] = transform( "the session changed on disk; reopen it before saving" ),
            [SaveError.InvalidExisting] = transform( "the existing session is invalid; use Save As" ),
            [SaveError.MissingAsset] = transform( "a session image is missing; retry it or remove it" ),
            [SaveError.AssetLimit] = transform( "session images exceed the size limit" ),
            [SaveError.InvalidDocument] = transform( "the drawing contains invalid data" ),
            [SaveError.TooLarge] = SaveSizeLimit( transform ),
            [SaveError.FileSizeCap] = transform( "the session file would exceed Max file size in Settings; raise it or move some pages to another session" ),
            [SaveError.Io] = transform( "could not write session files" ),
        }.ToFrozenDictionary( );

    private static FrozenDictionary<SessionOperationError, string> BuildOperations( Func<string, string> transform ) =>
        new Dictionary<SessionOperationError, string>
        {
            [SessionOperationError.DestinationExists] = transform( "that name already exists; choose another name" ),
            [SessionOperationError.SourceChanged] = transform( "the original changed on disk; reopen it before renaming" ),
            [SessionOperationError.Locked] = transform( "the session is open in another instance" ),
            [SessionOperationError.InvalidName] = transform( "choose a valid session name" ),
            [SessionOperationError.SaveFailed] = transform( "the session could not be saved" ),
            [SessionOperationError.LoadFailed] = transform( "the session could not be opened" ),
            [SessionOperationError.Io] = transform( "could not read or write session files" ),
            [SessionOperationError.SavedNotFlushed] = transform( "publication could not be confirmed; check the saved copy before retrying" ),
        }.ToFrozenDictionary( );

    private static FrozenDictionary<StorageFailureCause, string> BuildCauses( Func<string, string> transform ) =>
        new Dictionary<StorageFailureCause, string>
        {
            [StorageFailureCause.DiskFull] = transform( "the disk is full; free some space" ),
            [StorageFailureCause.NotPermitted] = transform( "Wayscriber has no permission to use the session's file or folder" ),
            [StorageFailureCause.FolderMissing] = transform( "the session's folder no longer exists" ),
        }.ToFrozenDictionary( );

    private static string LoadSizeLimit( Func<string, string> transform )
    {
        var format = transform( "the session file is larger than the {0} MiB limit" );

        return string.Format( CultureInfo.InvariantCulture, format, RootMebibytes );
    }

    private static string SaveSizeLimit( Func<string, string> transform )
    {
        var format = transform( "the session would exceed the {0} MiB file limit; move some pages to another session" );

        return string.Format( CultureInfo.InvariantCulture, format, RootMebibytes );
    }
}
