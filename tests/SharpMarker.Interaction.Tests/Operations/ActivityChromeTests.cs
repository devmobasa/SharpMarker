using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ActivityChromeTests
{
    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePassthrough )]
    public void ChromeModesHideThePanelAndKeepItsHistory( string mode )
    {
        var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
        s.App.PassthroughSupported = true;
        var save = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s.Send( new Completed( 0, save.Operation, OperationCompletion.Of( new OperationMessage( "Saved" ) ) ) );
        s.Command( CommandNames.ShowActivity ).Command( mode );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "activity" );
        Assert.False( s.App.Availability( CommandNames.ShowActivity ).Available );
        Assert.Contains( Enumerable.Range( 0, s.App.State.Operations.History.Count ), index => s.App.State.Operations.History[index].Id == save.Operation );
        s.Command( mode );
        Assert.True( s.App.Availability( CommandNames.ShowActivity ).Available );
    }

    [Fact]
    public void TheActivitySegmentObeysContextAndInteractiveOptionsAndHoverDoesNotReadIt( )
    {
        var config = new AppConfig { Overlay = new( ) { ControlsDodge = false } };
        var s = Scenario.Start( config, size: new( 1600, 900 ) ).Command( CommandNames.SaveCanvasPng );
        var save = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s.Send( new Completed( 0, save.Operation, OperationCompletion.Of( new OperationMessage( "Saved" ) ) ) );
        var status = Assert.IsType<StatusVisual>( s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.Status ).Payload );
        var point = status.Parts.Single( part => part.Segment.Action == StatusAction.Activity ).Hit.Center;
        s.Move( point.X, point.Y ).Advance( 500 );
        Assert.Equal( 1, s.App.State.Operations.History.UnreadCount );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { StatusBarInteractive = false } } );
        s.Press( point.X, point.Y ).Release( );
        Assert.DoesNotContain( "activity", s.Surfaces );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowStatusContextIndicators = false } } );
        var hidden = Assert.IsType<StatusVisual>( s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.Status ).Payload );
        Assert.DoesNotContain( hidden.Segments, segment => segment.Action == StatusAction.Activity );
        Assert.Equal( 1, s.App.State.Operations.History.UnreadCount );
    }
}
