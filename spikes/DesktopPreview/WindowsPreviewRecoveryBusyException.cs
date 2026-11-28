namespace SharpMarker.DesktopPreview;

internal sealed class WindowsPreviewRecoveryBusyException( string message = "Another instance already owns the recovery files.", Exception? cause = null )
    : IOException( message, cause );
