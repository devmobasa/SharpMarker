using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardsPanelTests
{
    /// <summary>Half a wheel step over the boards, the header or the pages adds up only with more over the same list.</summary>
    [Fact]
    public void HalfStepsOfTheWheelOverDifferentListsDoNotAddUp( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var page = 1; page < 30; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        for ( var made = 0; made < 18; made++ )
        {
            s.Command( CommandNames.NewBoard );
        }

        s
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.ToggleSceneList )
            .Advance( 150 )
            .Key( TestKeys.Home );

        var board = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.BoardsBoard ).Bounds.Center;

        var card = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.BoardsCard ).Bounds.Center;

        var header = s
            .App.Build( )
            .Single( node => node.Key.Owner == "boards:header" ).Bounds.Center;

        var boards = Boards( s );
        var cards = Cards( s );

        s
            .Send( new Scrolled( 1, board, ScrollAxis.Vertical, -0.5f, ScrollSource.Continuous, Modifiers.None ) )
            .Send( new Scrolled( 2, header, ScrollAxis.Vertical, -0.5f, ScrollSource.Continuous, Modifiers.None ) )
            .Send( new Scrolled( 3, card, ScrollAxis.Vertical, -0.5f, ScrollSource.Continuous, Modifiers.None ) );

        Assert.Equal( boards, Boards( s ) );
        Assert.Equal( cards, Cards( s ) );
        s.Send( new Scrolled( 4, card, ScrollAxis.Vertical, -0.5f, ScrollSource.Continuous, Modifiers.None ) );
        Assert.NotEqual( cards, Cards( s ) );
    }

    /// <summary>A frame's tick between the press and the release of a click on a card leaves the click whole.</summary>
    [Fact]
    public void AClickOnACardSurvivesAFrameBetweenItsPressAndRelease( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ToggleSceneList );

        var first = Node( s, TestNodeNames.BoardsCard, "1. Page 1" ).Bounds.Center;

        s
            .Press( first.X, first.Y )
            .Send( new Tick( 1 ) )
            .Release( );

        Assert.Equal( "Page 1", s.Scene.Name );
    }

    /// <summary>The board editor opened over the panel is drawn over it.</summary>
    [Fact]
    public void TheBoardEditorOpenedOverThePanelIsDrawnOverIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ToggleSceneList )
            .Command( CommandNames.EditBoard );

        var nodes = s.App.Build( );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.True( nodes
                         .ToList( )
                         .FindLastIndex( node => node.Key.Owner.StartsWith( "boards:", StringComparison.Ordinal ) ) <
                     nodes
                         .ToList( )
                         .FindIndex( node => node.Key.Owner.StartsWith( "board-editor", StringComparison.Ordinal ) ) );
    }

    /// <summary>A page added from far down the list shows where it went, scrolled to and focused.</summary>
    [Fact]
    public void APageAddedFarFromItsPlaceIsScrolledTo( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var page = 1; page < 30; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Home )
            .Key( TestKeys.ShiftEnter )
            .Key( TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.Equal( "2. Page 31", Focused( s, TestNodeNames.BoardsCard ) );
        Assert.True( Card( s, "2. Page 31" )
            .Checked );
    }

    /// <summary>A key held to move within the pages stops once Tab has moved to the boards, rather than crossing back.</summary>
    [Fact]
    public void AHeldArrowStopsWhenTabMovesToTheOtherList( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.ToggleSceneList );

        s
            .Key( TestKeys.Right )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Right, repeat: true );

        Assert.Equal( "Transparent", Focused( s, TestNodeNames.BoardsBoard ) );
    }

    /// <summary>The page shown, moved to another board, takes the panel with it.</summary>
    [Fact]
    public void ThePanelFollowsThePageShownToAnotherBoard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.RenameScene, "Moving" )
            .Command( CommandNames.ToggleSceneList );

        s.Command( CommandNames.MovePageToBoard, BoardId.Whiteboard );

        Assert.Equal( "Whiteboard", Browsed( s ) );
        Assert.Contains( "1. Moving", Cards( s ) );
    }

    internal static string[] Cards( Scenario s ) => Labels( s, TestNodeNames.BoardsCard );

    internal static string[] Boards( Scenario s ) => Labels( s, TestNodeNames.BoardsBoard );

    private static string[] Labels( Scenario s, string owner ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner == owner )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
    ];

    internal static DisplayNode Node( Scenario s, string owner, string label )
    {
        s.App.SettleVisualTransitions( );
        var node = s.App.Build( ).Single( node => node.Key.Owner == owner && node.Payload is WidgetVisual visual && visual.Label == label );

        return node with { Bounds = node.Bounds.Translate( node.Offset ) };
    }

    internal static WidgetVisual Card( Scenario s, string label ) => ( WidgetVisual ) Node( s, TestNodeNames.BoardsCard, label ).Payload;

    private static WidgetVisual Header( Scenario s ) => ( WidgetVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == "boards:header" ).Payload;

    internal static string Focused( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner && node.Payload is WidgetVisual { Focused: true } )
        .Payload is WidgetVisual visual
        ? visual.Label
        : "";

    /// <summary>The board whose pages show: its row has the plate of the board browsed.</summary>
    internal static string Browsed( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.BoardsBoard && node.Payload is WidgetVisual { Hovered: true } )
        .Payload is WidgetVisual visual
        ? visual.Label
        : "";
}
