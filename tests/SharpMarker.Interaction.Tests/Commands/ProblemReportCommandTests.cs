using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ProblemReportCommandTests
{
    [Fact]
    public void ReportAProblemUsesTheScreenshotSlotAndRequestsAnAnnotatedBundle( )
    {
        var s = Scenario.StartCanvas( );

        s.Command( CommandNames.ReportProblem );

        var capture = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        Assert.Equal( "full", capture.Area );
        Assert.True( capture.ProblemReport );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    [Fact]
    public void DisabledCaptureRefusesAProblemReport( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Capture = new( ) { Enabled = false } } );

        s.Command( CommandNames.ReportProblem );

        Assert.Empty( s.Effects.OfType<CaptureScreen>( ) );
        Assert.False( s.App.Availability( CommandNames.ReportProblem ).Available );
    }
}
