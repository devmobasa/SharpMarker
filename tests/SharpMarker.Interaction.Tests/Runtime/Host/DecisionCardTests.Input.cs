using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class DecisionCardTests
{
    [Fact]
    public void TheWaitingCounterDoesNotEnableOtherDisplayOnlyStatusButtons( )
    {
        var s = Scenario.StartCanvas( new( ) { Overlay = new( ) { StatusBarInteractive = false, ControlsDodge = false } } );
        s.App.ShowRecoveryNotice( 2 );
        Click( s, "Later" );
        var status = s.App.Build( ).Single( node => node.Payload is StatusVisual );
        var visual = ( StatusVisual ) status.Payload;
        var tools = Assert.Single( visual.Parts, part => part.Segment.Action == StatusAction.Tools );
        var toolPoint = tools.Hit.Center + status.Offset;

        Assert.NotEqual( new SurfaceId( "status-bar" ), s.App.Router.SurfaceAt( toolPoint ) );
        var waiting = Assert.Single( visual.Parts, part => part.Segment.Action == StatusAction.WaitingMessages );
        var waitingPoint = waiting.Hit.Center + status.Offset;
        s.Press( waitingPoint.X, waitingPoint.Y ).Release( );

        Assert.Contains( "recoveries", s.Surfaces );
    }

    [Fact]
    public void ModifiedDrawingKeysDoNotActivateTheFocusedCard( )
    {
        var s = Scenario.StartCanvas( );
        s.App.RecordingFound( );
        s.Command( CommandNames.ShowWaitingMessages ).Key( "Ctrl+Enter" );

        Assert.Empty( s.Effects.OfType<FinishScreenRecording>( ) );
        Assert.True( s.App.State.UnfinishedRecording );
    }

    [Fact]
    public void TheWaitingCounterReopensTheCardEvenWithTheStatusBarOff( )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { ShowStatusBar = false } } );
        s.App.ShowRecoveryNotice( 2 );
        Click( s, "Later" );

        var status = s.App.Build( ).Single( node => node.Payload is StatusVisual );
        var visual = ( StatusVisual ) status.Payload;
        var waiting = Assert.Single( visual.Parts, part => part.Segment.Action == StatusAction.WaitingMessages );
        var point = waiting.Hit.Center + status.Offset;
        s.Press( point.X, point.Y ).Release( );

        Assert.Contains( "recoveries", s.Surfaces );
    }

    [Fact]
    public void ACanvasPressDropsCardFocusAndDrawingShortcutsKeepWorking( )
    {
        var s = Scenario.StartCanvas( );
        s.App.ShowRecoveryNotice( 2 );
        s.Command( CommandNames.ShowWaitingMessages );
        s.Press( 600, 300 ).Move( 650, 340 ).Release( );
        s.Key( "Escape" ).Key( "Escape", pressed: false );

        Assert.Single( s.Scene.Shapes );
        Assert.Contains( "recoveries", s.Surfaces );
    }

    [Fact]
    public void TheCardHidesDuringRecordingAndReturnsAfterTheSave( )
    {
        var s = Scenario.StartCanvas( );
        s.App.ShowRecoveryNotice( 2 );
        s.Command( CommandNames.RecordScreen );
        Click( s, "Start" );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        var start = Assert.Single( s.Effects.OfType<StartScreenRecording>( ) );
        s.Complete( start, new RecordingBegun( ) );
        s.Command( CommandNames.RecordScreen );
        var finish = Assert.Single( s.Effects.OfType<FinishScreenRecording>( ) );
        s.Complete( finish, new OperationMessage( "Saved" ) );

        Assert.Contains( "recoveries", s.Surfaces );
        Assert.Contains( "Open sessions", Labels( s ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePresenterMode )]
    public void FocusAndPresenterKeepTheConditionAvailable( string mode )
    {
        var s = Scenario.Start( );
        s.App.ShowRecoveryNotice( 2 );
        s.Command( mode );

        Assert.Contains( "Open sessions", Labels( s ) );
    }

    [Fact]
    public void TheCardDodgesAStrokeAndReturnsAfterIt( )
    {
        var s = Scenario.StartCanvas( );
        s.App.ShowRecoveryNotice( 2 );
        var card = s.App.Build( ).Single( node => node.Key.Owner == "recoveries" );
        s.Press( card.Bounds.Center.X, card.Bounds.Top - 20 ).Move( card.Bounds.Center.X + 10, card.Bounds.Top - 16 ).Advance( 200 );

        Assert.NotEqual( default, s.App.Build( ).Single( node => node.Key.Owner == "recoveries" ).Offset );
        s.Release( ).Advance( 700 ).Advance( 300 );
        Assert.Equal( default, s.App.Build( ).Single( node => node.Key.Owner == "recoveries" ).Offset );
    }
}
