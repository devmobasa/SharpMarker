namespace SharpMarker.DesktopPreview;

internal sealed class WindowsPreviewRecoveryBusyException( PreviewNotice notice, Exception? cause = null ) : PreviewNoticeException( notice, cause )
{
    internal WindowsPreviewRecoveryBusyException( )
        : this( static text => text.HostRecovery.StoreOwned )
    {
    }
}
