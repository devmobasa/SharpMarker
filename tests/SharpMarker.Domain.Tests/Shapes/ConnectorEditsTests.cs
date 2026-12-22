using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

/// <summary>Attached arrows end on their targets' outlines and settle with every edit; a gone target or an arrow moved away detaches.</summary>
public sealed class ConnectorEditsTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private const float Gap = 5.5f;

    private static readonly Style Line = ToolSettings.Create( ).StyleFor( Tool.Arrow ) with { Width = 3 };

    private static RectangleShape Box( float x, float y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle ),
        Size = new( 100, 60 )
    };

    private static ArrowShape Arrow( ShapeId? start, ShapeId? end ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 0, 0 ), 0 ),
        Style = Line,
        Start = new( 50, 30 ),
        End = new( 450, 30 ),
        StartAttachment = start,
        EndAttachment = end
    };

    private static Scene SceneOf( params Shape[] shapes ) => Scene.Create( "Page" ) with { Shapes = [.. shapes] };

    private static ArrowShape Settle( Scene before, Scene after )
    {
        var settled = Connectors.Reconcile( before, after, Kinds, Context );

        return Assert.IsType<ArrowShape>( settled.Shapes.Single( Connectors.IsArrow ) );
    }

    [Fact]
    public void BothEndsSitOnTheOutlinesFacingEachOther( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var scene = SceneOf( left, right, Arrow( left.Id, right.Id ) );

        var arrow = Settle( scene, scene );

        Assert.Equal( 100 + Gap, arrow.Start.X, 2 );
        Assert.Equal( 400 - Gap, arrow.End.X, 2 );
        Assert.Equal( 30, arrow.Start.Y, 2 );
    }

    [Fact]
    public void AnEllipseUsesItsTrueOutline( )
    {
        var round = new EllipseShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Ellipse ),
            Size = new( 100, 100 )
        };

        var free = Arrow( null, round.Id ) with { Start = new( 200, 200 ), End = new( 50, 50 ) };
        var scene = SceneOf( round, free );

        var arrow = Settle( scene, scene );

        // The corner of the box is 70.7 from the centre; the ellipse's edge along the diagonal is 50.
        var reached = MathF.Sqrt( MathF.Pow( arrow.End.X - 50, 2 ) + MathF.Pow( arrow.End.Y - 50, 2 ) );
        Assert.Equal( 50 + Gap, reached, 1 );
    }

    [Fact]
    public void MovingATargetBringsTheArrow( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var before = SceneOf( left, right, Arrow( left.Id, right.Id ) );
        var moved = SceneEdits
            .Move( before, [right.Id], new( 0, 300 ) ).Value;

        var arrow = Settle( before, moved );

        Assert.True( arrow.End.Y > 200 );
        Assert.Equal( right.Id, arrow.EndAttachment );
    }

    [Fact]
    public void ADeletedTargetLeavesTheEndWhereItWasAndDetached( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var before = SceneOf( left, right, Arrow( left.Id, right.Id ) );
        var settled = Settle( before, before );
        var removed = SceneEdits
            .Remove( SceneOf( left, right, settled ), [right.Id] ).Value;

        var arrow = Settle( before, removed );

        Assert.Null( arrow.EndAttachment );
        Assert.Equal( left.Id, arrow.StartAttachment );
        Assert.Equal( settled.End, arrow.End );
    }

    [Fact]
    public void MovingTheArrowAwayDetachesItAndANudgeDoesNot( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var before = SceneOf( left, right, Arrow( left.Id, right.Id ) );
        var settled = SceneOf( left, right, Settle( before, before ) );
        var id = settled.Shapes[2].Id;

        var nudged = Settle( settled, SceneEdits.Move( settled, [id], new( 1, 1 ) ).Value );
        var moved = Settle( settled, SceneEdits.Move( settled, [id], new( 0, 500 ) ).Value );

        Assert.Equal( right.Id, nudged.EndAttachment );
        Assert.Null( moved.StartAttachment );
        Assert.Null( moved.EndAttachment );
    }

    [Fact]
    public void AnotherLineWidthKeepsBothEndsAttachedAtTheNewGap( )
    {
        Gen.Select( Gen.Float[1, 60], Gen.Float[1, 60], Gen.Float[-300, 300] )
            .Sample( ( was, width, y ) =>
            {
                var left = Box( 0, 0 );
                var right = Box( 400, y );
                var drawn = Arrow( left.Id, right.Id ) with { Style = Line with { Width = was } };
                var before = SceneOf( left, right, drawn );
                var settled = SceneOf( left, right, Settle( before, before ) );

                var arrow = Settle( settled, SceneEdits.Restyle( settled, [drawn.Id], Line with { Width = width } ).Value );

                var fresh = SceneOf( left, right, drawn with { Style = Line with { Width = width } } );
                Assert.Equal( Settle( fresh, fresh ), arrow );
                Assert.Equal( (left.Id, right.Id), (arrow.StartAttachment, arrow.EndAttachment) );
            } );
    }

    [Fact]
    public void ALockedArrowThatItsTargetLeftBehindDoesNotJumpToItOnceUnlocked( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var drawn = SceneOf( left, right, Arrow( left.Id, right.Id ) );
        var locked = SceneOf( left, right, Settle( drawn, drawn ) with { Locked = true } );

        var movedOn = Connectors.Reconcile( locked, SceneEdits.Move( locked, [right.Id], new( 0, 300 ) ).Value, Kinds, Context );
        var end = Assert.IsType<ArrowShape>( movedOn.Shapes[2] ).End;
        var unlocked = Settle( movedOn, movedOn with { Shapes = movedOn.Shapes.SetItem( 2, movedOn.Shapes[2] with { Locked = false } ) } );

        Assert.Equal( end, unlocked.End );
        Assert.Null( unlocked.EndAttachment );
        Assert.Equal( left.Id, unlocked.StartAttachment );
    }

    [Fact]
    public void ALockedArrowKeepsItsEndsAndARotatedOneComesUpright( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var locked = Arrow( left.Id, right.Id ) with { Locked = true };
        var scene = SceneOf( left, right, locked );

        Assert.Equal( 450, Settle( scene, scene ).End.X );

        var turned = Arrow( left.Id, right.Id ) with { Placement = new( new( 0, 0 ), 0.5f ) };
        var rotated = SceneOf( left, right, turned );

        Assert.Equal( 0, Settle( SceneOf( left, right ), rotated ).Placement.Rotation );
    }

    [Fact]
    public void AnArrowIsNoTargetAndAMissingAttachmentIsDropped( )
    {
        var other = Arrow( null, null );
        var scene = SceneOf( other, Arrow( other.Id, ShapeId.New( ) ) with { Id = ShapeId.New( ) } );

        var settled = Connectors.Reconcile( scene, scene, Kinds, Context );

        Assert.All( settled.Shapes, shape => Assert.False( Connectors.HasAttachment( shape ) ) );
    }

    [Fact]
    public void CopiesKeepAttachmentsToWhatCameWithThem( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var arrow = Arrow( left.Id, right.Id );
        var scene = SceneOf( left, right, arrow );

        var both = SceneEdits.Duplicate( scene, [left.Id, arrow.Id], new( 0, 100 ), Kinds ).Value;
        var alone = SceneEdits.Duplicate( scene, [arrow.Id], new( 0, 100 ), Kinds ).Value;

        var copied = Assert.IsType<ArrowShape>( both.Shapes[^1] );
        Assert.Equal( both.Shapes[^2].Id, copied.StartAttachment );
        Assert.Null( copied.EndAttachment );
        Assert.False( Connectors.HasAttachment( alone.Shapes[^1] ) );
    }

    [Fact]
    public void ACopiedPageKeepsItsArrowsOnItsOwnShapes( )
    {
        var left = Box( 0, 0 );
        var right = Box( 400, 0 );
        var session = Session.Create( );
        var page = session.Document.Scenes[0];
        var filled = session with
        {
            Document = session.Document with
            {
                Scenes = session.Document.Scenes.Replace( page, page with { Shapes = [left, right, Arrow( left.Id, right.Id )] } )
            }
        };

        var copied = DocumentEdits.Duplicate( filled, page.Id ).Value.Document.Scenes[1];
        var arrow = Assert.IsType<ArrowShape>( copied.Shapes[2] );

        Assert.Equal( copied.Shapes[0].Id, arrow.StartAttachment );
        Assert.Equal( copied.Shapes[1].Id, arrow.EndAttachment );
    }

    [Fact]
    public void AnUnrelatedEditKeepsTheSceneAndEverySettledArrow( )
    {
        var place = Gen.Select( Gen.Float[-5_000, 5_000], Gen.Float[-5_000, 5_000] );

        Gen.Select( place, place, place, Gen.Bool )
            .Sample( ( left, right, free, both ) =>
            {
                var from = Box( left.Item1, left.Item2 );
                var to = Box( right.Item1, right.Item2 );
                var arrow = Arrow( from.Id, both ? to.Id : null ) with { Placement = new( new( free.Item1, free.Item2 ), 0 ) };
                var drawn = SceneOf( from, to, arrow );
                var settled = Connectors.Reconcile( drawn, drawn, Kinds, Context );
                var edited = SceneEdits.Add( settled, [Box( 9_000, 9_000 )] ).Value;

                Assert.Same( edited, Connectors.Reconcile( settled, edited, Kinds, Context ) );
            } );
    }

    [Fact]
    public void OnlyTheArrowOfAMovedTargetIsReplaced( )
    {
        var left = Box( 0, 0 );
        var middle = Box( 400, 0 );
        var right = Box( 800, 0 );
        var drawn = SceneOf( left, middle, right, Arrow( left.Id, middle.Id ), Arrow( left.Id, right.Id ) );
        var settled = Connectors.Reconcile( drawn, drawn, Kinds, Context );

        var moved = Connectors.Reconcile( settled, SceneEdits.Move( settled, [right.Id], new( 0, 300 ) ).Value, Kinds, Context );

        Assert.Same( settled.Shapes[3], moved.Shapes[3] );
        Assert.NotEqual( settled.Shapes[4], moved.Shapes[4] );
    }

    [Fact]
    public void APageWithoutAttachmentsComesBackAsItWas( )
    {
        var scene = SceneOf( Box( 0, 0 ), Arrow( null, null ) );

        Assert.Same( scene, Connectors.Reconcile( scene, scene, Kinds, Context ) );
    }
}
