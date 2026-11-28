using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Wayscriber's rectangle eraser brush: the pixel eraser can sweep an upright square of its width instead of a circle. The round brush stays
/// the default; the object eraser erases whole objects the same way with either brush, as Wayscriber's stroke eraser does.
/// </summary>
public sealed class RectangleEraserTests
{
    private static Session Drawing( out ImmutableArray<Shape> shapes )
    {
        var session = Session.Create( );
        var pen = session.Tools.StyleFor( Tool.Pen );
        shapes =
        [
            new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100, 300 ), 0 ),
                Style = pen,
                Points = [new( 0, 0 ), new( 200, 0 ), new( 400, 0 )],
                Kind = StrokeKind.Pen
            },
            new LineShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100, 350 ), 0 ),
                Style = pen,
                End = new( 400, 0 )
            },
            new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 250, 380 ), 0 ),
                Style = pen,
                Size = new( 100, 40 )
            }
        ];

        return session with
        {
            Document = session.Document with
            {
                Scenes = [session.Document.Scenes[0] with { Shapes = shapes, Background = new BoardBackground( new( 248, 249, 252 ) ) }]
            }
        };
    }

    private static Scenario RectangleEraser( Session session ) =>
        Scenario
            .Start( session: session )
            .RunById( CommandNames.EraserShapeRectangle )
            .Command( CommandNames.SetDrawingThickness, 20f );

    [Fact]
    public void TheRoundBrushIsTheDefaultAndTheSettingCanStartTheRectangle( )
    {
        Assert.Equal( EraserShape.Round, Scenario.Start( ).App.State.EraserShape );
        Assert.Equal( EraserShape.Rectangle, Scenario
            .Start( new AppConfig { Drawing = new( ) { EraserShape = DefaultEraserShape.Rectangle } } )
            .App.State.EraserShape );
    }

    [Fact]
    public void ChoosingABrushChoosesThePixelEraserWithIt( )
    {
        var s = Scenario
            .Start( )
            .RunById( CommandNames.EraserShapeRectangle );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( (EraserMode.Pixel, EraserShape.Rectangle), (s.App.State.EraserMode, s.App.State.EraserShape) );

        s.RunById( CommandNames.EraserShapeRound );

        Assert.Equal( (EraserMode.Pixel, EraserShape.Round), (s.App.State.EraserMode, s.App.State.EraserShape) );
    }

    /// <summary>
    /// A square of side 20 held 10 below the ink still covers it from side to side: centerline x 287..313 goes, where the round brush there
    /// reaches only a chord of 2 × √69.
    /// </summary>
    [Fact]
    public void ThePixelEraserCutsTheInkAcrossTheWholeSquare( )
    {
        var s = RectangleEraser( Drawing( out var shapes ) );

        s
            .Press( 300, 310 )
            .Move( 300, 311 )
            .Release( );

        var pieces = s
            .Scene.Shapes.OfType<StrokeShape>( )
            .ToArray( );

        Assert.Equal( 2, pieces.Length );
        Assert.Equal( shapes[0].Id, pieces[0].Id );
        Assert.Equal( 287 - 100, pieces[0].Points[^1].X, 2 );
        Assert.Equal( 313 - 100, pieces[1].Points[0].X, 2 );
        Assert.Equal( shapes[1..], s.Scene.Shapes[2..] );
    }

    [Fact]
    public void TheRoundPixelEraserLeavesMoreOfTheSameInk( )
    {
        var s = RectangleEraser( Drawing( out _ ) ).RunById( CommandNames.EraserShapeRound );

        s
            .Press( 300, 310 )
            .Move( 300, 311 )
            .Release( );

        var pieces = s
            .Scene.Shapes.OfType<StrokeShape>( )
            .ToArray( );

        Assert.Equal( 2, pieces.Length );
        Assert.True( pieces[0].Points[^1].X > 287 - 100 + 4, $"The round brush cut to {pieces[0].Points[^1].X}" );
    }

    /// <summary>The object eraser takes whole objects along the pointer's path, whichever brush the pixel eraser has.</summary>
    [Fact]
    public void TheObjectEraserErasesWholeObjectsWithTheRectangleBrushChosen( )
    {
        var s = RectangleEraser( Drawing( out var shapes ) ).Command( CommandNames.EraserModeObject );

        Assert.Equal( (EraserMode.Object, EraserShape.Rectangle), (s.App.State.EraserMode, s.App.State.EraserShape) );

        s
            .Press( 300, 280 )
            .Move( 300, 340 )
            .Move( 300, 390 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.Undo );
        Assert.Equal( shapes, s.Scene.Shapes );
    }

    [Fact]
    public void TheBrushOutlineIsAnUprightSquareOnlyInPixelMode( )
    {
        var s = RectangleEraser( Drawing( out _ ) ).Move( 210, 200 );

        var brush = Assert.IsType<EraserBrushVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == "eraser-brush" )
            .Payload );

        Assert.Equal( new EraserBrushVisual( new( 210, 200 ), 10, EraserShape.Rectangle ), brush );

        s
            .Command( CommandNames.EraserModeObject )
            .Move( 220, 200 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );
    }

    [Fact]
    public void TheToolbarOffersBothBrushesWithThePixelEraser( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterObjectEraserMode );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "toolbar:eraser-rectangle" );

        s.Command( CommandNames.EraserModePixel );
        var rectangle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:eraser-rectangle" ).Bounds.Center;

        s
            .Press( rectangle.X, rectangle.Y )
            .Release( );

        Assert.Equal( EraserShape.Rectangle, s.App.State.EraserShape );
        Assert.True( Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "toolbar:eraser-rectangle" )
                .Payload )
            .Checked );
    }

    /// <summary>A reload that changes the setting changes the brush; one that leaves it keeps the brush chosen in the overlay.</summary>
    [Fact]
    public void AReloadAppliesAChangedSettingAndKeepsAnUnchangedOne( )
    {
        var s = Scenario.Start( );
        var rectangle = new AppConfig { Drawing = new( ) { EraserShape = DefaultEraserShape.Rectangle } };

        s.App.ApplyConfiguration( rectangle );

        Assert.Equal( EraserShape.Rectangle, s.App.State.EraserShape );

        s.RunById( CommandNames.EraserShapeRound );
        s.App.ApplyConfiguration( rectangle with { Drawing = rectangle.Drawing with { FontSize = 30 } } );

        Assert.Equal( EraserShape.Round, s.App.State.EraserShape );

        s.Command( CommandNames.ClearSavedToolState );

        Assert.Equal( EraserShape.Rectangle, s.App.State.EraserShape );
    }

    [Fact]
    public void APresetSlotKeepsTheRectangleBrush( )
    {
        var s = RectangleEraser( Drawing( out _ ) ).Command( PresetSlotCommands.Save( 1 ) );

        Assert.True( s.App.State.StyleLibrary.PresetSlots[0]!.RectangleEraser );

        s
            .RunById( CommandNames.EraserShapeRound )
            .Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( (EraserMode.Pixel, EraserShape.Rectangle), (s.App.State.EraserMode, s.App.State.EraserShape) );
    }
}
