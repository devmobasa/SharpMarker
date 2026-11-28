using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ShapeLimitTests
{
    [Fact]
    public void PixelErasingAtTheLimitKeepsBothFragmentsWithoutRefusal( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );

        s
            .Command( CommandNames.EnterPenMode )
            .Press( 100, 300 )
            .Move( 300, 300 )
            .Move( 500, 300 )
            .Release( );

        var original = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );

        s
            .Command( CommandNames.EraserModePixel )
            .Command( CommandNames.SetDrawingThickness, 20f );

        s
            .Press( 300, 250 )
            .Move( 300, 350 );

        Assert.Equal( 2, s.App.State.Preview!.Shapes.Length );
        s.Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.All( s.Scene.Shapes, shape => Assert.IsType<StrokeShape>( shape ) );
        Assert.Equal( original.Id, s.Scene.Shapes[0].Id );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
        s.Command( CommandNames.Undo );
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        s.Command( CommandNames.Redo );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void NewInkAndDuplicateAreRefusedAtTheLimit( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        var original = Assert.Single( s.Scene.Shapes );

        s
            .Command( CommandNames.EnterPenMode )
            .Press( 100, 300 )
            .Move( 500, 300 )
            .Release( );

        AssertFull( s, original );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.DuplicateSelected );

        AssertFull( s, original );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void UngroupingExistingContentAtOrAboveALoweredLimitSucceeds( int limit )
    {
        var s = TwoShapes( );

        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.GroupSelection );

        Assert.All( s.Scene.Shapes, shape => Assert.NotNull( shape.Group ) );
        LowerLimit( s, limit );
        s.Command( CommandNames.UngroupSelection );

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.All( s.Scene.Shapes, shape => Assert.Null( shape.Group ) );
        Assert.Equal( 4, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void ShapePenRecognitionAtTheLimitReplacesItsInk( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );

        s
            .Command( CommandNames.ToggleShapePen )
            .Press( 460, 300 );

        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        s.Release( );
        var circle = Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 2, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Equal( circle.Id, Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) ).Id );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void UndoingADeleteRestoresContentBeyondALoweredLimit( )
    {
        var s = TwoShapes( );
        var original = s.Scene.Shapes;

        s
            .Command( CommandNames.EnterSelectMode )
            .Press( 520, 200 )
            .Release( )
            .Command( CommandNames.DeleteSelected );

        Assert.Equal( original[0], Assert.Single( s.Scene.Shapes ) );
        LowerLimit( s );
        s.Command( CommandNames.Undo );

        Assert.Equal( original, s.Scene.Shapes );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void RedoingAnEarlierAdditionRestoresContentBeyondALoweredLimit( )
    {
        var s = TwoShapes( );
        var original = s.Scene.Shapes;
        s.Command( CommandNames.Undo );
        LowerLimit( s );
        s.Command( CommandNames.Redo );

        Assert.Equal( original, s.Scene.Shapes );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void ReplayAndDelayedRedoKeepHistoryBeyondALoweredLimit( )
    {
        var s = TwoShapes( );
        LowerLimit( s );

        var original = s.Session;

        s
            .Command( CommandNames.ReplayDrawing )
            .Advance( 2000 );

        Assert.Same( original, s.Session );
        AssertNoLimitRefusal( s );

        s
            .Key( "Escape" )
            .Command( CommandNames.UndoAll );

        Assert.Empty( s.Scene.Shapes );

        s
            .Command( CommandNames.RedoAllDelayed )
            .Advance( 600 )
            .Advance( 600 );

        Assert.Equal( original.Document.Active.Shapes, s.Scene.Shapes );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void CopyingAnOverfullPageIsRefusedButRestoringItIsAllowed( )
    {
        var s = TwoShapes( );
        var original = s.Scene;
        s.Command( CommandNames.NewScene );
        LowerLimit( s );
        var document = s.Session.Document;
        s.Command( CommandNames.DuplicateScene, original.Id );
        Assert.Same( document, s.Session.Document );
        Assert.Contains( "Shape limit of 1 per page reached", s.DisplayText( ), StringComparison.Ordinal );
        s.Advance( 7000 );
        s.Command( CommandNames.DeleteScene, original.Id );
        Assert.DoesNotContain( s.Session.Document.Scenes, scene => scene.Id == original.Id );
        s.Command( CommandNames.RestoreDeletedScene );

        Assert.Equal( original.Shapes, s.Session.Document.Scenes.Single( scene => scene.Id == original.Id ).Shapes );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void AnUnrelatedOverfullPageDoesNotBlockNewContentOnAnEmptyPage( )
    {
        var s = TwoShapes( );
        var original = s.Scene;
        LowerLimit( s );
        s.Command( CommandNames.NewScene );
        Draw( s, 300 );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( original, s.Session.Document.Scenes.Single( scene => scene.Id == original.Id ) );
        AssertNoLimitRefusal( s );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DeferredRedactionAdmittedBeforeThePageFillsAlwaysCommits( bool captureSucceeds )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );

        s
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur );

        s
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( s.Scene.Shapes );
        Draw( s, 500 );
        var original = Assert.Single( s.Scene.Shapes );
        if ( captureSucceeds )
        {
            s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );
        }
        else
        {
            s.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "Capture failed" ) );
        }

        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Contains( original, s.Scene.Shapes );
        Assert.Single( s.Scene.Shapes.OfType<RedactionShape>( ) );
        Assert.Equal( 2, s.UndoCount );
        AssertNoLimitRefusal( s );
    }

    [Fact]
    public void DrawingPastingAndInsertingAnImageCannotAddPastThePageLimit( )
    {
        var s = Scenario.Start( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        var shape = Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );

        Draw( s, 500 );
        AssertFull( s, shape );

        s.Effects.Clear( );
        s.Command( CommandNames.PasteShapes ).Command( CommandNames.InsertImageObject );
        AssertFull( s, shape );
        Assert.DoesNotContain( s.Effects, effect => effect is OperationRequest );
        Assert.Empty( s.Session.Document.Assets );
    }

    [Fact]
    public void ReloadChangesTheAdmissionLimitWithoutRemovingExistingShapes( )
    {
        var s = Scenario.Start( new AppConfig { Session = new( ) { MaxShapesPerPage = 1 } } );
        Draw( s, 300 );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Session = config.Session with { MaxShapesPerPage = 2 } } );
        Draw( s, 500 );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        s.App.ApplyConfiguration( config );
        Draw( s, 600 );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Contains( "Shape limit of 1 per page reached", s.DisplayText( ), StringComparison.Ordinal );
        s.Command( CommandNames.ClearCanvas );
        Draw( s, 300 );
        Assert.Single( s.Scene.Shapes );
    }

    private static void Draw( Scenario s, float x ) => s.Command( CommandNames.EnterRectangleMode ).Press( x, 200 ).Move( x + 40, 250 ).Release( );

    private static Scenario TwoShapes( )
    {
        var s = Scenario.StartCanvas( );
        Draw( s, 300 );
        Draw( s, 500 );

        return s;
    }

    private static void LowerLimit( Scenario s, int limit = 1 ) =>
        s.App.ApplyConfiguration( s.App.State.Config with { Session = s.App.State.Config.Session with { MaxShapesPerPage = limit } } );

    private static void AssertNoLimitRefusal( Scenario s ) =>
        Assert.DoesNotContain( "Shape limit", s.App.State.Notices.Text ?? "", StringComparison.Ordinal );

    private static void AssertFull( Scenario s, Shape original )
    {
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( 1, s.UndoCount );
        Assert.Contains( "Shape limit of 1 per page reached", s.DisplayText( ), StringComparison.Ordinal );
    }
}
