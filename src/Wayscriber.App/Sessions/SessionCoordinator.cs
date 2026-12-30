using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Foundation;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Notices;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Interaction.Sessions;
using Wayscriber.Services;
using Wayscriber.Services.Images;
using Wayscriber.Services.Persistence;

namespace Wayscriber.App;

/// <summary>
/// The session's owner on the owner thread: it drives <see cref="SessionPersistence"/>'s saves (autosave, the hide save, an explicit
/// save and the final one), runs the session panel's file operations and adopts what they open, keeps the recent list and the recovery
/// notices, and says whether the last save failed. <see cref="ActiveApplication"/> composes the persistence and restores the session
/// before the controller exists; the coordinator takes it from there.
/// </summary>
internal sealed partial class SessionCoordinator(
    OwnerContext context,
    SessionPersistence persistence,
    FailureGateway failures,
    SessionHome home,
    Task startupScan,
    ImageDecodeSlot decodeSlot,
    Func<HelperCommand?> sessionPicker,
    ApplicationLanguages languages ) : IOwnerParticipant
{
    /// <summary>How long the shutdown waits for the notification of lost edits, beyond its budget, which the failed saves may have used up.</summary>
    private static readonly TimeSpan LostNoticeWait = TimeSpan.FromSeconds( 3 );

    private readonly InteractionController _controller = context.Controller;

    private readonly Action<OwnerResult> _post = context.Post;

    private readonly OperationWorkers _workers = context.Workers;

    private readonly ILogger _logger = context.Logger;

    private readonly AppPaths _paths = context.Paths;

    private readonly IOwnerHost _host = context.Host;

    private readonly SessionPersistence _persistence = persistence;

    private readonly FailureGateway _failures = failures;

    private readonly SessionHome _home = home;

    private readonly ImageDecodeSlot _imageDecodeSlot = decodeSlot;

    private readonly Func<HelperCommand?> _sessionPicker = sessionPicker;

    /// <summary>A hide owes a save of what was shown, which waits until no session file operation is under way.</summary>
    private bool _hideSavePending;

    /// <summary>The last session file switch reported that the save of the session it left failed; the next save completion decides again.</summary>
    private bool _switchSaveFailed;

    internal RecoveryNotices Recoveries { get; } = new( startupScan, context.Logger );

    /// <summary>
    /// Whether the last save failed: the session's own save, or the save of the session a file operation switched away from. The held save
    /// failure is current only while this holds, and it decides the exit code.
    /// </summary>
    internal bool SaveFailed => _persistence.SaveFailed || _switchSaveFailed;

    /// <summary>
    /// A session file operation waits for the save in flight, runs, or hands its delivery over; meanwhile no other save may start, so none
    /// can start between the end of its worker and the adoption of what it opened.
    /// </summary>
    private bool FileOperationRunning => _stage != SessionFileStage.Idle;

    /// <summary>The one rule for an autosave or a deadline of one: saving is on, and no session file operation is under way.</summary>
    private bool MayAutosave => !FileOperationRunning && _host.Config.Session.Save;

    public bool TryHandle( Effect effect )
    {
        switch ( effect )
        {
            case SessionFileAccepted accepted:
                AcceptSessionFile( accepted );

                return true;
            case SessionFileRequest request:
                RequestSessionFile( request );

                return true;
            case DismissRecoveries:
                Recoveries.Dismiss( );

                return true;
            case SaveSession save:
                SaveExplicitly( save.Snapshot );

                return true;
            default:
                return false;
        }
    }

    public bool TryHandle( OwnerResult result )
    {
        switch ( result )
        {
            case RecoveriesFound recovered:
                ShowRecoveries( recovered );

                return true;
            case SaveCompleted or PendingAssetsChecked:
                AcceptPersistence( result );

                return true;
            case RecentSessionsFound found:
                ConfigureSessionPanel( found.Recent );

                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// The earlier of when an autosave falls due, while one may run, and when pending images fall due a check, which runs whatever autosave
    /// does.
    /// </summary>
    public TimeSpan? NextDelay( )
    {
        var autosave = MayAutosave ? _persistence.NextDelay( _controller.HasGesture ) : null;
        if ( _persistence.PendingImagesDelay( _controller.PersistenceSnapshot, _controller.MissingImages ) is not { } due )
        {
            return autosave;
        }

        return autosave is { } earlier && earlier < due ? earlier : due;
    }

    /// <summary>After each step, the hide save once it may run, then an autosave that has fallen due.</summary>
    public void AfterStep( )
    {
        FinishHideSave( );
        if ( MayAutosave && _persistence.Due( _controller.HasGesture ) )
        {
            _persistence.Save( _controller.PersistenceSnapshot );
        }
    }

    /// <summary>The session the controller shows now is the one to save: it counts as an edit when it changed.</summary>
    internal void Observe( ) => _persistence.Observe( _controller.PersistenceSnapshot, _controller.MissingImages );

    /// <summary>Pending images fall due a check with the overlay hidden too; <see cref="Observe"/> asks while it is shown.</summary>
    internal void CheckPendingAssets( ) => _persistence.CheckPendingAssets( _controller.PersistenceSnapshot, _controller.MissingImages );

    /// <summary>The overlay hid: what changed in a session it showed is saved, once no session file operation is under way.</summary>
    internal void Hidden( bool activated )
    {
        _hideSavePending = activated && _host.Config.Session.Save;
        if ( FileOperationRunning )
        {
            _logger.LogWarning( "Session file operation is still finishing; hide save deferred until its result is adopted." );
        }

        FinishHideSave( );
    }

    private void FinishHideSave( )
    {
        if ( !_hideSavePending || FileOperationRunning )
        {
            return;
        }

        _hideSavePending = false;
        Observe( );
        _persistence.SaveUnsaved( _controller.PersistenceSnapshot );
    }

    /// <summary>An explicit save; a session file operation under way refuses it, as it does an autosave, since its result replaces the session.</summary>
    private void SaveExplicitly( Session snapshot )
    {
        if ( FileOperationRunning )
        {
            return;
        }

        _persistence.Observe( snapshot );
        _persistence.Save( snapshot, force: true );
    }

    /// <summary>
    /// The final save at shutdown, with saving on, within <paramref name="budget"/>. <paramref name="drain"/> handles every result that has
    /// arrived. When the save fails, the latest edits go to a recovery copy, which is logged. When that fails too, the edits are lost, which a
    /// desktop notification tells: no overlay is left to show it.
    /// </summary>
    internal FinalSave Finish( TimeSpan budget, Action drain, Func<string, string, Task> notify )
    {
        if ( !_host.Config.Session.Save )
        {
            return FinalSave.Saved;
        }

        try
        {
            var recovery = _persistence.Finish( _controller.PersistenceSnapshot, drain, budget );
            if ( recovery is null )
            {
                return FinalSave.Saved;
            }

            _logger.LogError( "Final save did not complete successfully; latest edits were saved separately at {RecoveryPath}.", recovery );

            return FinalSave.Recovered;
        }
        catch ( SessionRecoveryException error )
        {
            _logger.LogError( error, "The latest edits of {SessionPath} are lost; neither the session nor a recovery copy could be saved.",
                _persistence.ActivePath );

            TellLostEdits( error.Reason, notify );

            return FinalSave.Lost;
        }
    }

    private void TellLostEdits( SessionFailureReason reason, Func<string, string, Task> notify )
    {
        var text = _host.LanguageText.Sessions;
        var message = text.EditsLost( Path.GetFileName( _persistence.ActivePath ), text.For( reason ) );

        ShutdownWait.For( notify( text.EditsLostTitle, message ), LostNoticeWait );
    }

    /// <summary>A finished save, or a worker's check of which pending images the session no longer reaches.</summary>
    private void AcceptPersistence( OwnerResult result )
    {
        if ( result is PendingAssetsChecked checkedAssets )
        {
            var accepted = _persistence.Accept( checkedAssets, _controller.PersistenceSnapshot );
            if ( accepted )
            {
                _controller.RemoveMissingImages( checkedAssets.Unreached );
            }

            return;
        }

        var saved = ( SaveCompleted ) result;
        var notice = _persistence.Accept( saved );
        _switchSaveFailed = false;
        if ( notice is not null )
        {
            TellSessionSave( notice, saved.Result );
            LogSaveNotice( notice, saved.Result.Failure );
        }

        if ( saved.Result.Active is not null )
        {
            RefreshStorageCondition( );
            ConfigureSessionPanel( saved.Recent.IsDefault ? _recentSessions : saved.Recent );
        }

        ContinueSessionFile( saved.Result.Success );
    }

    /// <summary>The log gets all of a storage failure: what the notice says, the file and the exception.</summary>
    private void LogSaveNotice( WorkerNotice notice, StorageFailure? failure )
    {
        if ( failure is null )
        {
            _logger.LogWarning( "{Notice}", notice.Diagnostic );

            return;
        }

        _logger.LogWarning( failure.Exception, "{Notice} at {Path}", notice.Diagnostic, failure.Path );
    }

    /// <summary>
    /// Failed saves retain their cause and resolving action. Successful writes keep their ordinary result feedback.
    /// </summary>
    private void TellSessionSave( WorkerNotice notice, SessionOperationResult result )
    {
        var message = notice.Format( _controller.UiText );
        if ( !result.Success )
        {
            var (resolution, field) = SaveResolution( result );
            var named = new SessionSaveConditionNotice( Path.GetFileName( _persistence.ActivePath ), SessionFailureReason.Of( result ), languages );
            _failures.Tell( named, SettingsButton.Session, FailureKind.SessionSave, ( ) => SaveFailed, field, resolution );

            return;
        }

        if ( notice is not SessionStorageWarningNotice )
        {
            _controller.Tell( message );
        }
    }

    internal void RefreshRecoveryConditions( )
    {
        if ( !UsesStorage( _host.Config.Session ) )
        {
            Recoveries.Clear( );
            _controller.ShowRecoveryNotice( 0, "" );

            return;
        }

        var directory = Path.GetDirectoryName( _persistence.ActivePath )!;
        Recoveries.Refresh( new SessionCatalogue( _paths.Catalogue, _persistence.Files ), directory, _paths.StateDirectory, found => _post( found ) );
    }

    private void ShowRecoveries( RecoveriesFound found )
    {
        if ( !UsesStorage( _host.Config.Session ) )
        {
            RefreshRecoveryConditions( );
            if ( found.Revision is { } disabledRevision )
            {
                Recoveries.Failed( disabledRevision );
            }

            return;
        }

        if ( found.Entries is null && found.Revision is { } revision )
        {
            Recoveries.Failed( revision );

            return;
        }

        if ( found.Entries is not { } entries || !Recoveries.Found( entries, found.Revision ) )
        {
            return;
        }

        var condition = string.Join( "\n", Recoveries.Entries.Select( entry => entry.Path ).Order( StringComparer.Ordinal ) );
        _controller.ShowRecoveryNotice( Recoveries.Entries.Count, condition );

        if ( Recoveries.Entries.Count > 0 )
        {
            _logger.LogWarning( "Found {RecoveryCount} independent shutdown recovery sessions.", Recoveries.Entries.Count );
        }
    }

    /// <summary>Whether a launch reads or writes a session file at all.</summary>
    internal static bool UsesStorage( SessionConfig config ) => config is { Save: true } or { RestoreOnStart: true };

    /// <summary>Restores the session at startup, before the owner loop exists; a launch that keeps no session restores none.</summary>
    internal static LoadResult Restore( SessionPersistence persistence, SessionConfig config ) =>
        UsesStorage( config ) ? persistence.Restore( config.RestoreOnStart ) : new( null, LoadError.NotFound );

    /// <summary>The restored session as startup adopts it: with the configured tool defaults when <c>session.restoreToolState</c> is off.</summary>
    internal static Session? RestoredSession( LoadResult restored, AppConfig config )
    {
        if ( restored.Value?.Session is not { } session || config.Session.RestoreToolState )
        {
            return restored.Value?.Session;
        }

        return SessionDefaults.ClearToolState( session, config );
    }

    internal async Task<RemoteCommandReply> SaveAndReport( Session snapshot, UiText text, CancellationToken stop )
    {
        if ( FileOperationRunning )
        {
            return new( RemoteReplyCode.Refused, text.SessionActions.FinishTheCurrentOperationFirst );
        }

        _persistence.Observe( snapshot );
        var result = await _persistence
            .SaveAndReport( snapshot )
            .WaitAsync( stop )
            .ConfigureAwait( false );

        return result is null ? new( RemoteReplyCode.Done ) : new( RemoteReplyCode.Refused, result.Format( text ) );
    }
}
