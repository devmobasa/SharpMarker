using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardPeekTests
{
    /// <summary>A drag from a card that leaves the strip takes the pointer's choice back, as the pointer leaving does.</summary>
    [Fact]
    public void ADragOffTheStripTakesThePointersChoiceBack( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        var second = Card( s, "2. Page 2" ).Bounds.Center;

        var shown = s.Scene.Id;

        s
            .Move( second.X, second.Y )
            .Press( second.X, second.Y )
            .Move( 400, 500 );

        s
            .Key( TestKeys.F3, pressed: false )
            .Release( );

        Assert.Equal( shown, s.Scene.Id );
    }

    /// <summary>
    /// A press holds its card by its page: pinning the blackboard under a press on Whiteboard's second page puts its first page in that place,
    /// and letting go there shows neither.
    /// </summary>
    [Fact]
    public void APressHoldsItsCardByItsPage( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        var second = Card( s, "2. Page 2" ).Bounds.Center;

        var shown = s.Scene.Id;

        s.Press( second.X, second.Y );
        s.App.Execute( CommandNames.PinBoard, BoardId.Blackboard );
        Assert.Equal( "1. Page 1", Labels( s, "peek:card" )[2] );
        s.Release( );

        Assert.Equal( shown, s.Scene.Id );
        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>An output that becomes too small for the strip while it shows opens the panel in its place.</summary>
    [Fact]
    public void AnOutputTooSmallForTheStripOpensThePanelInItsPlace( )
    {
        var s = Held( TwoWhiteboardPages( ) );

        s.App.ResizeViewport( new( 90, 90 ) );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>A press held anywhere, such as on a text box's wrap handle, keeps F3 from peeking: the text stays open to type in.</summary>
    [Fact]
    public void APressHeldAnywhereKeepsF3FromPeeking( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "note" );

        var handle = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Kind: WidgetKind.WrapHandle } ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + 40, handle.Y )
            .Key( TestKeys.F3 )
            .Advance( 300 );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        s
            .Move( handle.X + 80, handle.Y )
            .Release( )
            .Key( TestKeys.F3, pressed: false );

        Assert.Equal( "note", s.App.Router.TextInput?.Text );
    }

    /// <summary>Shift+Tab goes to the previous board's first card from any card of a board, not to the first card of its own.</summary>
    [Fact]
    public void ShiftTabGoesToThePreviousBoardFromAnyOfItsCards( )
    {
        var s = Held( TwoWhiteboardPages( ) );

        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Right )
            .Key( TestKeys.ShiftTab );

        Assert.True( Card( s, 0 )
            .Focused );

        s
            .Key( TestKeys.End )
            .Key( TestKeys.ShiftTab );

        Assert.True( Card( s, 1 )
            .Focused );
    }

    /// <summary>An output too small for even one card of a name alone opens the panel, which has a smallest layout of its own.</summary>
    [Fact]
    public void ATinyOutputOpensThePanelInstead( )
    {
        var s = TwoWhiteboardPages( new( 90, 90 ) );

        s.Key( TestKeys.F3 );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>On a narrow output each card is no wider than the strip, so every card shown is where the pointer finds it.</summary>
    [Fact]
    public void ANarrowOutputKeepsItsCardsInsideTheStrip( )
    {
        var s = Held( TwoWhiteboardPages( new( 150, 600 ) ) )
            .Advance( 200 );

        var strip = Nodes( s, "peek:strip" )
            .Single( ).Bounds;

        Assert.All( Nodes( s, "peek:card" ), card => Assert.True( card.Bounds.Left >= strip.Left && card.Bounds.Right <= strip.Right ) );
    }

    /// <summary>Pinned boards come first, as in the panel.</summary>
    [Fact]
    public void PinnedBoardsComeFirst( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.PinBoard, BoardId.Blackboard );

        Held( s );

        Assert.Equal( ["Blackboard", "Transparent", "Whiteboard"], Labels( s, "peek:board" ) );
    }

    /// <summary>A page shown mid-stroke would abandon the stroke, so F3 waits for it: refused with a notice, and the stroke is kept.</summary>
    [Fact]
    public void F3DuringAStrokeIsRefusedAndTheStrokeIsKept( )
    {
        var s = TwoWhiteboardPages( )
            .Press( 300, 300 )
            .Move( 360, 340 );

        s
            .Key( TestKeys.F3 )
            .Advance( 300 );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        s
            .Move( 420, 380 )
            .Release( )
            .Key( TestKeys.F3, pressed: false );

        Assert.Single( s.Scene.Shapes );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
    }

    [Fact]
    public void F3DuringAFreeformPolygonIsRefusedAndThePolygonGoesOn( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 200, 300 )
            .Release( )
            .Press( 300, 300 )
            .Release( );

        s.Key( TestKeys.F3 );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
        Assert.Equal( "Finish the polygon first", s.App.State.Notices.Text );
        s
            .Press( 250, 400 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.Single( s.Scene.Shapes );
    }

    /// <summary>As the panel does, the peek keeps the text being typed, finished, since it takes the keys.</summary>
    [Fact]
    public void F3WhileTypingKeepsTheTextAndPeeks( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "note" );

        Held( s );

        Assert.Equal( "note", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Single( Nodes( s, "peek:strip" ) );
    }

    /// <summary>An open menu takes the keys, so F3 neither peeks nor reaches the drawing beneath.</summary>
    [Fact]
    public void AnOpenMenuKeepsF3FromPeeking( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );

        s
            .Key( TestKeys.F3 )
            .Advance( 300 );

        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>The peek's pictures are the panel's, of the same size, so going on into the panel draws none of them again.</summary>
    [Fact]
    public void ItsPicturesAreThePanelsOfTheSameSize( )
    {
        var s = Held( TwoWhiteboardPages( ) )
            .Advance( 200 );

        var peek = Nodes( s, "peek:picture" )
            .Single( node => node.Key.Local == 2 );

        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Right )
            .Key( TestKeys.Down );

        s.App.SettleVisualTransitions( );
        var panel = Nodes( s, "boards:picture" )
            .Single( node => node.Key.Local == 1 );

        Assert.Equal( (( SceneThumbnailVisual ) peek.Payload).Scene, (( SceneThumbnailVisual ) panel.Payload).Scene );
        Assert.Equal( peek.Bounds.Width, panel.Bounds.Width );
        Assert.Equal( peek.Bounds.Height, panel.Bounds.Height );
    }

    [Fact]
    public void ThePanelClosesOnTheKeyThatOpensIt( )
    {
        var s = TwoWhiteboardPages( )
            .Command( CommandNames.ToggleSceneList );

        s.Key( TestKeys.F3 );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    private static DisplayNode[] Nodes( Scenario s, string owner ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == owner )
    ];

    private static string[] Labels( Scenario s, string owner ) =>
    [
        .. Nodes( s, owner )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
    ];

    private static string[] Cards( Scenario s ) => Labels( s, "peek:card" );

    private static WidgetVisual Card( Scenario s, int item ) =>
        ( WidgetVisual ) Nodes( s, "peek:card" )
            .Single( node => node.Key.Local == item ).Payload;

    private static DisplayNode Card( Scenario s, string label, int? item = null ) =>
        Nodes( s, "peek:card" )
            .Single( node => (( WidgetVisual ) node.Payload).Label == label && (item is null || node.Key.Local == item) );

    private static string Footer( Scenario s ) => Labels( s, "peek:footer" )
        .Single( );
}
