using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PolygonInputTests
{
    [Theory]
    [InlineData( CommandNames.EnterTriangleMode, PolygonGeneratorKind.Triangle )]
    [InlineData( CommandNames.EnterParallelogramMode, PolygonGeneratorKind.Parallelogram )]
    [InlineData( CommandNames.EnterRhombusMode, PolygonGeneratorKind.Rhombus )]
    [InlineData( CommandNames.EnterPolygonMode, PolygonGeneratorKind.Regular )]
    public void DragGeneratorsCreateTheirVerticesAndOneUndoStep( string command, PolygonGeneratorKind kind )
    {
        foreach ( var end in new[] { new Point2( 500, 400 ), new Point2( 300, 400 ), new Point2( 500, 200 ), new Point2( 300, 200 ) } )
        {
            var s = Scenario
                .Start( )
                .Command( command )
                .Press( 400, 300 )
                .Move( end.X, end.Y )
                .Release( );

            var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
            Assert.Equal( kind, polygon.Generator.Kind );
            Assert.Equal( kind == PolygonGeneratorKind.Triangle ? 3 : kind == PolygonGeneratorKind.Regular ? 5 : 4, polygon.Vertices.Length );
            var bounds = s.App.State.Kinds.WorldBounds( polygon, s.App.State.ShapeContext );
            Assert.InRange( bounds.Width, 50, 100.001f );
            Assert.InRange( bounds.Height, 50, 100.001f );
            Assert.Equal( 1, s.UndoCount );
            s.Command( CommandNames.Undo );
            Assert.Empty( s.Scene.Shapes );
        }
    }

    [Fact]
    public void FreeformEnterDoubleClickBackspaceAndEscapeUseOneFrozenDraft( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode );

        s
            .Press( 300, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 350 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        s.Key( TestKeys.Backspace );
        s
            .Advance( 500 )
            .Press( 350, 350 )
            .Release( )
            .Key( TestKeys.Enter );

        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 3, polygon.Vertices.Length );
        Assert.Equal( 1, s.UndoCount );
        s
            .Advance( 500 )
            .Press( 500, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 600, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 600, 350 )
            .Release( )
            .Advance( 100 )
            .Press( 600, 350 )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 3, Assert.IsType<PolygonShape>( s.Scene.Shapes[1] )
            .Vertices.Length );

        s
            .Advance( 500 )
            .Press( 300, 400 )
            .Release( )
            .Key( TestKeys.Escape );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 2, s.UndoCount );
    }

    [Fact]
    public void AFreeformDraftWithOnlyCollinearPointsCannotCommit( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 400, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 500, 250 )
            .Release( )
            .Key( TestKeys.Enter );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        s.Key( TestKeys.Escape );
    }

    [Fact]
    public void RemovingARotatedFreeformVertexKeepsTheOthersFixedAndNeverDropsBelowThree( )
    {
        var session = Session.Create( );
        var polygon = new PolygonShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 250 ), 0.5f ),
            Style = session.Tools.StyleFor( Tool.Polygon ),
            Generator = new( PolygonGeneratorKind.Freeform ),
            Vertices = [new( 0, 0 ), new( 100, 0 ), new( 100, 100 ), new( 0, 100 )]
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [polygon] }] } };
        var s = Scenario
            .Start( session: session )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var kind = s.App.State.Kinds.For( polygon );
        var transform = polygon.Placement.Transform( kind.LocalBounds( polygon, s.App.State.ShapeContext ) );
        var original = polygon
            .Vertices.Skip( 1 )
            .Select( transform.Transform )
            .ToArray( );

        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:vertex:0" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y, Modifiers.Alt )
            .Release( Modifiers.Alt );

        var changed = Assert.IsType<PolygonShape>( s.Scene.Shapes[0] );
        Assert.Equal( 3, changed.Vertices.Length );
        Assert.Equal( 1, s.UndoCount );
        var nextTransform = changed.Placement.Transform( kind.LocalBounds( changed, s.App.State.ShapeContext ) );
        for ( var index = 0; index < 3; index++ )
        {
            Assert.InRange( (nextTransform.Transform( changed.Vertices[index] ) - original[index]).Length, 0, 0.001f );
        }

        var nextHandle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:vertex:0" ).Bounds.Center;

        s
            .Press( nextHandle.X, nextHandle.Y, Modifiers.Alt )
            .Release( Modifiers.Alt );

        Assert.Equal( changed, s.Scene.Shapes[0] );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( polygon, s.Scene.Shapes[0] );
    }

    [Fact]
    public void FreeformStyleAndGeneratorStayFrozenWhileDefaultColorsChange( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( );

        var color = s.Session.Tools.StyleFor( Tool.Polygon ).Stroke;

        s
            .Command( CommandNames.SetColorBlue )
            .Advance( 500 )
            .Press( 400, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 400, 350 )
            .Release( )
            .Key( TestKeys.Enter );

        var polygon = Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( color, polygon.Style.Stroke );
        Assert.Equal( PolygonGeneratorKind.Freeform, s.Session.Tools.Polygon.Kind );
        Assert.NotEqual( color, s.Session.Tools.StyleFor( Tool.Polygon )
            .Stroke );
    }

    [Fact]
    public void RegularSidesEntryAndFillToggleKeepTheirChosenDefaults( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterPolygonMode );

        s.App.State.Surfaces.Push( new SharpMarker.Interaction.Widgets.WidgetSurface( s.App.Widgets, "polygon-sides",
            new SharpMarker.Interaction.Widgets.Slider( "sides", "sides", 5, 3, 12 ), new( 300, 150, 432, 194 ) ) );

        s
            .Press( 410, 155 )
            .Release( )
            .Text( "7.4" )
            .Key( TestKeys.Enter );

        Assert.Equal( 7, s.Session.Tools.Polygon.Sides );
        s.App.State.Surfaces.Remove( new( "polygon-sides" ) );
        s.Command( CommandNames.SetDrawingFill, new PropertyValue.Color( new Rgba( 20, 80, 200 ) ) );
        var fill = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:fill" ).Bounds.Center;

        s
            .Press( fill.X, fill.Y )
            .Release( )
            .Press( fill.X, fill.Y )
            .Release( );

        Assert.Equal( new Rgba( 20, 80, 200 ), s.Session.Tools.StyleFor( Tool.Polygon )
            .Fill );

        s
            .Press( 300, 250 )
            .Move( 450, 400 )
            .Release( );

        Assert.Equal( 7, Assert.IsType<PolygonShape>( Assert.Single( s.Scene.Shapes ) )
            .Vertices.Length );
    }

    [Fact]
    public void EscapeClosesThePaletteBeforeCancelingTheFreeformDraft( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 400, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 400, 350 )
            .Release( );

        s
            .Command( CommandNames.OpenCommandPalette )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Enter );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void SidesCommandsRepeatAndUndoTheRegeneratedVertices( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterPolygonMode )
            .Press( 300, 250 )
            .Move( 450, 400 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var original = s.Scene.Shapes[0];
        s.Command( CommandNames.SetSelectionSides, new PropertyValue.Number( 7 ) );
        Assert.Equal( 7, Assert.IsType<PolygonShape>( s.Scene.Shapes[0] )
            .Vertices.Length );

        s.Command( CommandNames.Undo );
        Assert.Equal( original, s.Scene.Shapes[0] );
        s.Command( CommandNames.RepeatLastObjectAction );
        Assert.Equal( 7, Assert.IsType<PolygonShape>( s.Scene.Shapes[0] )
            .Vertices.Length );
    }

    [Fact]
    public void ReloadingDrawingSettingsKeepsTheChosenPolygonAndRememberedFill( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Command( CommandNames.SetDrawingFill, new PropertyValue.Color( new Rgba( 20, 80, 200 ) ) );

        var before = s.Session.Tools;
        s.App.ApplyConfiguration( new SharpMarker.Config.AppConfig { Drawing = new( ) { SmoothingPasses = 2 } } );
        Assert.Equal( before.Polygon, s.Session.Tools.Polygon );
        Assert.Equal( before.LastFill, s.Session.Tools.LastFill );
        Assert.Equal( 2, s.Session.Tools.SmoothingPasses );
    }

    [Fact]
    public void ClipboardPasteWaitsForAFreeformDraftWhileThePaletteStillOpens( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 400, 250 )
            .Release( )
            .Advance( 500 )
            .Press( 400, 350 )
            .Release( );

        Assert.False( s.App.Availability( CommandNames.PasteShapes )
            .Available );

        Assert.True( s.App.Availability( CommandNames.OpenCommandPalette )
            .Available );

        s
            .Command( CommandNames.OpenCommandPalette )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Enter );

        Assert.Single( s.Scene.Shapes );
    }
}
