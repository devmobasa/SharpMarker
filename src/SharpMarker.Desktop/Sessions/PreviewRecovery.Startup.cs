using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Hosting;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewRecovery
{
    private bool _recoveryClosed;

    private Task _startup = Task.CompletedTask;

    private Task StartRecoveryAsync( )
    {
        if ( !CanStartRecovery )
        {
            return Task.CompletedTask;
        }

        _startup = RestoreRecoveryAsync( );

        return _startup;
    }

    private bool CanStartRecovery =>
        !_recoveryClosed && !_host.Quitting && _recoveryStart is RecoveryStart.NotStarted or RecoveryStart.AwaitingProfile;

    private async Task RestoreRecoveryAsync( )
    {
        if ( !_profileAvailable )
        {
            _recoveryStart = RecoveryStart.Finished;
            Status = Text.ProfileUnavailable;

            return;
        }

        var keepCurrentDrawing = OperatingSystem.IsWindows( ) && HasWorkDuringRecoveryWait;
        _recoveryStart = RecoveryStart.Restoring;
        _host.BeginBusy( );
        if ( !keepCurrentDrawing )
        {
            _host.HideOverlay( );
        }

        Status = Text.Restoring;

        try
        {
            await _host.LoadProfileAsync( );
            if ( OperatingSystem.IsWindows( ) && !await ResolveWindowsDefaultAsync( ) )
            {
                _recoveryStart = RecoveryStart.AwaitingProfile;

                return;
            }

            await _session.OfferRecordingRecoveryAsync( );
            if ( _host.Quitting || _recoveryClosed )
            {
                return;
            }

            var ready = await ReadStartupStateAsync( );
            if ( _host.Quitting || _recoveryClosed )
            {
                ready.DefaultOwnership?.Dispose( );

                return;
            }

            keepCurrentDrawing |= OperatingSystem.IsWindows( ) && HasWorkDuringRecoveryWait;
            await AdoptStartupAsync( ready, keepCurrentDrawing );
        }
        catch ( PreviewNoticeException error )
        {
            // Match Linux's immediate refusal model: do not retry in the background when another instance holds the file.
            _recoveryStart = RecoveryStart.Finished;
            Status = Describe( error );
            Failures.Report( PreviewFailureNames.RecoveryStart, error );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            ReportRecoveryUnavailable( error );
        }
        finally
        {
            FinishRecoveryStartup( keepCurrentDrawing );
        }
    }

    private async Task<bool> ResolveWindowsDefaultAsync( )
    {
        if ( !_host.HasProfile || !_session.Preferences.DefaultSessionConfigReadable )
        {
            Status = Text.WaitingForSettings;

            return false;
        }

        var files = _host.SessionFiles;
        if ( files.ResolvedDefaultPath is not null )
        {
            return true;
        }

        try
        {
            var configured = _session.Preferences.Authored.Session.Path;
            var path = await Task.Run( ( ) => WindowsSessionPath.Resolve( files.Paths, configured ) );
            files.SetDefaultPath( path );

            return true;
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            Status = Text.DefaultSessionUnavailable( Describe( error ) );
            if ( error is IOException or UnauthorizedAccessException )
            {
                _host.RequestProfileReload( TimeSpan.FromSeconds( ProfileReloadTiming.WindowsRetrySeconds ) );
            }

            return false;
        }
    }

    /// <summary>Runs on the UI thread before startup opens the default session, so tests can observe or hold an attempt.</summary>
    internal Func<Task>? OpeningStore { get; set; }

    /// <summary>Runs on the worker before acquiring the default session lock, so tests can synchronize startup.</summary>
    internal Func<Task>? StoreOpened { get; set; }

    private async Task<StartupState> ReadStartupStateAsync( )
    {
        if ( OpeningStore is { } opening )
        {
            await opening( );
        }

        var root = _host.StateDirectory;
        var paths = _host.SessionFiles.Paths;
        var defaultPath = OperatingSystem.IsWindows( ) ? _host.SessionFiles.DefaultPath : null;
        var time = _time;
        var storeOpened = StoreOpened;

        return await Task
            .Run( ( ) => OpenStartupStateAsync( root, paths, defaultPath, time, storeOpened ) )
            .ConfigureAwait( false );
    }

    private async Task AdoptStartupAsync( StartupState ready, bool keepCurrentDrawing )
    {
        if ( ready.DefaultOwnership is { } ownership )
        {
            _host.SessionFiles.AdoptDefaultOwnership( ownership );
        }

        var (importWarning, importedName) = ReportImportOutcome( ready.Import );
        var restore = !keepCurrentDrawing && !ready.Import.DiscardedDefault && _session.Controller.State.Config.Session.RestoreOnStart;
        var defaultPath = _host.SessionFiles.DefaultPath;

        if ( restore )
        {
            await OpenStartupSessionAsync( defaultPath, restoreDrawing: true );
        }
        else
        {
            var hasSavedDefault = await RecordHomeInRecentAsync( defaultPath );
            if ( hasSavedDefault )
            {
                _host.StartNewSession( defaultPath );
            }

            if ( !keepCurrentDrawing )
            {
                Status = Text.Ready;
            }
        }

        if ( importedName is not null )
        {
            var baseStatus = string.IsNullOrWhiteSpace( Status ) ? Text.Ready : Status;
            Status = Text.EarlierInRecent( baseStatus, importedName );
        }

        if ( !_host.Quitting )
        {
            _host.SessionFiles.CompleteDefaultRecovery( );
            await ConfigureStartupSessionsAsync( importWarning );
            _host.ScheduleSessionAutosave( );
        }
    }

    private (string? Warning, string? ImportedName) ReportImportOutcome( LegacyCheckpointImportResult import )
    {
        switch ( import.Status )
        {
            case LegacyCheckpointImportStatus.Failed:
                var detail = import.Error ?? "Legacy recovery checkpoint could not be imported.";
                var cause = import.Cause ?? new IOException( detail );
                Failures.Report( PreviewFailureNames.RecoveryStart, cause );
                _session.Controller.Tell( detail );

                return (Text.Unavailable( detail ), null);
            case LegacyCheckpointImportStatus.Imported when import.Entry is { } entry:
                return (null, Path.GetFileName( entry.Path ));
            default:
                return (null, null);
        }
    }

    private async Task<bool> RecordHomeInRecentAsync( string defaultPath )
    {
        var cataloguePath = _host.SessionFiles.Paths.Catalogue;

        return await Task.Run( ( ) =>
        {
            new SessionCatalogue( cataloguePath ).RecordFile( defaultPath );

            return SessionNames.IsSaved( defaultPath );
        } );
    }

    private void ReportRecoveryUnavailable( Exception error )
    {
        Status = Text.Unavailable( Describe( error ) );
        Failures.Report( PreviewFailureNames.RecoveryStart, error );
    }

    private void FinishRecoveryStartup( bool keepCurrentDrawing )
    {
        if ( _recoveryStart == RecoveryStart.Restoring )
        {
            _recoveryStart = RecoveryStart.Finished;
        }

        _host.EndBusy( );
        if ( !_host.Quitting )
        {
            _host.UpdateDrawingStatus( );
            if ( keepCurrentDrawing )
            {
                _host.ScheduleSessionAutosave( );
            }
        }
    }

    private async Task ConfigureStartupSessionsAsync( string? warning )
    {
        var paths = _host.SessionFiles.Paths;
        var sessionPath = _host.SessionFiles.ActivePath;
        var sourceDirectory = Path.GetDirectoryName( _host.DrawingPath ?? sessionPath )!;
        var defaultDirectory = Path.GetDirectoryName( _host.SessionFiles.DefaultPath )!;
        var found = await Task.Run( ( ) =>
        {
            var catalogue = new SessionCatalogue( paths.Catalogue );
            var notices = FindRecoveryNotices( catalogue, paths.StateDirectory, paths.SessionsDirectory, sourceDirectory, defaultDirectory );

            return (Notices: notices, Recent: PreviewSessionFiles.Recent( catalogue ), Copies: SessionStore.InspectDamagedCopies( sessionPath ));
        } );
        if ( _host.Quitting )
        {
            return;
        }

        _recoveryNotices = found.Notices;
        _session.ShowRecoveryNotices( _recoveryNotices.Length );
        var windows = OperatingSystem.IsWindows( );
        var name = Path.GetFileNameWithoutExtension( windows ? sessionPath : _host.DrawingPath ) ?? Text.UntitledSession;
        var atHome = !_host.IsNewSession && (windows ? _host.SessionFiles.AtDefault : _host.DrawingPath is null);
        _session.Controller.ConfigureSessions( new( name,
            Recent: found.Recent, FileOperationsAvailable: true, AtHome: atHome )
        { DamagedCopies = found.Copies } );

        if ( warning is not null )
        {
            Status = string.IsNullOrWhiteSpace( Status ) ? warning : Status + " " + warning;
        }
    }

    private async Task OpenStartupSessionAsync( string path, bool restoreDrawing )
    {
        var files = _host.SessionFiles;
        using var captured = files.Capture( _session.Snapshot );
        var policy = SessionStorePolicy.From( _session.Controller.State.Config );
        var work = files.Prepare( captured, SessionFileAction.Open, path, null, policy, CancellationToken.None, startup: true );

        using var delivery = await Task.Run( work );
        if ( _host.Quitting )
        {
            return;
        }

        if ( !delivery.Result.Success || delivery.Result.Active is not { } active )
        {
            ReportStartupOpenFailure( path, delivery.Result );

            return;
        }

        _host.AdoptStartupDelivery( delivery );
        if ( !restoreDrawing )
        {
            return;
        }

        var drawing = OperatingSystem.IsWindows( ) ? policy.LimitHistory( active.Value.Session ) : active.Value.Session;
        _session.Restore( WithRestoreTools( drawing ) );
        _host.DrawingPath = files.IsDefault( active.Path ) ? null : active.Path;
        _host.RefreshBackupCondition( );
        Status = Text.ReopenedSession;
    }

    private void ReportStartupOpenFailure( string path, SessionOperationResult result )
    {
        if ( result.LoadError == LoadError.NotFound )
        {
            Status = Text.Ready;

            return;
        }

        if ( result.Error == SessionOperationError.Locked )
        {
            Status = Text.DefaultSessionOwned;
            _session.Controller.Tell( Text.DefaultSessionOwned );

            return;
        }

        Status = Text.Unavailable( SessionFailureReason.Of( result ).Name );
        _host.StartNewSession( path );
        _host.ReportUnopenedSession( path, result );
    }

    private static async Task<StartupState> OpenStartupStateAsync(
        string root,
        AppPaths paths,
        string? defaultPath,
        TimeProvider time,
        Func<Task>? storeOpened )
    {
        var import = LegacyCheckpointImporter.Import( root, paths, time: time );
        if ( storeOpened is not null )
        {
            await storeOpened( )
                .ConfigureAwait( false );
        }

        IDisposable? defaultOwnership = null;
        if ( defaultPath is not null )
        {
            defaultOwnership = AcquireDefaultOwnership( defaultPath );
        }

        return new( import, defaultOwnership );
    }

    private static IDisposable AcquireDefaultOwnership( string path )
    {
        try
        {
            WindowsSessionPath.RequireAvailable( path, checkLiveLease: false );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            throw new PreviewNoticeException(
                text => text.HostRecovery.DefaultSessionUnusable( PreviewFileIO.Describe( error, text ) ), error );
        }

        return SessionStore.TryAcquireOwnership( path ) ??
            throw new PreviewNoticeException( static text => text.HostRecovery.DefaultSessionOwned );
    }

    private sealed record StartupState( LegacyCheckpointImportResult Import, IDisposable? DefaultOwnership );
}
