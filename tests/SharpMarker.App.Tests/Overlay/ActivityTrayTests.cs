using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class ActivityTrayTests
{
    [Fact]
    public void ACoalescedChangeThatReturnsToThePublishedStateRetiresItsWakeDeadline( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        model.Capture( s.App, true, TrayText.English );
        model.Capture( s.App, false, TrayText.English );
        Assert.NotNull( model.LiveRefreshAt );
        model.Capture( s.App, true, TrayText.English );
        Assert.Null( model.LiveRefreshAt );
    }

    [Fact]
    public void FirstRowIsMutedAndLiveProgressIsPublishedAtMostOnceASecond( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        var first = model.Capture( s.App, true, TrayText.English ).Items[0];
        Assert.False( first.Enabled );
        Assert.Null( first.Action );
        Assert.Contains( "Shown", first.Label, StringComparison.Ordinal );
        var job = s.App.State.Operations.Admit( OperationSlot.TextRecognition, UiText.English.Operations );
        s.Send( new OperationProgress( 0, job.Id, 3, 12 ) );
        Assert.Equal( first.Label, model.Capture( s.App, true, TrayText.English ).Items[0].Label );
        s.Advance( 1000 );
        var running = model.Capture( s.App, true, TrayText.English ).Items[0].Label;
        Assert.Contains( "Copy text from screen", running, StringComparison.Ordinal );
        Assert.Contains( "3/12", running, StringComparison.Ordinal );
        s.Send( new OperationProgress( 0, job.Id, 4, 12 ) );
        Assert.Equal( running, model.Capture( s.App, true, TrayText.English ).Items[0].Label );
    }
}
