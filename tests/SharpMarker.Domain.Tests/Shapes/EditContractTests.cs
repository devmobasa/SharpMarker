using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class EditContractTests
{
    [Fact]
    public void AddReplaceLockAndDuplicatePreserveIdentityOrderAndProtectedTargets( )
    {
        var a = DocumentContractTests.Box( );
        var b = DocumentContractTests.Box( );
        var scene = Scene.Create( "Scene" ) with { Shapes = [a, b] };
        Assert.Equal( EditRefusal.DuplicateId, SceneEdits.Add( scene, [a] )
            .Refusal );

        var replacement = b with { Style = b.Style with { Width = 10 } };
        var changed = SceneEdits.Replace( scene, [replacement] ).Value;

        Assert.Same( a, changed.Shapes[0] );
        Assert.Same( replacement, changed.Shapes[1] );
        var locked = SceneEdits.Lock( scene, [a.Id] ).Value;

        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Duplicate( locked, [a.Id], default, KindCatalog.Create( ) )
            .Refusal );

        var copied = SceneEdits.Duplicate( locked, [a.Id, b.Id], new Vector2( 12, 12 ), KindCatalog.Create( ) ).Value;

        Assert.Equal( 3, copied.Shapes.Length );
        Assert.NotEqual( b.Id, copied.Shapes[2].Id );
        Assert.Equal( new Point2( 12, 12 ), copied.Shapes[2].Placement.Origin );
        Assert.Equal( EditRefusal.NothingLocked, SceneEdits.Unlock( scene, [b.Id] )
            .Refusal );
    }

    [Fact]
    public void EmptyTextDeletesOnlyAnEditableTextAndCalloutPlacementValidatesRadius( )
    {
        var box = DocumentContractTests.Box( );
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Style = box.Style,
            Placement = default,
            Text = "hi",
            TextStyle = new( "Sans", 20 )
        };

        var scene = Scene.Create( "Scene" ) with { Shapes = [box, text] };
        Assert.Equal( EditRefusal.InvalidValue, SceneEdits.SetText( scene, box.Id, "", KindCatalog.Create( ), new( new EmptyText( ), _ => null ) )
            .Refusal );

        Assert.Equal( new[] { box.Id }, SceneEdits
            .SetText( scene, text.Id, "", KindCatalog.Create( ), new( new EmptyText( ), _ => null ) )
            .Value.Shapes.Select( shape => shape.Id ) );

        Assert.Equal( EditRefusal.InvalidValue, SceneEdits.PlaceCallout( scene, default, box.Style, float.NaN )
            .Refusal );

        var placed = SceneEdits.PlaceCallout( scene, new Point2( 7, 8 ), box.Style ).Value;

        Assert.Equal( 1, (( CalloutShape ) placed.Shapes[2]).Number );
        Assert.Equal( 2, placed.NextCallout );
        Assert.Equal( EditRefusal.CounterExhausted, SceneEdits.PlaceCallout( scene with { NextCallout = int.MaxValue }, default, box.Style )
            .Refusal );
    }

    [Fact]
    public void SceneRenameRebasesDrawingHistoryAndNewSceneDoesNotInheritImage( )
    {
        var session = Session.Create( );
        var before = session.Document.Scenes[0];
        var image = new ImageBackground( new AssetId( new string( 'a', 64 ) ) ) { Underlay = new Rgba( 1, 2, 3 ) };
        var after = before with { Shapes = [DocumentContractTests.Box( )], Background = image };
        session = session with
        {
            Document = session.Document with { Scenes = [after] },
            Histories = session.Histories.SetItem( after.Id, new( [new( "Draw", before, after )], [] ) )
        };

        var renamed = DocumentEdits.Rename( session, after.Id, " Intro " ).Value;

        Assert.Equal( "Intro", renamed.Document.Scenes[0].Name );
        Assert.Equal( "Intro", renamed
            .Histories[after.Id]
            .Undo[0].Before.Name );

        var created = DocumentEdits.Create( renamed ).Value;

        Assert.IsType<InheritBackground>( created.Document.Scenes[1].Background );
        var reordered = DocumentEdits.Reorder( created, after.Id, 1 ).Value;

        Assert.Equal( after.Id, reordered.Document.Scenes[1].Id );
        Assert.Equal( created.Document.ActiveScene, reordered.Document.ActiveScene );
    }

    [Fact]
    public void SceneCapsRefuseCreationAndEvictOnlyOldestDeletedHistory( )
    {
        // Overlay's one page does not count against the limit.
        var session = Session.Create( );
        for ( var i = 0; i < DocumentEdits.SceneLimit; i++ )
        {
            session = DocumentEdits.Create( session ).Value;
        }

        Assert.Equal( DocumentEdits.SceneLimit + 1, session.Document.Scenes.Length );
        Assert.Equal( EditRefusal.SceneLimit, DocumentEdits.Create( session )
            .Refusal );

        Assert.Equal( EditRefusal.SceneLimit, DocumentEdits.Duplicate( session, session.Document.ActiveScene )
            .Refusal );

        var ids = session
            .Document.Scenes.Take( 11 )
            .Select( scene => scene.Id )
            .ToArray( );

        foreach ( var id in ids )
        {
            session = DocumentEdits.Delete( session, id, DateTimeOffset.UnixEpoch ).Value;
        }

        Assert.Equal( 10, session.Document.DeletedScenes.Length );
        Assert.Equal( ids[1], session.Document.DeletedScenes[0].Scene.Id );
        Assert.False( session.Histories.ContainsKey( ids[0] ) );
        Assert.True( session.Histories.ContainsKey( ids[1] ) );
    }

    [Fact]
    public void ClearPreservesImageLockedShapesAndWholeLockedGroups( )
    {
        var group = GroupId.New( );
        var a = DocumentContractTests.Box( ) with { Group = group, Locked = true };
        var b = DocumentContractTests.Box( ) with { Group = group };
        var c = DocumentContractTests.Box( );
        var image = new ImageBackground( new AssetId( new string( 'a', 64 ) ) );
        var scene = Scene.Create( "Scene", image ) with { Shapes = [a, b, c] };
        var result = SceneEdits.Clear( scene );
        Assert.True( result.Success );
        Assert.Equal( new[] { a, b }, result.Value.Shapes );
        Assert.Same( image, result.Value.Background );
        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Remove( result.Value, [b.Id] )
            .Refusal );

        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Move( result.Value, [b.Id], new Vector2( 5, 5 ) )
            .Refusal );

        Assert.Equal( EditRefusal.AllLocked, SceneEdits.Restyle( result.Value, [b.Id], a.Style with { Width = 8 } )
            .Refusal );

        var unlocked = SceneEdits.Unlock( result.Value, [b.Id] ).Value;

        Assert.All( unlocked.Shapes, shape => Assert.False( shape.Locked ) );
        Assert.Empty( SceneEdits.Remove( unlocked, [b.Id] )
            .Value.Shapes );
    }

    [Fact]
    public void MultiObjectTransformIsAtomicWhenSecondReplacementThrows( )
    {
        var a = DocumentContractTests.Box( );
        var b = DocumentContractTests.Box( );
        var scene = Scene.Create( "Scene" ) with { Shapes = [a, b] };
        var count = 0;
        Assert.Throws<InvalidOperationException>( ( ) => SceneEdits.Transform( scene, [a.Id, b.Id],
            shape => ++count == 1
                ? shape with { Placement = new Placement( new Point2( 20, 20 ), 0 ) }
                : throw new InvalidOperationException( "Second replacement failed" ) ) );

        Assert.Same( a, scene.Shapes[0] );
        Assert.Equal( default, a.Placement.Origin );
    }

    [Fact]
    public void GroupingMovesSelectionTogetherAtItsFrontmostPositionAndReorderMovesBlocks( )
    {
        var a = DocumentContractTests.Box( );
        var b = DocumentContractTests.Box( );
        var c = DocumentContractTests.Box( );
        var d = DocumentContractTests.Box( );
        var scene = Scene.Create( "Scene" ) with { Shapes = [a, b, c, d] };
        var grouped = SceneEdits.Group( scene, [a.Id, c.Id] ).Value;

        Assert.Equal( new[] { b.Id, a.Id, c.Id, d.Id }, grouped.Shapes.Select( shape => shape.Id ) );
        Assert.NotNull( grouped.Shapes[1].Group );
        Assert.Equal( grouped.Shapes[1].Group, grouped.Shapes[2].Group );
        var forward = SceneEdits.Reorder( grouped, [a.Id], OrderOperation.Forward ).Value;

        Assert.Equal( new[] { b.Id, d.Id, a.Id, c.Id }, forward.Shapes.Select( shape => shape.Id ) );
        var backward = SceneEdits.Reorder( grouped, [c.Id], OrderOperation.Backward ).Value;

        Assert.Equal( new[] { a.Id, c.Id, b.Id, d.Id }, backward.Shapes.Select( shape => shape.Id ) );
        Assert.All( SceneEdits.Ungroup( grouped, [a.Id] )
            .Value.Shapes, shape => Assert.Null( shape.Group ) );

        Assert.Equal( EditRefusal.AlreadyGrouped, SceneEdits.Group( grouped, [a.Id] )
            .Refusal );
    }

    [Fact]
    public void PasteRenumbersCountersRemapsGroupsAndUnlocksCopies( )
    {
        var group = GroupId.New( );
        var style = DocumentContractTests.Box( ).Style;

        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Group = group,
            Locked = true,
            Placement = default,
            Style = style,
            Number = 9
        };

        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Group = group,
            Placement = default,
            Style = style,
            Label = 8
        };

        var scene = Scene.Create( "Scene" ) with { NextCallout = 3, NextArrowLabel = 2 };
        var pasted = SceneEdits.Paste( scene, [callout, arrow], new Vector2( 12, 12 ), KindCatalog.Create( ) ).Value;

        Assert.Equal( 3, (( CalloutShape ) pasted.Shapes[0]).Number );
        Assert.Equal( 2, (( ArrowShape ) pasted.Shapes[1]).Label );
        Assert.Equal( 4, pasted.NextCallout );
        Assert.Equal( 3, pasted.NextArrowLabel );
        Assert.NotEqual( callout.Id, pasted.Shapes[0].Id );
        Assert.NotEqual( group, pasted.Shapes[0].Group );
        Assert.Equal( pasted.Shapes[0].Group, pasted.Shapes[1].Group );
        Assert.False( pasted.Shapes[0].Locked );
        Assert.Equal( new Point2( 12, 12 ), pasted.Shapes[0].Placement.Origin );
        Assert.True( callout.Locked );
        var exhausted = SceneEdits.Paste( scene with { NextCallout = int.MaxValue }, [callout], default, KindCatalog.Create( ) );
        Assert.Equal( EditRefusal.CounterExhausted, exhausted.Refusal );
    }

    [Fact]
    public void SceneDeleteRestoreKeepsContentHistoryIdsAndCountersWhileDuplicateCreatesNewIds( )
    {
        var session = Session.Create( );
        var initial = session.Document.Scenes[0];
        var original = initial with { Shapes = [DocumentContractTests.Box( )], NextCallout = 5 };
        session = session with { Document = session.Document with { Scenes = [original] } };
        var history = new SceneHistory( [new( "Draw", initial, original )], [] );
        session = session with { Histories = session.Histories.SetItem( original.Id, history ) };
        var added = DocumentEdits.Create( session ).Value;

        Assert.Equal( "Page 2", added.Document.Scenes[1].Name );
        var duplicate = DocumentEdits.Duplicate( session, original.Id ).Value;

        Assert.NotEqual( original.Id, duplicate.Document.Scenes[1].Id );
        Assert.NotEqual( original.Shapes[0].Id, duplicate
            .Document.Scenes[1]
            .Shapes[0].Id );

        Assert.Equal( 5, duplicate.Document.Scenes[1].NextCallout );
        Assert.Empty( duplicate.Histories[duplicate.Document.Scenes[1].Id].Undo );
        var deleted = DocumentEdits.Delete( added, original.Id, DateTimeOffset.UnixEpoch ).Value;

        var restored = DocumentEdits.Restore( deleted, KindCatalog.Create( ) ).Value;

        Assert.Same( original, restored.Document.Scenes[0] );
        Assert.Same( history, restored.Histories[original.Id] );

        // Overlay always has a page: deleting its only one leaves an empty one in its place.
        var emptied = DocumentEdits.Delete( session, original.Id, DateTimeOffset.UnixEpoch ).Value.Document;

        var fresh = Assert.Single( emptied.Scenes );
        Assert.Equal( (BoardId.Overlay, fresh.Id, fresh.Id), (fresh.Board, emptied.ActiveScene, emptied.ActiveBoard.ActivePage!.Value) );
        Assert.NotEqual( original.Id, fresh.Id );
        Assert.Empty( fresh.Shapes );
        Assert.Same( original, Assert.Single( emptied.DeletedScenes )
            .Scene );
    }

    private sealed class EmptyText : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new Size2( text.Length * style.Size / 2, style.Size ), [] );
    }
}
