using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The badge by the pointer that shows a shape's size, in scene units, while the shape is dragged.</summary>
public sealed class ShapeSizeBadgeTests
{
    private static string? Text( Scenario s ) => Node( s )
        ?.Payload is SizeBadgeVisual badge
        ? badge.Text
        : null;

    private static DisplayNode? Node( Scenario s ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Payload is SizeBadgeVisual );

    private static Scenario Drag( string tool, float toX, float toY, Modifiers mods = Modifiers.None, AppConfig? config = null )
    {
        return Scenario
            .StartCanvas( config )
            .Command( tool )
            .Press( 100, 100 )
            .Move( toX, toY, mods );
    }

    [Theory]
    [InlineData( "enter_rectangle_mode", 220, 180, "120 × 80" )]
    [InlineData( "enter_ellipse_mode", 220, 180, "120 × 80" )]
    [InlineData( "enter_redaction_mode", 220, 180, "120 × 80" )]
    [InlineData( CommandNames.EnterRectangleMode, 40, 60, "60 × 40" )]
    [InlineData( CommandNames.EnterLineMode, 340, 100, "240 px" )]
    [InlineData( CommandNames.EnterLineMode, 160, 180, "100 px" )]
    [InlineData( CommandNames.EnterArrowMode, 100, 340, "240 px" )]
    [InlineData( CommandNames.EnterTriangleMode, 220, 180, "120 × 80" )]
    [InlineData( CommandNames.EnterParallelogramMode, 220, 180, "120 × 80" )]
    [InlineData( CommandNames.EnterRhombusMode, 220, 180, "120 × 80" )]
    public void EachShapeToolShowsItsSize( string tool, float toX, float toY, string expected )
    {
        Assert.Equal( expected, Text( Drag( tool, toX, toY ) ) );
    }

    [Fact]
    public void ARegularPolygonShowsTheBoxOfTheShapeItDraws( )
    {
        var s = Drag( "enter_polygon_mode", 220, 220 );
        var text = Text( s );

        Assert.NotNull( text );
        Assert.Contains( " × ", text, StringComparison.Ordinal );
    }

    [Fact]
    public void ASizeIsRoundedLikeTheMeasureToolsAndHasSpacesAroundTheTimes( )
    {
        Assert.Equal( "120 × 80", Text( Drag( "enter_rectangle_mode", 220.4f, 179.6f ) ) );
        Assert.Equal( "5 px", Text( Drag( "enter_line_mode", 103, 104 ) ) );
    }

    [Theory]
    [InlineData( "enter_pen_mode" )]
    [InlineData( CommandNames.EnterHighlighterMode )]
    [InlineData( CommandNames.EnterTextMode )]
    [InlineData( CommandNames.EnterStickyNoteMode )]
    [InlineData( CommandNames.EnterCalloutMode )]
    [InlineData( CommandNames.EnterObjectEraserMode )]
    [InlineData( CommandNames.EnterFreeformPolygonMode )]
    [InlineData( CommandNames.EnterSelectMode )]
    public void OtherToolsShowNoBadge( string tool )
    {
        Assert.Null( Node( Drag( tool, 220, 180 ) ) );
    }

    [Fact]
    public void TheShapePenShowsNoBadge( )
    {
        var s = Scenario
            .StartCanvas( )
            .Key( TestKeys.S )
            .Press( 100, 100 )
            .Move( 220, 180 );

        Assert.Null( Node( s ) );
    }

    [Fact]
    public void ZoomDoesNotChangeTheNumbers( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.ZoomIn );

        s.App.SettleView( );
        var zoom = s.App.State.Viewport.Zoom;
        s
            .Press( 100, 100 )
            .Move( 340, 260 );

        Assert.True( zoom > 1 );
        Assert.Equal( $"{MathF.Round( 240 / zoom )} × {MathF.Round( 160 / zoom )}", Text( s ) );
    }

    [Fact]
    public void ALineMeasuredAtZoomShowsSceneUnits( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterLineMode )
            .Command( CommandNames.ZoomIn );

        s.App.SettleView( );
        var zoom = s.App.State.Viewport.Zoom;
        s
            .Press( 100, 100 )
            .Move( 340, 100 );

        Assert.Equal( $"{MathF.Round( 240 / zoom )} px", Text( s ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterRectangleMode, 100.5f, 180 )]
    [InlineData( CommandNames.EnterRectangleMode, 220, 100.5f )]
    [InlineData( CommandNames.EnterLineMode, 100.25f, 100.25f )]
    [InlineData( CommandNames.EnterTriangleMode, 100.5f, 180 )]
    public void ATinyDragShowsNothingAndAClickShowsNothing( string tool, float toX, float toY )
    {
        Assert.Null( Node( Drag( tool, toX, toY ) ) );
        Assert.Null( Node( Drag( tool, 100, 100 ) ) );
    }

    [Theory]
    [InlineData( CommandNames.EnterRectangleMode, 1 )]
    [InlineData( CommandNames.EnterRectangleMode, 8 )]
    [InlineData( CommandNames.EnterEllipseMode, 8 )]
    [InlineData( CommandNames.EnterRedactionMode, 8 )]
    [InlineData( CommandNames.EnterLineMode, 1 )]
    [InlineData( CommandNames.EnterLineMode, 8 )]
    [InlineData( CommandNames.EnterArrowMode, 8 )]
    [InlineData( CommandNames.EnterTriangleMode, 1 )]
    [InlineData( CommandNames.EnterTriangleMode, 8 )]
    public void TheSmallestDragIsThreeScreenPixelsAtEveryZoom( string tool, float zoom )
    {
        var clicked = DragZoomed( tool, zoom, 0 );
        var slipped = DragZoomed( tool, zoom, 2 );
        var dragged = DragZoomed( tool, zoom, 4 );

        Assert.Null( Node( clicked ) );
        Assert.Null( Node( slipped ) );
        Assert.NotNull( Node( dragged ) );
        Assert.Empty( clicked.Release( ).Scene.Shapes );
        Assert.Empty( slipped.Release( ).Scene.Shapes );
        Assert.Single( dragged.Release( ).Scene.Shapes );
    }

    private static Scenario DragZoomed( string tool, float zoom, float pixels )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( tool );

        s.App.State.Viewport = s.App.State.Viewport with { Zoom = zoom };

        return s
            .Press( 100, 100 )
            .Move( 100 + pixels, 100 + pixels );
    }

    [Fact]
    public void TheSettingTurnedOffShowsNothing( )
    {
        var config = new AppConfig { Drawing = new( ) { ShowShapeSize = false } };

        Assert.Null( Node( Drag( "enter_rectangle_mode", 220, 180, config: config ) ) );
        Assert.NotNull( Node( Drag( "enter_rectangle_mode", 220, 180 ) ) );
    }

    [Fact]
    public void TheBadgeSitsBelowAndRightOfThePointerWithAGap( )
    {
        var bounds = Node( Drag( "enter_rectangle_mode", 220, 180 ) )!.Bounds;

        Assert.Equal( 220 + ShapeSizeBadgeTestValues.Gap, bounds.Left );
        Assert.Equal( 180 + ShapeSizeBadgeTestValues.Gap, bounds.Top );
        Assert.Equal( (112, 24), (bounds.Width, bounds.Height) );
    }

    [Fact]
    public void TheBadgeFlipsLeftOfThePointerNearTheRightEdge( )
    {
        var bounds = Node( Drag( "enter_rectangle_mode", 780, 180 ) )!.Bounds;

        Assert.Equal( 780 - ShapeSizeBadgeTestValues.Gap, bounds.Right );
        Assert.Equal( 180 + ShapeSizeBadgeTestValues.Gap, bounds.Top );
    }

    [Fact]
    public void TheBadgeFlipsAboveThePointerNearTheBottomEdge( )
    {
        var bounds = Node( Drag( "enter_rectangle_mode", 220, 590 ) )!.Bounds;

        Assert.Equal( 590 - ShapeSizeBadgeTestValues.Gap, bounds.Bottom );
        Assert.Equal( 220 + ShapeSizeBadgeTestValues.Gap, bounds.Left );
    }

    [Fact]
    public void TheBadgeFlipsInBothAxesInTheCornerAndStaysInsideTheViewport( )
    {
        var bounds = Node( Drag( "enter_rectangle_mode", 799, 599 ) )!.Bounds;

        Assert.True( bounds.Left >= ShapeSizeBadgeTestValues.Margin );
        Assert.True( bounds.Top >= ShapeSizeBadgeTestValues.Margin );
        Assert.True( bounds.Right <= 800 - ShapeSizeBadgeTestValues.Margin );
        Assert.True( bounds.Bottom <= 600 - ShapeSizeBadgeTestValues.Margin );
        Assert.True( bounds is { Right: < 799, Bottom: < 599 } );
    }

    [Fact]
    public void TheBadgeIsClampedByTheMarginWhereNeitherSideFits( )
    {
        var s = Scenario.StartCanvas( size: new Size2( 130, 600 ) );
        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 10, 100 )
            .Move( 65, 180 );

        var bounds = Node( s )!.Bounds;

        Assert.True( bounds.Left >= ShapeSizeBadgeTestValues.Margin );
        Assert.True( bounds.Right <= 130 - ShapeSizeBadgeTestValues.Margin );
    }

    [Fact]
    public void TheBadgeIsChromeInThePresentationLayerAndNotInTheScene( )
    {
        var s = Drag( "enter_rectangle_mode", 220, 180 );
        var node = Node( s )!;

        Assert.Equal( (NodeLayer.Presentation, NodeSpace.Screen), (node.Key.Layer, node.Space) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void TheBadgeGoesAfterACommitAndLeavesNoTraceInTheScene( )
    {
        var s = Drag( "enter_rectangle_mode", 220, 180 );

        Assert.NotNull( Node( s ) );
        s.Release( );

        Assert.Null( Node( s ) );
        var rectangle = Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( (120, 80), (rectangle.Size.Width, rectangle.Size.Height) );
    }

    [Fact]
    public void TheBadgeGoesAfterACancel( )
    {
        var s = Drag( "enter_rectangle_mode", 220, 180 );

        Assert.NotNull( Node( s ) );
        s.Key( TestKeys.Escape );

        Assert.Null( Node( s ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ThePolygonBadgeGoesAfterACommitAndACancel( )
    {
        var committed = Drag( "enter_triangle_mode", 220, 180 );

        Assert.NotNull( Node( committed ) );
        committed.Release( );
        Assert.Null( Node( committed ) );

        var canceled = Drag( "enter_triangle_mode", 220, 180 );
        canceled.Key( TestKeys.Escape );
        Assert.Null( Node( canceled ) );
    }

    [Fact]
    public void ADragThatGrowsFromTinyToLargeShowsTheBadgeOnlyOnceItWouldCommit( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 100, 100 )
            .Move( 100.5f, 100.5f );

        Assert.Null( Node( s ) );
        s.Move( 130, 150 );

        Assert.Equal( "30 × 50", Text( s ) );
    }

    [Fact]
    public void TheBadgeFollowsThePointerWhileTheSizeIsTheShapes( )
    {
        var s = Drag( "enter_rectangle_mode", 220, 180 );
        s.Move( 300, 250 );

        var node = Node( s )!;

        Assert.Equal( "200 × 150", Text( s ) );
        Assert.Equal( 300 + ShapeSizeBadgeTestValues.Gap, node.Bounds.Left );
    }
}

internal static class ShapeSizeBadgeTestValues
{
    internal const float Gap = 15;

    internal const float Margin = 6;
}
