using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewRecovery
{
    private IDisposable? _recoveryLeaseRetry;

    private int _recoveryLeaseRetrySeconds = 1;

    private bool _recoveryClosed;

    /// <summary>The lease retry that the newest timer tick started; a test awaits it to see everything that tick did.</summary>
    internal Task LeaseRetry { get; private set; } = Task.CompletedTask;

    private bool CanRetryRecoveryLease => !_recoveryClosed && !_host.Quitting && _recoveryStart == RecoveryStart.AwaitingLease;

    private void ScheduleRecoveryLeaseRetry( )
    {
        if ( !CanRetryRecoveryLease || _recoveryLeaseRetry is not null )
        {
            return;
        }

        var delay = TimeSpan.FromSeconds( _recoveryLeaseRetrySeconds );
        _recoveryLeaseRetrySeconds = Math.Min( _recoveryLeaseRetrySeconds * 2, MaximumRecoveryLeaseRetrySeconds );
        // A tick that is already queued when Quit stops the timer still runs, and finds recovery closed.
        _recoveryLeaseRetry = _time.CreateTimer( _ => Dispatcher.UIThread.Post( ( ) => LeaseRetry = RetryRecoveryLeaseAsync( ) ), null, delay,
            Timeout.InfiniteTimeSpan );
    }

    private async Task RetryRecoveryLeaseAsync( )
    {
        _recoveryLeaseRetry = null;
        if ( !CanRetryRecoveryLease || _host.QuitPending || _host.Busy )
        {
            ScheduleRecoveryLeaseRetry( );

            return;
        }

        StartupRecovery? opened = null;
        try
        {
            opened = await ReadStartupRecoveryAsync( );
            await ResumeRecoveryWithLeaseAsync( opened );
        }
        catch ( WindowsPreviewRecoveryBusyException )
        {
            // Another process still owns the lease. Leave the controls and the current drawing alone between attempts.
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            if ( CanRetryRecoveryLease )
            {
                _recoveryStart = RecoveryStart.Finished;
                ReportRecoveryUnavailable( error );
            }
        }
        finally
        {
            if ( opened is not null && !ReferenceEquals( opened.Store, _store ) )
            {
                await opened.Store.DisposeAsync( );
                opened.DefaultOwnership?.Dispose( );
            }

            ScheduleRecoveryLeaseRetry( );
        }
    }

    private async Task ResumeRecoveryWithLeaseAsync( StartupRecovery ready )
    {
        if ( !CanRetryRecoveryLease || _host.QuitPending || _host.Busy )
        {
            return;
        }

        var keepCurrentDrawing = HasWorkDuringRecoveryWait;
        _recoveryStart = RecoveryStart.Restoring;
        _host.BeginBusy( );
        if ( !keepCurrentDrawing )
        {
            _host.HideOverlay( );
        }

        var revealEpoch = _lifecycle.Epoch;
        var showInk = false;
        try
        {
            showInk = await AdoptRecoveryAsync( ready, keepCurrentDrawing );
        }
        catch ( Exception error ) when ( PreviewFileIO.IsFileActionError( error ) )
        {
            ReportRecoveryUnavailable( error );
        }
        finally
        {
            FinishRecoveryStartup( keepCurrentDrawing );
        }

        if ( showInk && _revealRecoveredInk && _lifecycle.IsCurrent( revealEpoch ) )
        {
            _host.ShowRecoveredInk( );
        }
    }

    private void StopRecoveryLeaseRetry( )
    {
        _recoveryClosed = true;
        _recoveryLeaseRetry?.Dispose( );
        _recoveryLeaseRetry = null;
    }

    private const int MaximumRecoveryLeaseRetrySeconds = 8;
}
