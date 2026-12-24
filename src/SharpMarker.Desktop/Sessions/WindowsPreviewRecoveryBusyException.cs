namespace SharpMarker.Desktop;

internal sealed class WindowsPreviewRecoveryBusyException( PreviewNotice notice, Exception? cause = null ) : PreviewNoticeException( notice, cause )
{
    internal WindowsPreviewRecoveryBusyException( )
        : this( static text => text.HostRecovery.StoreOwned )
    {
    }
}
