using SharpMarker.Domain;

namespace SharpMarker.Desktop;

/// <summary>
/// Startup session opening, one-time migration of legacy checkpoints, and recovery-copy notices.
/// </summary>
internal sealed partial class PreviewRecovery : IDisposable
{
    private readonly IPreviewRecoveryHost _host;

    private readonly PreviewSession _session;

    private readonly bool _profileAvailable;

    private readonly bool _windowedSample;

    private Task? _closing;

    private RecoveryStart _recoveryStart;

    internal PreviewRecovery(
        IPreviewRecoveryHost host,
        PreviewSession session,
        PreviewSettingsQueue settingsSaves,
        bool profileAvailable,
        bool windowedSample,
        TimeProvider time )
    {
        _host = host;
        _session = session;
        _settingsSaves = settingsSaves;
        _profileAvailable = profileAvailable;
        _windowedSample = windowedSample;
        _time = time;
    }

    private readonly TimeProvider _time;

    /// <summary>The panel's line that tells what startup opened or reported.</summary>
    private string Status
    {
        get => _host.RecoveryStatus;
        set => _host.RecoveryStatus = value;
    }

    internal RecoveryStart Start => _recoveryStart;

    /// <summary>Waits for a busy action, migrates any legacy checkpoint, and opens the default session.</summary>
    internal Task InitializeAsync( ) => _host.RunWhenIdleAsync( StartRecoveryAsync );

    internal Task CloseAsync( bool forQuit = false )
    {
        var closing = _closing ??= DrainAndCloseAsync( );

        return forQuit ? WaitForQuitDrainAsync( closing ) : closing;
    }

    private async Task WaitForQuitDrainAsync( Task closing )
    {
        try
        {
            await closing.WaitAsync( TimeSpan.FromSeconds( RecoveryShutdownTiming.DrainSeconds ), _time );
        }
        catch ( TimeoutException )
        {
            // Quit can proceed while an in-flight startup read finishes and releases its lease.
        }
    }

    private async Task DrainAndCloseAsync( )
    {
        _recoveryClosed = true;
        await _startup
            .ConfigureAwait( ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing );
    }

    public void Dispose( ) => _ = CloseAsync( );

    /// <summary>Stops pending startup work during logout or restart; final saving runs on the session saver first.</summary>
    internal void CloseForSystemShutdown( ) => _recoveryClosed = true;

    internal Session WithRestoreTools( Session drawing )
    {
        if ( _session.Controller.State.Config.Session.RestoreToolState )
        {
            return drawing;
        }

        return drawing with { Tools = _session.Snapshot.Tools, RecentColors = _session.Snapshot.RecentColors };
    }

    private bool HasWorkDuringRecoveryWait => !_windowedSample && _session.HasChanges ||
        _session.Controller.HasGesture || _session.Controller.Router.AcceptsText;

    private PreviewFailures Failures => _session.Links.Failures;

    private HostRecoveryText Text => _session.Controller.UiText.HostRecovery;

    private string Describe( Exception error ) => PreviewFileIO.Describe( error, _session.Controller.UiText );
}

internal static class RecoveryShutdownTiming
{
    internal const int DrainSeconds = 2;
}

/// <summary>Startup holds the panel while opening the default session and can wait for an unreadable profile before trying again.</summary>
internal enum RecoveryStart
{
    NotStarted,
    AwaitingProfile,
    Restoring,
    Finished
}
