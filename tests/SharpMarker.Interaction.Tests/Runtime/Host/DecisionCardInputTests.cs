using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DecisionCardInputTests
{

    [Fact]
    public void RecoveryNoticeAllowsDrawingSelectingAndWheelZoomOutsideItsButton( )
    {
        var scenario = Scenario.Start( );
        scenario.App.ShowRecoveryNotice( 3 );
        scenario
            .Press( 500, 300 )
            .Move( 540, 340 )
            .Release( );

        Assert.Single( scenario.Scene.Shapes );
        scenario
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.Single( scenario.App.State.Selection );
        scenario.Send( new Scrolled( 0, new( 500, 300 ), ScrollAxis.Vertical, 1, ScrollSource.Wheel, Modifiers.Ctrl | Modifiers.Alt ) );
        Assert.True( scenario.App.State.Viewport.Zoom > 1 );
        Assert.Contains( scenario.App.Build( ), node => node.Key.Owner == "recoveries:dismiss" );
        Assert.DoesNotContain( scenario.Effects, effect => effect is DismissRecoveries );
    }
}
