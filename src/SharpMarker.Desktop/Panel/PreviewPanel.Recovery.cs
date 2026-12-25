using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

/// <summary>The panel's entry points to startup session opening, and what <see cref="PreviewRecovery"/> asks of the panel.</summary>
internal sealed partial class PreviewPanel : IPreviewRecoveryHost
{
    private readonly PreviewRecovery _recovery;

    private readonly TextBlock _recoveryStatus = new( ) { TextWrapping = TextWrapping.Wrap };

    private string StateDirectory => _profile.StateDirectory;

    /// <summary>Waits for a busy action, migrates any legacy checkpoint, and opens the default session.</summary>
    internal Task InitializeRecoveryAsync( ) => _recovery.InitializeAsync( );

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

    void IPreviewRecoveryHost.HideOverlay( ) => HideOverlay( );

    void IPreviewRecoveryHost.UpdateDrawingStatus( ) => UpdateDrawingStatus( );

    void IPreviewRecoveryHost.ScheduleSessionAutosave( ) => _saver.Observe( );

    void IPreviewRecoveryHost.AdoptStartupDelivery( PreviewSessionFileDelivery delivery ) =>
        AdoptDelivery( delivery, replacesDrawing: true );

    void IPreviewRecoveryHost.RefreshBackupCondition( ) => _saver.RefreshBackupCondition( );

    bool IPreviewRecoveryHost.IsNewSession => _saver.StartsNew;

    void IPreviewRecoveryHost.StartNewSession( string homePath ) => _saver.StartNewSession( homePath );

    void IPreviewRecoveryHost.ReportUnopenedSession( string path, SessionOperationResult result ) =>
        _saver.ShowUnopenedSession( path, result );
}
