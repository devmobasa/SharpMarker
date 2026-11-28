using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

/// <summary>Align and distribute work on visual bounds and items: a group is one, a locked item stays, and one command is one edit.</summary>
public sealed class ArrangeEditsTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    private static RectangleShape Box( float x, float y, float width = 10, float height = 10 ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = ToolSettings.Create( ).StyleFor( Tool.Rectangle ),
        Size = new( width, height )
    };

    private static Scene SceneOf( params Shape[] shapes ) => Scene.Create( "Page" ) with { Shapes = [.. shapes] };

    private static float[] Lefts( Scene scene ) => [.. scene.Shapes.Select( shape => Kinds.WorldBounds( shape, Context ).Left )];

    private static float[] Tops( Scene scene ) => [.. scene.Shapes.Select( shape => Kinds.WorldBounds( shape, Context ).Top )];

    private static Scene Done( EditResult<Scene> edit )
    {
        Assert.True( edit.Success );

        return edit.Value;
    }

    [Theory]
    [InlineData( AlignEdge.Left, 20, 20, 20 )]
    [InlineData( AlignEdge.Right, 80, 70, 90 )]
    [InlineData( AlignEdge.Center, 50, 45, 55 )]
    public void AlignUsesTheSelectionsOwnBounds( AlignEdge edge, float first, float second, float third )
    {
        var boxes = new Shape[] { Box( 20, 0, 20 ), Box( 50, 30, 30 ), Box( 90, 60, 10 ) };

        var moved = Done( SceneEdits.Align( SceneOf( boxes ), boxes.Select( shape => shape.Id ), edge, Kinds, Context ) );

        Assert.Equal( [first, second, third], Lefts( moved ) );
    }

    [Fact]
    public void ALockedItemStaysAndStillCountsAsAReference( )
    {
        var locked = Box( 0, 0 ) with { Locked = true };
        var free = Box( 50, 30 );

        var moved = Done( SceneEdits.Align( SceneOf( locked, free ), [locked.Id, free.Id], AlignEdge.Left, Kinds, Context ) );

        Assert.Equal( [0f, 0f], Lefts( moved ) );
    }

    [Fact]
    public void AGroupMovesAsOneItem( )
    {
        var group = GroupId.New( );
        var first = Box( 40, 0 ) with { Group = group };
        var second = Box( 70, 0 ) with { Group = group };
        var other = Box( 0, 30 );

        var moved = Done( SceneEdits.Align( SceneOf( first, second, other ), [first.Id, other.Id], AlignEdge.Left, Kinds, Context ) );

        Assert.Equal( [0f, 30f, 0f], Lefts( moved ) );
    }

    [Fact]
    public void DistributeKeepsTheEndsAndEvensTheGaps( )
    {
        var boxes = new Shape[] { Box( 0, 0 ), Box( 15, 0 ), Box( 100, 0 ) };

        var moved = Done( SceneEdits.Distribute( SceneOf( boxes ), boxes.Select( shape => shape.Id ), horizontally: true, Kinds, Context ) );

        Assert.Equal( [0f, 50f, 100f], Lefts( moved ) );
    }

    [Fact]
    public void DistributeWorksDownAndWithDifferentSizes( )
    {
        var boxes = new Shape[] { Box( 0, 0, 10, 10 ), Box( 0, 12, 10, 30 ), Box( 0, 90, 10, 10 ) };

        var moved = Done( SceneEdits.Distribute( SceneOf( boxes ), boxes.Select( shape => shape.Id ), horizontally: false, Kinds, Context ) );

        Assert.Equal( [0f, 35f, 90f], Tops( moved ) );
    }

    [Fact]
    public void WhatIsAlreadyInLineIsNoEditAndTooFewAreRefused( )
    {
        var boxes = new Shape[] { Box( 0, 0 ), Box( 0, 30 ) };
        var aligned = SceneEdits.Align( SceneOf( boxes ), boxes.Select( shape => shape.Id ), AlignEdge.Left, Kinds, Context );
        var tooFew = SceneEdits.Distribute( SceneOf( boxes ), boxes.Select( shape => shape.Id ), horizontally: true, Kinds, Context );

        Assert.Equal( EditRefusal.NoChange, aligned.Refusal );
        Assert.Equal( EditRefusal.NoSelection, tooFew.Refusal );
    }
}

/// <summary>A PDF's pages as a new board: in order, fitted to the view, opened on the first, and only what fits.</summary>
public sealed class ImportBoardTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly Rect2 View = new( 0, 0, 800, 600 );

    private static AssetInfo Asset( int index, int bytes = 1024 )
    {
        var id = index.ToString( "x64", System.Globalization.CultureInfo.InvariantCulture );

        return new( new( id ), "image/png", 400, 600, bytes );
    }

    [Fact]
    public void PagesJoinANewBoardInOrderAndItOpensOnTheFirst( )
    {
        var session = Session.Create( );

        var made = ImageSceneEdits.ImportBoard( session, "Slides", [Asset( 1 ), Asset( 2 )], Kinds, View );

        Assert.True( made.Success );
        var document = made.Value.Document;
        var board = document.Boards[^1];
        var pages = document.PagesOf( board.Id ).ToArray( );
        Assert.Equal( "Slides", board.Name );
        Assert.Equal( ["Page 1", "Page 2"], pages.Select( page => page.Name ) );
        Assert.Equal( pages[0].Id, document.Active.Id );
        Assert.Equal( new Rect2( 200, 0, 600, 600 ), (( ImageBackground ) pages[0].Background).Frame );
    }

    [Theory]
    [InlineData( "   ", "PDF" )]
    [InlineData( "  Slides  ", "Slides" )]
    public void ANameIsTrimmedAndNeverEmpty( string name, string expected )
    {
        var made = ImageSceneEdits.ImportBoard( Session.Create( ), name, [Asset( 1 )], Kinds, View );

        Assert.Equal( expected, made.Value.Document.Boards[^1].Name );
    }

    [Fact]
    public void ALongFileNameFitsABoardName( )
    {
        var name = new string( 'a', 63 ) + "\U0001F600" + new string( 'b', 40 );

        var made = ImageSceneEdits.ImportBoard( Session.Create( ), name, [Asset( 1 )], Kinds, View );

        Assert.True( made.Success );
        Assert.Equal( new string( 'a', 63 ), made.Value.Document.Boards[^1].Name );
    }

    [Fact]
    public void PagesPastTheBudgetAreLeftOutAndNotEvenOneRefuses( )
    {
        var session = Session.Create( );
        var heavy = ( int ) (ImageSceneEdits.LiveBytes / 2);

        var partly = ImageSceneEdits.ImportBoard( session, "Big", [Asset( 1, heavy - 1 ), Asset( 2, heavy - 1 ), Asset( 3, heavy - 1 )], Kinds, View );
        var none = ImageSceneEdits.ImportBoard( session, "Huge", [Asset( 4, ( int ) ImageSceneEdits.LiveBytes + 1 )], Kinds, View );

        Assert.Equal( 2, partly.Value.Document.PagesOf( partly.Value.Document.Boards[^1].Id ).Count( ) );
        Assert.False( none.Success );
        Assert.Same( session, none.Value );
    }
}
