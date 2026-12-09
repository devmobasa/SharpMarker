namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private void OverlayOpened( )
    {
        Capture.RefreshRecordingCondition( );
        Sessions.RefreshRecoveryConditions( );
        ReadReleaseNotice( );
    }
}
