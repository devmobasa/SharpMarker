using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SelectionEditingInteractionTests
{

    [Fact]
    public void BlankCanvasClickAndHandleClickWithoutMotionDoNotEdit( )
    {
        var s = Box( );
        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 200, 210 )
            .Release( );

        var count = s.UndoCount;
        s
            .Press( 300, 250 )
            .Release( );

        Assert.Equal( count, s.UndoCount );
        s = Scenario
            .Start( )
            .Command( CommandNames.EnterEllipseMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        s
            .Press( 200, 200 )
            .Release( );

        Assert.Empty( s.App.State.Selection );
        Assert.Equal( count, s.UndoCount );
    }

    [Fact]
    public void SmoothShiftWheelUsesItsMultiplierAndUnselectedShiftTabStartsAtLast( )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 400 )
            .Scroll( 1, Modifiers.Shift, ScrollSource.Continuous );

        Assert.Equal( 21.47f, s.Session.Tools.Text.Size, 3 );
        s = Box( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 400, 300 )
            .Move( 440, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Key( TestKeys.ShiftTab );

        Assert.Equal( s.Scene.Shapes[^1].Id, s.App.State.Primary );
    }

    private static Scenario Box( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 200, 200 )
        .Move( 300, 250 )
        .Release( );

    [Fact]
    public void LockedResizeReportsLocksAndDoesNotCreateHistory( )
    {
        var s = PanelScenario
            .Selected( )
            .Command( CommandNames.LockSelection );

        var count = s.UndoCount;
        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( handle.X + 40, handle.Y + 20 )
            .Release( );

        Assert.Equal( "The selection is locked", s.App.State.Notices.Text );
        Assert.Equal( count, s.UndoCount );
    }

    [Theory]
    [InlineData( "nw" )]
    [InlineData( "n" )]
    public void TextResizeKeepsTheOppositeHandleFixed( string handle )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "hello" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var bounds = s.App.State.Kinds.WorldBounds( s.Scene.Shapes[0], s.App.State.ShapeContext );
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:" + handle ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X - 40, grip.Y - 40 )
            .Release( );

        var after = s.App.State.Kinds.WorldBounds( s.Scene.Shapes[0], s.App.State.ShapeContext );
        Assert.Equal( handle == "n" ? bounds.Center.X : bounds.Right, handle == "n" ? after.Center.X : after.Right, 3 );
        Assert.Equal( bounds.Bottom, after.Bottom, 3 );
        Assert.True( after.Width > bounds.Width );
    }

    [Fact]
    public void MultiSelectionHandlesFollowFontPreviewAndCancel( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "One" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterTextMode )
            .Press( 480, 330 )
            .Release( )
            .Text( "Two" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var before = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds;

        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "fontSize", new PropertyValue.Number( 100 ) );
        Assert.NotEqual( before, s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" )
            .Bounds );

        edit.Cancel( );
        Assert.Equal( before, s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" )
            .Bounds );
    }

    [Fact]
    public void RotatedBoxResizeKeepsTheOppositeLocalCornerAndPreviewHandlesFollow( )
    {
        var session = Session.Create( );
        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Style = session.Tools.StyleFor( Tool.Pen ),
            Size = new( 100, 50 ),
            Placement = new( new( 300, 200 ), MathF.PI / 2 )
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [box] }] } };
        var s = Scenario
            .Start( session: session )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var corner = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;

        var opposite = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:nw" ).Bounds.Center;

        s
            .Press( corner.X, corner.Y )
            .Move( corner.X - 50, corner.Y + 100 );

        var previewGrip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;

        Assert.InRange( (previewGrip - new Point2( corner.X - 50, corner.Y + 100 )).Length, 0, 0.001f );
        s.Release( );
        var resized = Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 200, resized.Size.Width, 3 );
        Assert.Equal( 100, resized.Size.Height, 3 );
        var nextOpposite = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:nw" ).Bounds.Center;

        Assert.True( (nextOpposite - opposite).Length < 0.001f );
    }

    [Fact]
    public void ShiftEdgeResizeCanShrinkAndCornerUsesTheDominantDimension( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        s
            .Press( 300, 225 )
            .Move( 250, 225, Modifiers.Shift )
            .Release( Modifiers.Shift );

        Assert.Equal( new Size2( 50, 25 ), Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) )
            .Size );
    }

    [Fact]
    public void SquareHandleHitAreaAcceptsItsCorners( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 200, 200 )
            .Move( 300, 250 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 305, 255 )
            .Move( 350, 275 )
            .Release( );

        Assert.Equal( new Size2( 150, 75 ), Assert.IsType<RectangleShape>( Assert.Single( s.Scene.Shapes ) )
            .Size );
    }

    [Fact]
    public void AStrokeDoesNotForceAspectOnAnEntireMixedSelection( )
    {
        var session = Session.Create( );
        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Size = new( 100, 50 ),
            Style = session.Tools.StyleFor( Tool.Pen )
        };

        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = box.Placement,
            Style = box.Style,
            Points = [default, new( 100, 50 )]
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [box, stroke] }] } };
        var s = Scenario
            .Start( session: session )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Press( 300, 250 )
            .Move( 400, 280 )
            .Release( );

        Assert.Equal( new Size2( 200, 80 ), Assert.IsType<RectangleShape>( s.Scene.Shapes[0] )
            .Size );
    }
}
