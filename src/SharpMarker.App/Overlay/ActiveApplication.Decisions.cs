namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private void OverlayOpened( )
    {
        Capture.RefreshRecordingCondition( );
        Sessions.RefreshRecoveryConditions( );
        Onboarding.ReadReleaseNotice( _context, _failures.OpeningFinished );
    }
}
