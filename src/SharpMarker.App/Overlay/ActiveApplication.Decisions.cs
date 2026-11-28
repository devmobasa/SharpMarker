namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    private void RefreshDecisionConditions( )
    {
        Capture.RefreshRecordingCondition( );
        Sessions.RefreshRecoveryConditions( );
    }
}
