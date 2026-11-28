using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A commit changes a few shapes of a page, so the canvas keeps the document nodes of the others, bounds and all, and builds nodes only for
/// what is new; and a selection the commit kept whole stays the same array, so what remembers it does not count it as changed.
/// </summary>
public sealed class DocumentNodeRetentionTests
{
    [Fact]
    public void AStrokeKeepsTheNodesOfTheShapesAlreadyOnThePage( )
    {
        var s = GestureBoundaryAllocationTests.Start( 50, 1 );
        var before = DocumentNodes( s );
        s
            .Press( 300, 300 )
            .Move( 340, 320 )
            .Release( );

        var after = DocumentNodes( s );
        Assert.Equal( before.Length + 1, after.Length );
        for ( var index = 0; index < before.Length; index++ )
        {
            Assert.Same( before[index], after[index] );
        }

        Assert.Equal( s.App.State.Kinds.WorldBounds( s.Scene.Shapes[^1], s.App.State.ShapeContext ), after[^1].Bounds );
    }

    [Fact]
    public void AChangedShapeGetsANewNodeAndAnErasedOneLeaves( )
    {
        var s = GestureBoundaryAllocationTests
            .Start( 3, 1 )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectNextObject );

        var before = DocumentNodes( s );
        var moved = s.App.State.Selection[0];
        s.Command( CommandNames.NudgeSelectionRight );
        var nudged = DocumentNodes( s );
        Assert.Equal( before.Length, nudged.Length );
        foreach ( var node in nudged )
        {
            var shape = ( Shape ) node.Payload;
            Assert.Equal( s.App.State.Kinds.WorldBounds( shape, s.App.State.ShapeContext ), node.Bounds );
            Assert.Equal( shape.Id != moved, before.Any( earlier => ReferenceEquals( earlier, node ) ) );
        }

        s.Command( CommandNames.DeleteSelected );
        var deleted = DocumentNodes( s );
        Assert.Equal( before.Length - 1, deleted.Length );
        Assert.DoesNotContain( deleted, node => node.Key.Shape == moved );
        Assert.All( deleted, node => Assert.Contains( nudged, earlier => ReferenceEquals( earlier, node ) ) );
    }

    [Fact]
    public void ACommitThatKeepsTheSelectionWholeKeepsItsArray( )
    {
        var s = GestureBoundaryAllocationTests
            .Start( 3, 1 )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectNextObject );

        var selection = s.App.State.Selection;
        s.Command( CommandNames.NudgeSelectionRight );
        Assert.Equal( 1, s.UndoCount );
        Assert.True( selection == s.App.State.Selection );

        s.Command( CommandNames.DeleteSelected );
        Assert.Empty( s.App.State.Selection );
    }

    private static DisplayNode[] DocumentNodes( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( )
            .Nodes
    ];
}
