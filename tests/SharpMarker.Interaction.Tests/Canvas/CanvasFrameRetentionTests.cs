using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CanvasFrameRetentionTests
{

    [Fact]
    public void FramesShareDocumentNodesAndKeepTheirOwnMovePreview( )
    {
        var s = PanelScenario.Selected( );
        var initial = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        s
            .Press( 250, 220 )
            .Move( 270, 230 );

        var first = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        s.Move( 300, 240 );
        var second = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        Assert.Equal( initial.Nodes, first.Nodes );
        Assert.Equal( first.Nodes, second.Nodes );
        Assert.Equal( s.Scene.Shapes[0].Id, first.Nodes[0].Key.Shape );
        Assert.Equal( new Vector2( 20, 10 ), Assert.IsType<MoveVisual>( first.Preview )
            .Offset );

        Assert.Equal( new Vector2( 50, 20 ), Assert.IsType<MoveVisual>( second.Preview )
            .Offset );

        s.Release( );
        var committed = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        Assert.NotEqual( initial.Nodes, committed.Nodes );
        Assert.Equal( new Point2( 200, 200 ), Assert.IsAssignableFrom<Shape>( first.Nodes[0].Payload )
            .Placement.Origin );

        Assert.Equal( new Point2( 250, 220 ), Assert.IsAssignableFrom<Shape>( committed.Nodes[0].Payload )
            .Placement.Origin );

        Assert.Null( committed.Preview );
    }

    [Fact]
    public void OldInkFrameKeepsItsPointsAsTheStrokeGrowsAndBuildDoesNotPublish( )
    {
        var s = Scenario
            .Start( )
            .Press( 200, 200 );

        for ( var index = 1; index < 70; index++ )
        {
            s.Move( 200 + index, 200 );
        }

        var committed = s.Session;
        var old = Assert.IsType<InkVisual>( s
            .App.Build( )
            .Single( node => node.Payload is InkVisual )
            .Payload );

        var points = InkPoints( old );
        for ( var index = 70; index < 140; index++ )
        {
            s.Move( 200 + index, 200 );
        }

        var next = Assert.IsType<InkVisual>( s
            .App.Build( )
            .Single( node => node.Payload is InkVisual )
            .Payload );

        Assert.Equal( points, InkPoints( old ) );
        Assert.Equal( 70, points.Length );
        Assert.Equal( 140, InkPoints( next )
            .Length );

        Assert.Same( committed, s.Session );
        Assert.Empty( s.Scene.Shapes );
    }

    private static Point2[] InkPoints( InkVisual visual )
    {
        var blocks = new Stack<InkBlock>( );
        for ( var block = visual.Blocks; block is not null; block = block.Previous )
        {
            blocks.Push( block );
        }

        return [.. blocks.SelectMany( block => block.Points ), .. visual.Tail];
    }

    [Fact]
    public void InkDecimationUsesSceneDistanceWhenZoomed( )
    {
        var s = Scenario
            .Start( )
            .Move( 200, 200 )
            .Command( CommandNames.ZoomIn )
            .Press( 300, 300 )
            .Move( 300.8f, 300 )
            .Release( );

        Assert.Single( Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) )
            .Points );
    }
}
