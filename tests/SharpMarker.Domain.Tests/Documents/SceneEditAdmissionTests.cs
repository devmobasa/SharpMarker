using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class SceneEditAdmissionTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void ClearAndGroupingGiveDistinctActionableRefusals( )
    {
        var empty = Scene.Create( "Scene" );
        Assert.Equal( EditRefusal.NoDrawings, SceneEdits.Clear( empty )
            .Refusal );

        var asset = new AssetId( new string( 'a', 64 ) );
        Assert.Equal( EditRefusal.NoDrawingsWithImage, SceneEdits.Clear( empty with { Background = new ImageBackground( asset ) } )
            .Refusal );

        var a = DocumentContractTests.Box( ) with { Locked = true };
        var b = DocumentContractTests.Box( ) with { Locked = true };
        var locked = empty with { Shapes = [a, b] };
        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Clear( locked )
            .Refusal );

        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Group( locked, [a.Id, b.Id] )
            .Refusal );

        Assert.Equal( EditRefusal.NeedTwoObjects, SceneEdits.Group( empty with { Shapes = [a with { Locked = false }] }, [a.Id] )
            .Refusal );
    }

    [Fact]
    public void MultiDeleteUndoRestoresExactOrderAndExtremeReordersKeepSelectionOrder( )
    {
        var session = Session.Create( );
        var shapes = Enumerable
            .Range( 0, 6 )
            .Select( _ => ( Shape ) DocumentContractTests.Box( ) )
            .ToImmutableArray( );

        var scene = session.Document.Scenes[0] with { Shapes = shapes };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        var selected = new[] { shapes[1].Id, shapes[4].Id, shapes[2].Id };
        var removed = SceneEdits.Remove( scene, selected ).Value;

        session = HistoryEdits.Commit( session, scene.Id, removed, "Delete", Kinds ).Value;

        Assert.Equal( shapes.Select( shape => shape.Id ), HistoryEdits
            .Undo( session, scene.Id, Kinds )
            .Value.Document.Scenes[0]
            .Shapes.Select( shape => shape.Id ) );

        Assert.Equal( new[] { shapes[1].Id, shapes[2].Id, shapes[4].Id, shapes[0].Id, shapes[3].Id, shapes[5].Id }, SceneEdits
            .Reorder( scene, selected, OrderOperation.ToBack )
            .Value.Shapes.Select( shape => shape.Id ) );

        Assert.Equal( new[] { shapes[0].Id, shapes[3].Id, shapes[5].Id, shapes[1].Id, shapes[2].Id, shapes[4].Id }, SceneEdits
            .Reorder( scene, selected, OrderOperation.ToFront )
            .Value.Shapes.Select( shape => shape.Id ) );
    }

    // Finite inputs whose sum overflows must produce a typed refusal.
    [Theory]
    [InlineData( "Move" )]
    [InlineData( "Paste" )]
    [InlineData( "Duplicate" )]
    public void R3_MoveOverflowIsRefusalNotException( string operation )
    {
        var box = DocumentContractTests.Box( ) with { Placement = new( new Point2( 3e38f, 0 ), 0 ) };
        var scene = Scene.Create( "s" ) with { Shapes = [box] };
        var delta = new Vector2( 1e38f, 0 );
        var result = operation switch
        {
            "Move" => SceneEdits.Move( scene, [box.Id], delta ),
            "Paste" => SceneEdits.Paste( scene, [box], delta, Kinds ),
            _ => SceneEdits.Duplicate( scene, [box.Id], delta, Kinds )
        };

        Assert.Equal( EditRefusal.InvalidValue, result.Refusal );
        Assert.Same( scene, result.Value );
    }

    [Theory]
    [InlineData( "group" )]
    [InlineData( "reorder" )]
    [InlineData( "duplicate" )]
    public void MissingIdInAMixedSelectionRefusesTheWholeEdit( string edit )
    {
        var a = DocumentContractTests.Box( );
        var scene = Scene.Create( "Test" ) with { Shapes = [a, DocumentContractTests.Box( )] };
        var ids = new[] { a.Id, ShapeId.New( ) };
        var result = edit switch
        {
            "group" => SceneEdits.Group( scene, ids ),
            "reorder" => SceneEdits.Reorder( scene, ids, OrderOperation.ToFront ),
            _ => SceneEdits.Duplicate( scene, ids, default, Kinds )
        };

        Assert.Equal( EditRefusal.MissingTarget, result.Refusal );
        Assert.Same( scene, result.Value );
    }

    [Theory]
    [InlineData( "move" )]
    [InlineData( "paste" )]
    [InlineData( "commit" )]
    public void EditingLimitIsEnforcedBeforePublishingHistory( string edit )
    {
        var shape = DocumentContractTests.Box( );
        var session = Session.Create( );
        var scene = session.Document.Scenes[0] with { Shapes = [shape] };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        var delta = new Vector2( 2_000_000_000, 0 );
        if ( edit == "commit" )
        {
            var invalid = scene with { Shapes = [shape with { Placement = new( new( delta.X, 0 ), 0 ) }] };
            var result = HistoryEdits.Commit( session, scene.Id, invalid, "Invalid", Kinds );
            Assert.Equal( EditRefusal.InvalidValue, result.Refusal );
            Assert.Same( session, result.Value );

            return;
        }

        var changed = edit == "move" ? SceneEdits.Move( scene, [shape.Id], delta ) : SceneEdits.Paste( scene, [shape], delta, Kinds );
        Assert.Equal( EditRefusal.InvalidValue, changed.Refusal );
        Assert.Same( scene, changed.Value );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MoveRejectsUnknownTargetsBeforeExpandingGroups( bool includeKnown )
    {
        var box = DocumentContractTests.Box( );
        var scene = Scene.Create( "Scene" ) with { Shapes = [box] };
        ShapeId[] ids = includeKnown ? [box.Id, ShapeId.New( )] : [ShapeId.New( )];
        var result = SceneEdits.Move( scene, ids, new( 1, 2 ) );
        Assert.Equal( EditRefusal.MissingTarget, result.Refusal );
        Assert.Same( scene, result.Value );
    }

    [Fact]
    public void P7_ClearFullyLockedIsAllLocked( )
    {
        var scene = Scene.Create( "s" ) with { Shapes = [DocumentContractTests.Box( ) with { Locked = true }] };
        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Clear( scene )
            .Refusal );

        Assert.NotEqual( SceneEdits.Clear( scene )
            .Refusal, SceneEdits.Clear( Scene.Create( "e" ) )
            .Refusal );
    }
}
