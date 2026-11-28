using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    [Theory]
    [InlineData( CommandNames.ToggleWhiteboard, StatusAction.Background )]
    [InlineData( CommandNames.NewScene, StatusAction.Scenes )]
    public void BoardDiscoveryWaitsForAnInteractiveSegmentWithoutSpendingAnAppearance( string command, StatusAction action )
    {
        var s = Scenario.Start( size: Screen );
        ConfigureDiscovery( s, DiscoveryTip.StatusBar, 8 );

        Assert.DoesNotContain( StatusLine( s ).Parts, part => part.Segment.Action is StatusAction.Background or StatusAction.Scenes );
        Assert.Null( Tip( s ) );
        Assert.Equal( 0, Saved( s ).Discovery.Counts[DiscoveryTip.StatusBar] );

        s.Command( command );
        var visible = Scenario.Start( size: Screen, session: s.Session );
        ConfigureDiscovery( visible, DiscoveryTip.StatusBar, 8 );

        Assert.Contains( StatusLine( visible ).Parts, part => part.Segment.Action == action );
        Assert.Contains( "status bar", Tip( visible ) );
        Assert.Equal( 1, Saved( visible ).Discovery.Counts[DiscoveryTip.StatusBar] );
    }

    [Fact]
    public void CanvasDiscoveryWaitsForTheActualMoreButtonOnANarrowOutput( )
    {
        var s = Scenario.Start( size: new( 160, 800 ) );
        ConfigureDiscovery( s, DiscoveryTip.CanvasPopover, 8 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:overflow" );
        Assert.Null( Tip( s ) );
        Assert.Equal( 0, Saved( s ).Discovery.Counts[DiscoveryTip.CanvasPopover] );

        s.Effects.AddRange( s.App.ResizeViewport( Screen ).Effects );
        s.Move( 500, 500 );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar:overflow" );
        Assert.Contains( "Canvas", Tip( s ) );
        Assert.Equal( 1, Saved( s ).Discovery.Counts[DiscoveryTip.CanvasPopover] );
    }

    [Theory]
    [InlineData( StatusAction.Background )]
    [InlineData( StatusAction.Scenes )]
    public void UsingABoardOrPageStatusSegmentLearnsDiscovery( StatusAction action )
    {
        var initial = Scenario
            .Start( size: Screen )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene );
        var s = Scenario.Start( size: Screen, session: initial.Session );
        ConfigureDiscovery( s, DiscoveryTip.StatusBar, 0 );
        var point = StatusLine( s ).Parts.Single( part => part.Segment.Action == action ).Hit.Center;

        s
            .Press( point.X, point.Y )
            .Release( )
            .Key( TestKeys.Escape );

        Assert.Contains( DiscoveryTip.StatusBar, Saved( s ).Discovery.Learned );
    }

    [Fact]
    public void WheelZoomLearnsZoomDiscovery( )
    {
        var s = Scenario.Start( size: Screen );
        ConfigureDiscovery( s, DiscoveryTip.ZoomChip, 0 );

        s
            .Move( 500, 500 )
            .Scroll( 1, Modifiers.Ctrl | Modifiers.Alt );

        Assert.True( s.App.State.Viewport.Zoom > 1 );
        Assert.Contains( DiscoveryTip.ZoomChip, Saved( s ).Discovery.Learned );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ZoomMenuLearnsZoomDiscoveryIncludingExactLevels( bool chooseLevel )
    {
        var s = Scenario.Start( size: Screen );
        ConfigureDiscovery( s, DiscoveryTip.ZoomChip, 0 );
        s.App.OpenToolbarMenu( "chrome-zoom", new( 400, 50, 440, 84 ) );

        if ( chooseLevel )
        {
            Click( s, "toolbar-popup:chrome:zoom:2" );
            Assert.Equal( 2, s.App.State.Viewport.Zoom );
        }

        s.Move( 500, 500 );

        Assert.Contains( DiscoveryTip.ZoomChip, Saved( s ).Discovery.Learned );
    }

    [Theory]
    [InlineData( CommandNames.ToggleWhiteboard )]
    [InlineData( CommandNames.NewScene )]
    public void BoardAndPageCommandsLearnStatusDiscovery( string command )
    {
        var s = Scenario.Start( size: Screen );
        ConfigureDiscovery( s, DiscoveryTip.StatusBar, 0 );

        s.Command( command );

        Assert.Contains( DiscoveryTip.StatusBar, Saved( s ).Discovery.Learned );
    }

    [Fact]
    public void PalettePageJumpLearnsStatusDiscovery( )
    {
        var initial = Scenario
            .Start( size: Screen )
            .Command( CommandNames.RenameScene, "Discovery target" )
            .Command( CommandNames.NewScene );
        var s = Scenario.Start( size: Screen, session: initial.Session );
        ConfigureDiscovery( s, DiscoveryTip.StatusBar, 0 );

        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Discovery target" )
            .Key( TestKeys.Enter );

        Assert.Equal( s.Session.Document.Scenes[0].Id, s.Scene.Id );
        Assert.Contains( DiscoveryTip.StatusBar, Saved( s ).Discovery.Learned );
    }

    private static StatusVisual StatusLine( Scenario s ) => Assert.IsType<StatusVisual>( s.App
        .Build( )
        .Single( node => node.Key.Owner == "status" ).Payload );
}
