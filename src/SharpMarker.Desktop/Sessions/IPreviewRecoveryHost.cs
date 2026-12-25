using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

/// <summary>What recovery asks of the panel that shows it. Every member is read or called on the owner thread.</summary>
internal interface IPreviewRecoveryHost
{
    /// <summary>Whether the panel is closing; nothing more is restored, saved or shown.</summary>
    bool Quitting { get; }

    /// <summary>Whether a quit waits for the panel to become idle.</summary>
    bool QuitPending { get; }

    /// <summary>Whether a file action, a dialog or the start's recovery holds the panel.</summary>
    bool Busy { get; }

    /// <summary>The profile directory that holds the recovery copies.</summary>
    string StateDirectory { get; }

    /// <summary>The named file of the current drawing; null while it is the default session.</summary>
    string? DrawingPath { get; set; }

    PreviewSessionFiles SessionFiles { get; }

    /// <summary>The panel's line that tells what recovery restored or saved last; the panel writes it too.</summary>
    string RecoveryStatus { get; set; }

    /// <summary>Whether the profile has been read, so its settings can name the default session file.</summary>
    bool HasProfile { get; }

    /// <summary>Waits until no action holds the panel, then runs <paramref name="action"/> unless the panel is closing.</summary>
    Task RunWhenIdleAsync( Func<Task> action );

    /// <summary>Holds the panel, as a file action does, until <see cref="EndBusy"/>.</summary>
    void BeginBusy( );

    void EndBusy( );

    /// <summary>Reads the profile at the start; on Windows only once.</summary>
    Task LoadProfileAsync( );

    void RequestProfileReload( TimeSpan delay );

    /// <summary>Opens a saved drawing and adopts its file, as Open drawing does.</summary>
    Task<Session> ReadSavedDrawingAsync( string path );

    void HideOverlay( );

    /// <summary>Shows recovered ink in Pass through without a request; a refused Pass through keeps it hidden.</summary>
    void ShowRecoveredInk( );

    void UpdateDrawingStatus( );

    void ScheduleSessionAutosave( );

    /// <summary>Treats the current drawing as the last autosave, so a restored recovery copy is not saved again until it changes.</summary>
    void MarkSessionAutosaved( );

    /// <summary>Adopts a startup session delivery into the shared persistence owner.</summary>
    void AdoptStartupDelivery( PreviewSessionFileDelivery delivery );

    /// <summary>Updates the opened-backup decision card to match the active session.</summary>
    void RefreshBackupCondition( );

    /// <summary>Shows the unopened-session decision card for a startup file that could not be opened.</summary>
    void ReportUnopenedSession( string path, SessionOperationResult result );
}
