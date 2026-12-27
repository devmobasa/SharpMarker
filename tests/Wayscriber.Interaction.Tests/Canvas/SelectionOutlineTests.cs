using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

/// <summary>
/// Several selected objects each get an outline inside the shared frame, so an object that only lies between them does not look selected.
/// </summary>
public sealed class SelectionOutlineTests
{
    private const float Left = 200;

    private const float Middle = 400;

    private const float Right = 600;

    private const long TenThousandSelectionBudget = 200_000;

    [Fact]
    public void AnObjectBetweenTheSelectedOnesHasNoOutline( )
    {
        var s = LeftAndRightSelected( );

        var frame = Frame( s );
        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( 2, frame.Objects.Length );
        Assert.Contains( frame.Objects, outline => Around( outline, Left ) );
        Assert.Contains( frame.Objects, outline => Around( outline, Right ) );
        Assert.DoesNotContain( frame.Objects, outline => Around( outline, Middle ) );
    }

    [Fact]
    public void ASingleObjectHasOnlyItsFrame( )
    {
        var s = Boxes( )
            .Press( Left, 225 )
            .Release( );

        Assert.Single( s.App.State.Selection );
        Assert.Empty( Frame( s ).Objects );
    }

    [Fact]
    public void AGroupIsOneObject( )
    {
        var s = LeftAndRightSelected( )
            .Command( CommandNames.GroupSelection );

        Assert.Empty( Frame( s ).Objects );

        s
            .Press( Middle, 225, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Equal( 3, s.App.State.Selection.Length );
        Assert.Equal( 2, Frame( s ).Objects.Length );
    }

    [Fact]
    public void AMoveShowsTheFrameAloneAndItsEndOutlinesTheObjectsWhereTheyAre( )
    {
        var s = LeftAndRightSelected( );
        s
            .Press( Left, 225 )
            .Move( Left + 10, 325 );

        Assert.Empty( Frame( s ).Objects );

        s.Release( );
        var moved = Frame( s );
        Assert.Equal( 2, moved.Objects.Length );
        AssertAroundTheFrame( moved );
    }

    [Fact]
    public void AResizeShowsTheFrameAloneAndItsEndRestoresTheOutlines( )
    {
        var s = LeftAndRightSelected( );
        var before = Frame( s );
        s
            .Press( before.BottomRight.X, before.BottomRight.Y )
            .Move( before.BottomRight.X + 40, before.BottomRight.Y + 30 );

        Assert.Empty( Frame( s ).Objects );

        s.Release( );
        var resized = Frame( s );
        Assert.Equal( 2, resized.Objects.Length );
        AssertAroundTheFrame( resized );
    }

    [Fact]
    public void ARotateDragShowsTheFrameAloneAndItsEndRestoresTheOutlines( )
    {
        var s = LeftAndRightSelected( );
        var handle = Frame( s ).RotateHandle;
        Assert.NotNull( handle );

        s
            .Press( handle.Value.X, handle.Value.Y )
            .Move( handle.Value.X + 50, handle.Value.Y + 20 );

        Assert.Empty( Frame( s ).Objects );

        s.Release( );
        Assert.Equal( 2, Frame( s ).Objects.Length );
    }

    [Theory]
    [InlineData( Wayscriber.Domain.DrawingPropertyNames.Stroke, 2 )]
    [InlineData( Wayscriber.Domain.DrawingPropertyNames.Opacity, 2 )]
    [InlineData( Wayscriber.Domain.DrawingPropertyNames.Width, 0 )]
    [InlineData( Wayscriber.Domain.DrawingPropertyNames.FontSize, 0 )]
    public void AStylePreviewKeepsOutlinesOnlyForAppearanceProperties( string property, int expected )
    {
        var s = LeftAndRightSelected( );
        var ids = s.App.State.Selection.ToHashSet( );
        PropertyValue value = property == Wayscriber.Domain.DrawingPropertyNames.Stroke
            ? new PropertyValue.Color( DrawingColors.Named( "blue" ) )
            : new PropertyValue.Number( 24 );

        var holder = new object( );
        var visual = new StyleVisual( ids, new( property ), value );
        s.App.State.PreviewSlot.Take( holder, new( s.Scene, shape => shape, visual: ( ) => visual ) );

        Assert.Equal( expected, Frame( s ).Objects.Length );
    }

    [Fact]
    public void ARestylePreviewHidesTheOutlines( )
    {
        var s = LeftAndRightSelected( );
        var holder = new object( );
        var restyle = new RestyleVisual( ImmutableDictionary<ShapeId, Shape>.Empty );
        s.App.State.PreviewSlot.Take( holder, new( s.Scene, shape => shape, visual: ( ) => restyle ) );

        Assert.Empty( Frame( s ).Objects );
    }

    [Fact]
    public void ZoomingKeepsTheOutlinesOnTheObjects( )
    {
        var s = LeftAndRightSelected( );
        var before = Frame( s );
        s.Command( CommandNames.ZoomIn );

        var zoomed = Frame( s );
        Assert.NotEqual( before.TopLeft, zoomed.TopLeft );
        AssertAroundTheFrame( zoomed );
    }

    [Fact]
    public void PanningKeepsTheOutlinesOnTheObjects( )
    {
        var s = LeftAndRightSelected( );
        var before = Frame( s );
        var shifted = s.App.State.Viewport with { Pan = new( 50, -30 ) };
        s.App.State.Viewport = shifted;

        var panned = Frame( s );
        Assert.Equal( before.TopLeft.X + 50, panned.TopLeft.X, 0.01f );
        Assert.Equal( before.TopLeft.Y - 30, panned.TopLeft.Y, 0.01f );
        Assert.Equal( 2, panned.Objects.Length );
        AssertAroundTheFrame( panned );
    }

    [Fact]
    public void TwoHundredDistinctObjectsFromTwoHundredAndOneShapesAreAllOutlined( )
    {
        var s = GestureBoundaryAllocationTests.Start( 201, 1 );
        var shapes = s.Scene.Shapes;
        var group = GroupId.New( );
        var grouped = shapes
            .SetItem( 0, shapes[0] with { Group = group } )
            .SetItem( 1, shapes[1] with { Group = group } );

        ReplaceScene( s, s.Scene with { Shapes = grouped } );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.Equal( 201, s.App.State.Selection.Length );
        Assert.Equal( 200, Frame( s ).Objects.Length );
    }

    [Fact]
    public void RotatedObjectsKeepOutlinesAlongTheirRotatedEdges( )
    {
        var s = LeftAndRightSelected( );
        var angle = MathF.PI / 6;
        var shapes = s.Scene.Shapes;
        var rotated = shapes.Select( shape => shape with { Placement = shape.Placement with { Rotation = angle } } ).ToImmutableArray( );
        ReplaceScene( s, s.Scene with { Shapes = rotated } );

        var frame = Frame( s );
        Assert.Equal( 2, frame.Objects.Length );
        foreach ( var outline in frame.Objects )
        {
            var dx = outline.TopRight.X - outline.TopLeft.X;
            var dy = outline.TopRight.Y - outline.TopLeft.Y;
            Assert.Equal( angle, MathF.Atan2( dy, dx ), 0.01f );
        }
    }

    [Fact]
    public void NonStrokedShapesAreNotInflatedByStyleWidth( )
    {
        var s = Scenario.Start( );
        var wide = s.Session.Tools.StyleFor( Tool.Pen ) with { Width = 30 };
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 100 ), 0 ),
            Style = wide,
            Text = "Hello",
            TextStyle = s.Session.Tools.Text
        };

        var redaction = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 100 ), 0 ),
            Style = wide,
            Area = new( RedactionAreaKind.Rectangle, new( 80, 60 ) )
        };

        ReplaceScene( s, s.Scene with { Shapes = [text, redaction] } );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var frame = Frame( s );
        Assert.Equal( 2, frame.Objects.Length );
        var redactionOutline = frame.Objects.Single( outline => outline.TopLeft.X > 250 );
        Assert.Equal( 300, redactionOutline.TopLeft.X, 0.01f );
        Assert.Equal( 100, redactionOutline.TopLeft.Y, 0.01f );
        Assert.Equal( 380, redactionOutline.BottomRight.X, 0.01f );
        Assert.Equal( 160, redactionOutline.BottomRight.Y, 0.01f );

        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 500, 100 ), 0 ),
            Style = wide,
            Asset = new AssetId( new string( 'a', 64 ) ),
            Size = new( 80, 60 )
        };

        var direct = SelectionFrame.ForObjects( [text, image], s.App.State.Kinds, s.App.State.ShapeContext );
        Assert.Equal( 2, direct.Length );
        var imageFrame = direct.Single( item => item.Bounds.Left > 400 );
        Assert.Equal( new Rect2( 500, 100, 580, 160 ), imageFrame.Bounds );
        var textBounds = s.App.State.Kinds.WorldBounds( text, s.App.State.ShapeContext );
        Assert.Equal( textBounds, direct.Single( item => item.Bounds.Left < 400 ).Bounds );
    }

    [Fact]
    public void EditingASelectedShapesWidthUpdatesItsOutline( )
    {
        var s = LeftAndRightSelected( );
        var before = Frame( s );
        var widthBefore = before.TopLeft.X - before.Objects.Min( outline => outline.TopLeft.X );

        var firstId = s.App.State.Selection[0];
        var updated = s
            .Scene.Shapes.Select( shape => shape.Id == firstId ? shape with { Style = shape.Style with { Width = 24 } } : shape )
            .ToImmutableArray( );

        ReplaceScene( s, s.Scene with { Shapes = updated } );

        var after = Frame( s );
        var widthAfter = after.TopLeft.X - after.Objects.Min( outline => outline.TopLeft.X );
        Assert.True( widthAfter > widthBefore );
        Assert.Equal( 12, widthAfter, 0.01f );
    }

    [Fact]
    public void SelectingTenThousandShapesExitsEarlyWithoutFullGrouping( )
    {
        var s = GestureBoundaryAllocationTests.Start( 10_000, 1 );
        var shapes = s.Scene.Shapes;
        var kinds = s.App.State.Kinds;
        var context = s.App.State.ShapeContext;

        // Warm up once before measuring.
        Assert.Empty( SelectionFrame.ForObjects( shapes, kinds, context ) );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var outlines = SelectionFrame.ForObjects( shapes, kinds, context );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Empty( outlines );
        Assert.True( allocated <= TenThousandSelectionBudget, $"ForObjects allocated {allocated} bytes for 10,000 shapes." );
    }

    [Theory]
    [InlineData( 200, 200 )]
    [InlineData( 201, 0 )]
    public void VeryManyObjectsShowTheFrameAlone( int count, int outlined )
    {
        var s = GestureBoundaryAllocationTests
            .Start( count, 1 )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.Equal( count, s.App.State.Selection.Length );
        Assert.Equal( outlined, Frame( s ).Objects.Length );
    }

    private static Scenario Boxes( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode );

        foreach ( var left in new[] { Left, Middle, Right } )
        {
            s
                .Press( left, 200 )
                .Move( left + 100, 250 )
                .Release( );
        }

        return s.Command( CommandNames.EnterSelectMode );
    }

    private static Scenario LeftAndRightSelected( ) => Boxes( )
        .Press( Left, 225 )
        .Release( )
        .Press( Right, 225, Modifiers.Shift )
        .Release( Modifiers.Shift );

    private static SelectionFrameVisual Frame( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<SelectionFrameVisual>( )
        .Single( );

    /// <summary>The outer objects' outlines lie half a line width outside the frame, which follows the middle of the lines.</summary>
    private static void AssertAroundTheFrame( SelectionFrameVisual frame )
    {
        var first = frame.Objects.MinBy( outline => outline.TopLeft.X );
        var last = frame.Objects.MaxBy( outline => outline.BottomRight.X );

        Assert.InRange( frame.TopLeft.X - first.TopLeft.X, 1, 10 );
        Assert.InRange( frame.TopLeft.Y - first.TopLeft.Y, 1, 10 );
        Assert.InRange( last.BottomRight.X - frame.BottomRight.X, 1, 10 );
        Assert.InRange( last.BottomRight.Y - frame.BottomRight.Y, 1, 10 );
    }

    private static void ReplaceScene( Scenario s, Scene scene ) => s.App.State.Publish( s.Session.WithPages( [scene] ) );

    /// <summary>Whether the outline surrounds the box drawn from this left edge, and no other one.</summary>
    private static bool Around( SelectionOutline outline, float left ) =>
        MathF.Abs( outline.TopLeft.X - left ) < 10 && MathF.Abs( outline.BottomRight.X - (left + 100) ) < 10;
}
