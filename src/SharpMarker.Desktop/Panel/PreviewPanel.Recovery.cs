using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

/// <summary>The panel's entry points to automatic recovery, and what <see cref="PreviewRecovery"/> asks of the panel.</summary>
internal sealed partial class PreviewPanel : IPreviewRecoveryHost
{
    private readonly PreviewRecovery _recovery;

    private readonly TextBlock _recoveryStatus = new( ) { TextWrapping = TextWrapping.Wrap };

    private string StateDirectory => _profile.StateDirectory;

    /// <summary>Waits for a busy action, then reopens the last recovery copy and toolbar position. Only unsaved ink shows, in Pass through.</summary>
    internal Task InitializeRecoveryAsync( ) => _recovery.InitializeAsync( );

    internal Task<bool> FlushRecoveryAsync( bool discardPrevious = false, bool discardCurrentDrawing = false ) =>
        _recovery.FlushAsync( discardPrevious, discardCurrentDrawing );

    internal async Task CloseRecoveryAsync( bool forQuit = false )
    {
        await _recovery.CloseAsync( forQuit );
        await _sessionWriter.WaitAsync( );

        try
        {
            _saver.WaitForShutdown( );
            _saver.Dispose( );
            _sessionFiles?.ReleaseDefaultOwnership( );
        }
        finally
        {
            _sessionWriter.Release( );
        }
    }

    bool IPreviewRecoveryHost.Quitting => _gate.Quitting;

    bool IPreviewRecoveryHost.QuitPending => _gate.QuitPending;

    bool IPreviewRecoveryHost.Busy => _gate.Busy;

    string IPreviewRecoveryHost.RecoveryStatus
    {
        get => _recoveryStatus.Text ?? "";
        set => _recoveryStatus.Text = value;
    }

    string IPreviewRecoveryHost.StateDirectory => StateDirectory;

    string? IPreviewRecoveryHost.DrawingPath
    {
        get => _drawingPath;
        set => _drawingPath = value;
    }

    PreviewSessionFiles IPreviewRecoveryHost.SessionFiles => SessionFiles;

    bool IPreviewRecoveryHost.HasProfile => _profile.HasProfile;

    Task IPreviewRecoveryHost.RunWhenIdleAsync( Func<Task> action ) => _gate.RunWhenIdleAsync( action );

    void IPreviewRecoveryHost.BeginBusy( ) => _gate.BeginBusy( );

    void IPreviewRecoveryHost.EndBusy( ) => _gate.EndBusy( );

    Task IPreviewRecoveryHost.LoadProfileAsync( ) => OperatingSystem.IsWindows( ) ? _profile.InitializeWindowsAsync( ) : _profile.RestoreAsync( );

    void IPreviewRecoveryHost.RequestProfileReload( TimeSpan delay ) => _profile.RequestReload( delay );

    async Task<Session> IPreviewRecoveryHost.ReadSavedDrawingAsync( string path )
    {
        await _saver.WaitForSaveAsync( );
        await _sessionWriter.WaitAsync( );
        try
        {
            var files = SessionFiles;
            using var captured = _saver.Capture( _session.Snapshot );
            var policy = SessionStorePolicy.From( _session.Controller.State.Config );
            var work = files.Prepare( captured, SessionFileAction.Open, path, null, policy, CancellationToken.None,
                sourceOwned: _saver.OwnsPath( files.ActivePath ) );
            using var delivery = await Task.Run( work );
            delivery.RequirePublished( );
            AdoptDelivery( delivery, replacesDrawing: true );

            return delivery.Result.Active!.Value.Session;
        }
        finally
        {
            _sessionWriter.Release( );
        }
    }

    void IPreviewRecoveryHost.HideOverlay( ) => HideOverlay( );

    void IPreviewRecoveryHost.ShowRecoveredInk( ) => _overlay.ShowOverlay( drawing: false, automatic: true );

    void IPreviewRecoveryHost.UpdateDrawingStatus( ) => UpdateDrawingStatus( );

    void IPreviewRecoveryHost.ScheduleSessionAutosave( ) => _saver.Observe( );

    void IPreviewRecoveryHost.AdoptStartupDelivery( PreviewSessionFileDelivery delivery ) =>
        AdoptDelivery( delivery, replacesDrawing: true );

    void IPreviewRecoveryHost.RefreshBackupCondition( ) => _saver.RefreshBackupCondition( );

    void IPreviewRecoveryHost.ReportUnopenedSession( string path, SessionOperationResult result ) =>
        _saver.ShowUnopenedSession( path, result );

    void IPreviewRecoveryHost.MarkSessionAutosaved( ) => _saver.MarkAutosaved( _session.Snapshot );
}
