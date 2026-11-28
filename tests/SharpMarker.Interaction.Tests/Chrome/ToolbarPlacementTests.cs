using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The toolbar's icon row stays put while the style row under it grows, shrinks or disappears with the chosen tool.</summary>
public sealed class ToolbarPlacementTests
{
    [Theory]
    [InlineData( 0.5f, 0f )]
    [InlineData( 0f, 0f )]
    [InlineData( 1f, 1f )]
    [InlineData( 0.5f, 1f )]
    public void SwitchingToolsNeverMovesTheIconRow( float x, float y )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { PositionX = x, PositionY = y } }, size: new( 1920, 1080 ) );
        var grip = Grip( s );
        foreach ( var command in new[]
                 {
                     "enter_arrow_mode", "toggle_numbered_arrows", "enter_select_mode", "enter_redaction_mode", "enter_text_mode", "enter_pen_mode"
                 } )
        {
            s.Command( command );

            Assert.Equal( grip, Grip( s ) );
        }
    }

    [Fact]
    public void AStyleRowWiderThanTheSpaceLeftOfTheRightEdgeShiftsOnlyAsFarAsItMust( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { PositionX = 1 } }, size: new( 1920, 1080 ) );
        s
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ToggleNumberedArrows );

        var panels = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Key.Owner.EndsWith( ":panel", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.Equal( 1912, panels.Max( node => node.Bounds.Right ), 1f );
        Assert.True( panels.Min( node => node.Bounds.Left ) >= 8 );
    }

    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void DraggingTheGripMovesTheIconRowWithThePointer( float scale )
    {
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Scale = scale } }, size: new( 3840, 2160 ) )
            .Command( CommandNames.EnterArrowMode )
            .Command( CommandNames.ToggleNumberedArrows );

        var grip = Grip( s );

        s
            .Press( grip.Center.X, grip.Center.Y )
            .Move( grip.Center.X - 200, grip.Center.Y + 100 )
            .Release( );

        s.Command( CommandNames.EnterPenMode );

        var moved = Grip( s );
        Assert.Equal( grip.Left - 200, moved.Left, 1f );
        Assert.Equal( grip.Top + 100, moved.Top, 1f );
    }

    [Fact]
    public void SpotlightVeilsTheToolbarUntilThePointerComesToUseIt( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Move( 900, 600 );

        Assert.Empty( Veils( s ) );

        s
            .Command( CommandNames.ToggleSpotlight )
            .Move( 900, 600 );

        var islands = s
            .App.Build( )
            .Count( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) &&
                            node.Key.Owner.EndsWith( ":panel", StringComparison.Ordinal ) );

        Assert.Equal( islands, Veils( s )
            .Length );

        var grip = Grip( s ).Center;

        s.Move( grip.X, grip.Y );
        Assert.Empty( Veils( s ) );

        // Once the pointer leaves, the toolbar is veiled again.
        s.Move( 900, 600 );
        Assert.Equal( islands, Veils( s )
            .Length );

        s.Command( CommandNames.ToggleSpotlight );
        Assert.Empty( Veils( s ) );

        static DisplayNode[] Veils( Scenario s ) =>
        [
            .. s
                .App.Build( )
                .Where( node => node.Payload is VeilVisual )
        ];
    }

    [Fact]
    public void TheToolbarFloatsEightPixelsFromTheOutputsEdges( )
    {
        var top = Scenario.Start( new AppConfig { Toolbar = new( ) { PositionX = 0, PositionY = 0 } }, size: new( 1920, 1080 ) );
        Assert.Equal( (8f, 8f), (Grip( top )
            .Left, Grip( top )
            .Top) );

        var bottom = Scenario.Start( new AppConfig { Toolbar = new( ) { PositionX = 1, PositionY = 1 } }, size: new( 1920, 1080 ) );
        Assert.Equal( 1080 - 8 - 90, Grip( bottom )
            .Top, 1f );
    }

    [Theory]
    [InlineData( CommandNames.ToggleHelp, "help:panel" )]
    [InlineData( CommandNames.ToggleSceneList, "boards:panel" )]
    public void HelpAndTheBoardsPanelOpenInOnePlaceWhereverThePointerIs( string command, string panel )
    {
        Rect2? first = null;
        foreach ( var (x, y) in new[] { (100f, 900f), (1800f, 300f), (960f, 540f) } )
        {
            var s = Scenario
                .Start( size: new( 1920, 1080 ) )
                .Move( x, y )
                .Command( command );

            s.App.SettleVisualTransitions( );
            var bounds = s
                .App.Build( )
                .Single( node => node.Key.Owner == panel ).Bounds;

            Assert.Equal( 960, bounds.Center.X, 1f );
            Assert.Equal( first ?? bounds, bounds );
            first = bounds;
        }
    }

    private static Rect2 Grip( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds;
}
