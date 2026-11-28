using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Drawing an arrow onto shapes attaches it; moving a shape brings the arrow along in the same undo step and the live preview shows it.</summary>
public sealed class ConnectorTests
{
    private static Scenario TwoBoxesAndAnArrow( AppConfig? config = null, Modifiers mods = Modifiers.None )
    {
        var s = Scenario.Start( config, size: new( 1200, 800 ) ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.EnterRectangleMode );

        s.Press( 100, 100 ).Move( 200, 200 ).Release( );
        s.Press( 500, 100 ).Move( 600, 200 ).Release( );
        s.Command( CommandNames.EnterArrowMode );
        s.Press( 150, 150 ).Move( 300, 150, mods ).Move( 550, 150, mods ).Release( mods );

        return s.Command( CommandNames.EnterSelectMode );
    }

    private static ArrowShape Arrow( Scenario s ) => s
        .Scene.Shapes.OfType<ArrowShape>( )
        .Single( );

    [Fact]
    public void AnArrowDrawnBetweenShapesAttachesAtBothEnds( )
    {
        var s = TwoBoxesAndAnArrow( );
        var arrow = Arrow( s );

        Assert.Equal( s.Scene.Shapes[0].Id, arrow.StartAttachment );
        Assert.Equal( s.Scene.Shapes[1].Id, arrow.EndAttachment );
        Assert.True( arrow.Placement.Origin.X + arrow.Start.X > 200 );
        Assert.True( arrow.Placement.Origin.X + arrow.End.X < 500 );
    }

    [Fact]
    public void AltDrawsWithoutAttachingAndSoDoesTheSetting( )
    {
        var held = TwoBoxesAndAnArrow( mods: Modifiers.Alt );
        var off = TwoBoxesAndAnArrow( new( ) { Drawing = new( ) { ArrowsAttach = false } } );

        Assert.False( Connectors.HasAttachment( Arrow( held ) ) );
        Assert.False( Connectors.HasAttachment( Arrow( off ) ) );
    }

    [Fact]
    public void MovingAShapeBringsTheArrowInOneUndoStepAndThePreviewShowsIt( )
    {
        var s = TwoBoxesAndAnArrow( );
        var undo = s.UndoCount;
        var before = Arrow( s );

        s.Press( 550, 110 ).Release( );
        s.Press( 550, 150 ).Move( 550, 200 ).Move( 550, 400 );
        var document = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( );

        Assert.Contains( before.Id, document.Preview!.Followers.Keys );
        s.Release( );

        var moved = Arrow( s );
        Assert.True( moved.End.Y > before.End.Y + 100 );
        Assert.Equal( undo + 1, s.UndoCount );

        s.Command( CommandNames.Undo );
        Assert.Equal( before.End, Arrow( s ).End );
    }

    /// <summary>Frames built while the pointer rests show the same preview, the following arrow too, so the frame finds nothing changed.</summary>
    [Fact]
    public void FramesBuiltWhileThePointerRestsShowTheSamePreview( )
    {
        var s = TwoBoxesAndAnArrow( );

        s.Press( 550, 110 ).Release( );
        s.Press( 550, 150 ).Move( 550, 200 ).Move( 550, 400 );
        var first = Preview( s );
        var second = Preview( s );

        Assert.NotEmpty( first!.Followers );
        Assert.Equal( first, second );
    }

    private static ShapePreviewVisual? Preview( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<DocumentVisual>( )
        .Single( ).Preview;

    [Fact]
    public void DeletingAShapeDetachesTheArrowInTheSameStep( )
    {
        var s = TwoBoxesAndAnArrow( );

        s.Press( 550, 110 ).Release( ).Command( CommandNames.DeleteSelected );

        Assert.Null( Arrow( s ).EndAttachment );
        Assert.NotNull( Arrow( s ).StartAttachment );

        s.Command( CommandNames.Undo );
        Assert.NotNull( Arrow( s ).EndAttachment );
    }

    [Fact]
    public void AlignBringsTheArrowInOneStep( )
    {
        var s = TwoBoxesAndAnArrow( );
        var undo = s.UndoCount;
        var before = Arrow( s );

        s.Press( 550, 110 ).Release( );
        s.Press( 550, 150 ).Move( 550, 200 ).Move( 550, 500 ).Release( );
        s.Press( 150, 110, Modifiers.Shift ).Release( Modifiers.Shift ).Command( CommandNames.AlignTop );

        Assert.Equal( undo + 2, s.UndoCount );
        Assert.Equal( before.End.Y, Arrow( s ).End.Y, 1 );
    }
}
