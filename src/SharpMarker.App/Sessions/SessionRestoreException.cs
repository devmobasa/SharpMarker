namespace SharpMarker.App;

internal sealed class SessionRestoreException( string message, string notificationTitle ) : InvalidOperationException( message )
{
    internal string NotificationTitle { get; } = notificationTitle;
}
