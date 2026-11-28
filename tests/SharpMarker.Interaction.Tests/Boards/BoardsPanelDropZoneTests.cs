using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class BoardsPanelDropZoneTests
{
    [Fact]
    public void SettlingAnInsertionGapRebuildsTheCardsAtTheirCommittedPositionsWithoutAdvancingTime( )
    {
        var s = FourPages( ).Command( CommandNames.ToggleSceneList ).Advance( 150 );
        var first = Card( s, 1 ).Bounds;
        var third = Card( s, 3 ).Bounds;
        s.Press( first.Center.X, first.Center.Y ).Move( third.Left + 2, third.Center.Y );
        _ = s.App.Build( );
        s.Advance( 75 );
        Assert.NotEqual( third, Card( s, 3 ).Bounds );
        s.Release( );
        _ = s.App.Build( );

        s.App.SettleVisualTransitions( );
        Assert.Equal( third, Card( s, 3 ).Bounds );
        Assert.False( s.App.IsTransitioning );
    }

    [Theory]
    [InlineData( 1, 3, 0.1f, "Page 2,Page 1,Page 3,Page 4" )]
    [InlineData( 1, 3, 0.5f, "Page 2,Page 3,Page 1,Page 4" )]
    [InlineData( 1, 3, 0.9f, "Page 2,Page 3,Page 1,Page 4" )]
    [InlineData( 3, 1, 0.1f, "Page 3,Page 1,Page 2,Page 4" )]
    [InlineData( 3, 1, 0.5f, "Page 3,Page 1,Page 2,Page 4" )]
    [InlineData( 3, 1, 0.9f, "Page 1,Page 3,Page 2,Page 4" )]
    public void LeftAndRightInsertBesideTheCardAndTheCentreKeepsTheExistingSlotBehaviour( int from, int to, float fraction, string expected )
    {
        var s = FourPages( )
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 );

        var source = Card( s, from ).Bounds.Center;
        var target = Card( s, to ).Bounds;
        s
            .Press( source.X, source.Y )
            .Move( target.Left + target.Width * fraction, target.Center.Y )
            .Release( )
            .Advance( 150 );

        Assert.Equal( expected, string.Join( ',', s.Session.Document.PagesOf( BoardId.Overlay ).Select( page => page.Name ) ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "boards:drag-picture" );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HoveringAnotherBoardSpringLoadsItsGridAtSixHundredMillisecondsAndDropsAtTheChosenSlot( bool copy )
    {
        var s = FourPages( )
            .Command( CommandNames.SwitchBoard, BoardId.Whiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.SwitchBoard, BoardId.Overlay )
            .Advance( 150 )
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 );

        var original = s.Session.Document.PagesOf( BoardId.Overlay ).First( );
        var source = Card( s, 1 ).Bounds.Center;
        var board = s.App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.BoardsBoard && node.Payload is WidgetVisual { Label: "Whiteboard" } ).Bounds.Center;

        var modifiers = copy ? Modifiers.Alt : Modifiers.None;
        s
            .Press( source.X, source.Y )
            .Move( board.X, board.Y, modifiers );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "boards:drag-picture" && node.Payload is SceneThumbnailVisual );
        var chip = Assert.IsType<WidgetVisual>( s.App.Build( ).Single( node => node.Key.Owner == "boards:drag-chip" ).Payload );
        Assert.Equal( copy ? "Copy · Alt" : "Move", chip.Label );
        s.Advance( 599 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == TestNodeNames.BoardsCard && node.Payload is WidgetVisual { Label: "4. Page 4" } );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == TestNodeNames.BoardsCard && node.Payload is WidgetVisual { Label: "4. Page 4" } );
        Assert.Equal( BoardId.Overlay, s.Scene.Board );

        var target = Card( s, 1 ).Bounds;
        s
            .Move( target.Left + 2, target.Center.Y, modifiers )
            .Release( modifiers )
            .Advance( 150 );

        var pages = s.Session.Document
            .PagesOf( BoardId.Whiteboard )
            .ToArray( );

        Assert.Equal( 3, pages.Length );
        Assert.Equal( copy, pages[0].Id != original.Id );
        Assert.Equal( copy, s.Session.Document.PagesOf( BoardId.Overlay ).Any( page => page.Id == original.Id ) );
    }

    [Fact]
    public void FilteringPreventsEdgeReorderingAndReducedMotionSnapsTheGap( )
    {
        var s = FourPages( )
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 )
            .Text( "Page" );

        var before = s.Session.Document.Scenes;
        var source = Card( s, 1 ).Bounds.Center;
        var target = Card( s, 3 ).Bounds;
        s
            .Press( source.X, source.Y )
            .Move( target.Left + 2, target.Center.Y )
            .Release( );
        Assert.Equal( before, s.Session.Document.Scenes );

        s.Key( TestKeys.Escape );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        source = Card( s, 1 ).Bounds.Center;
        target = Card( s, 3 ).Bounds;
        s
            .Press( source.X, source.Y )
            .Move( target.Left + 2, target.Center.Y );
        Assert.NotEqual( target, Card( s, 3 ).Bounds );
        var gap = Card( s, 3 ).Bounds;
        s.Advance( 100 );
        Assert.Equal( gap, Card( s, 3 ).Bounds );
    }

    private static Scenario FourPages( ) => Scenario
        .Start( Scenario.StillToolbar( ), size: new( 1280, 900 ) )
        .Command( CommandNames.NewScene )
        .Command( CommandNames.NewScene )
        .Command( CommandNames.NewScene );

    private static DisplayNode Card( Scenario s, int number ) => s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.BoardsCard &&
        node.Payload is WidgetVisual widget && widget.Label == $"{number}. Page {number}" );
}
