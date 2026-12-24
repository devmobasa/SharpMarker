using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Updates;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    private readonly HttpClient _updateHttp = setup.Tools.UpdateHttp( );

    private UpdateCheckRecord? _updateRecord;

    private bool _updateConfigInvalid;

    /// <summary>The check running now, in the operation table's update slot; null while none runs.</summary>
    private OperationId? _updateActivity;

    /// <summary>
    /// The newer release the last feed answer found, which the tray offers until a later feed answer says otherwise.
    /// </summary>
    internal AvailableRelease? AvailableRelease { get; private set; }

    /// <summary>Whether an update check is running: one was started and its answer has not arrived.</summary>
    internal bool CheckingUpdates => _updateActivity is not null;

    private string UpdateRecordPath => _paths.UpdateCheckRecord;

    /// <summary>
    /// A manual check ignores the configured interval and automatic opt-in. The environment switch and invalid config disable both.
    /// An automatic check runs only in daemon mode with <c>daemon.updateCheck</c> on, while the overlay
    /// is hidden, and at most once per <c>daemon.updateCheckHours</c>.
    /// </summary>
    internal void CheckUpdates( bool manual )
    {
        var config = _host.Config;
        if ( ReleaseUpdateCheck.IsDisabled || _updateConfigInvalid || ReleaseUpdateCheck.HasInvalidConfiguration( _host.Loaded ) )
        {
            if ( manual )
            {
                if ( ReleaseUpdateCheck.IsDisabled )
                {
                    _controller.Tell( _controller.UiText.AppNotices.UpdateDisabled( ReleaseUpdateCheck.DisableEnvironmentVariable ) );
                }
                else
                {
                    _controller.OfferSettings( _controller.UiText.AppNotices.UpdateSettingsInvalid, RejectedUpdateSetting( ) );
                }
            }

            return;
        }

        if ( CheckingUpdates )
        {
            if ( manual )
            {
                _controller.Tell( _controller.UiText.AppNotices.UpdateAlreadyChecking );
            }

            return;
        }

        if ( !manual &&
             (!_daemonMode ||
              !config.Daemon.UpdateCheck ||
              _host.Overlay is not null ||
              !UpdateRecord.Due( _time.GetUtcNow( ), config.Daemon.UpdateCheckHours )) )
        {
            return;
        }

        _updateActivity = _controller.State.Operations.Admit( OperationSlot.UpdateCheck, _controller.UiText.Operations,
            retryCommand: CommandNames.CheckUpdates ).Id;
        if ( manual )
        {
            _controller.Tell( _controller.UiText.AppNotices.UpdateChecking );
        }

        var build = BuildInfo.Parse( AppBuild.InformationalVersion );
        var bundle = _tools.UpdateBundle;
        var git = _tools.Git;
        var daemon = config.Daemon;
        var http = _updateHttp;

        // The checkout file is read on the worker, beside the network request; the owner hands over only what it holds. A check that fails
        // in a way nobody listed still answers, so it never stays "already checking".
        Jobs.Start( OwnerJob.UpdateCheck, async stop =>
        {
            UpdateResult result;
            try
            {
                var checkout = UpdateCheck.RecordedCheckout( bundle );
                var source = checkout is null ? null : new UpdateCheck( checkout, build.Revision, git );
                result = await new ReleaseUpdateCheck( http, build.Version, daemon, source )
                    .RunAsync( stop )
                    .ConfigureAwait( false );
            }
            catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
            {
                throw;
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                _logger.LogWarning( error, "Update check failed." );
                result = new( new UpdateFailedNotice( new FixedWorkerNotice( WorkerNoticeId.OperationFailed ) ), Failed: true );
            }

            if ( stop.IsCancellationRequested )
            {
                return;
            }

            _post( new UpdateChecked( result, manual ) );
        } );
    }

    private ConfiguratorFieldTarget RejectedUpdateSetting( )
    {
        foreach ( var issue in _host.Loaded.Issues )
        {
            if ( issue.Key is { } key && key.StartsWith( UpdateNames.SettingPrefix, StringComparison.Ordinal ) &&
                 ConfiguratorFieldTarget.Parse( key ) is { } target )
            {
                return target;
            }
        }

        return ConfiguratorFieldTarget.UpdateInterval;
    }

    private UpdateCheckRecord UpdateRecord => _updateRecord ??= UpdateCheckRecord.Load( UpdateRecordPath );

    /// <summary>Forgets the check record read from disk, so the next check reads the file again. Tests rewrite the file between checks.</summary>
    internal void ForgetUpdateRecord( ) => _updateRecord = null;

    /// <summary>
    /// A manual success shows on the overlay or as a notification. Automatic checks announce each release or source revision once, while
    /// <c>daemon.updateNotify</c> is on; one held back stays unannounced, so turning it on later still announces it.
    /// </summary>
    private void ShowUpdateResult( UpdateChecked update )
    {
        // The check has ended once its answer arrives; the operation it held completes below.
        var activity = _updateActivity;
        _updateActivity = null;
        var result = update.Result;
        if ( !result.Failed && result.Warning is null )
        {
            _controller.ConfigurePaletteUpdate( new( _time.GetUtcNow( ), result.Available ) );
        }

        var record = UpdateRecord;
        var notify = _host.Config.Daemon.UpdateNotify;
        var announce = result.Available is { } available && !record.WasAnnounced( available );
        RememberRelease( result );
        var encoded = record.Remember( _time.GetUtcNow( ), !update.Manual && notify && announce ? result.Available : null );
        WriteUpdateRecord( record, encoded );
        if ( result.Failed || result.Warning is not null )
        {
            _logger.LogInformation( "{UpdateCheckMessage}", result.Warning?.Diagnostic ?? result.Feedback.Diagnostic );
        }

        var message = result.Feedback.Format( _controller.UiText );
        if ( activity is { } operation )
        {
            _controller.State.Operations.Complete( operation, out _, result.Failed ? message : null );
        }

        // An automatic check fails quietly; one the user asked for always answers.
        if ( result.Failed && !update.Manual )
        {
            return;
        }

        if ( !update.Manual )
        {
            if ( notify && announce )
            {
                Notify( message );
            }

            return;
        }

        if ( _host.Overlay is not { } overlay )
        {
            Notify( message );

            return;
        }

        _controller.Tell( message );
        overlay.RequestFrame( );
    }

    /// <summary>
    /// A feed answer decides whether the tray offers a newer release. A failed check, or the source checkout answering after the feed
    /// failed, leaves what is known.
    /// </summary>
    private void RememberRelease( UpdateResult result )
    {
        if ( result.Failed || result.Warning is not null )
        {
            return;
        }

        AvailableRelease = null;
        if ( result.Feedback is ReleaseAvailableNotice release )
        {
            AvailableRelease = new( release.Candidate, release.Page );
        }
    }

    /// <summary>
    /// Publishes the check record, with its fsync, on the settings worker, in order with the other settings writes; the owner, which may be
    /// drawing, keeps only the record in memory. Shutdown waits for the settings worker.
    /// </summary>
    private void WriteUpdateRecord( UpdateCheckRecord record, byte[] encoded ) => _host.QueueSettingsWork( ( ) => record.Write( encoded ) );

    private void Notify( string message ) =>
        Notifications.Send( _controller.UiText.AppNotices.UpdateTitle, message );
}

file static class UpdateNames
{
    internal const string SettingPrefix = "daemon.update";
}
