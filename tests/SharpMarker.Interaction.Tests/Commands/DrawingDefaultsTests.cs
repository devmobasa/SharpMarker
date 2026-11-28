using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's remaining drawing defaults: the tools a new session starts with, and the behaviour that applies at once.</summary>
public sealed class DrawingDefaultsTests
{
    [Fact]
    public void ConfiguredDefaultsSeedANewSessionsTools( )
    {
        var config = new AppConfig
        {
            Drawing = new( )
            {
                HighlighterOpacity = 0.5f,
                PolygonSides = 8,
                RedactionStyle = DefaultRedactionStyle.Pixelate,
                EraserSize = 30,
                FillShapes = true,
                FontWeight = 700,
                FontItalic = true,
                TextBackground = true,
                TextHalo = false
            }
        };

        var tools = SessionDefaults.DefaultTools( config.Normalize( ) );

        Assert.Equal( 0.5f, tools.StyleFor( Tool.Highlighter ).Opacity );
        Assert.Equal( 8, tools.Polygon.Sides );
        Assert.Equal( RedactionMode.Pixelate, tools.Redaction.Mode );
        Assert.Equal( 30, tools.StyleFor( Tool.Eraser ).Width );
        Assert.Equal( tools.StyleFor( Tool.Rectangle ).Stroke, tools.StyleFor( Tool.Rectangle ).Fill );
        Assert.Equal( tools.StyleFor( Tool.ShapePen ).Stroke, tools.StyleFor( Tool.ShapePen ).Fill );
        Assert.Null( tools.StyleFor( Tool.Line ).Fill );
        Assert.Equal( 700, tools.Text.Weight );
        Assert.True( tools.Text.Italic );
        Assert.False( tools.Text.Halo );
        Assert.NotNull( tools.Text.Background );
    }

    [Fact]
    public void UnchangedDefaultsKeepTheToolsASessionStartedWithBefore( )
    {
        var tools = SessionDefaults.DefaultTools( new AppConfig( ).Normalize( ) );

        Assert.Equal( 0.35f, tools.StyleFor( Tool.Highlighter ).Opacity );
        Assert.Equal( 5, tools.Polygon.Sides );
        Assert.Equal( RedactionMode.Secure, tools.Redaction.Mode );
        Assert.Equal( 4 * tools.StyleFor( Tool.Pen ).Width, tools.StyleFor( Tool.Eraser ).Width );
        Assert.Null( tools.StyleFor( Tool.Rectangle ).Fill );
        Assert.NotNull( tools.StyleFor( Tool.Callout ).Fill );
        Assert.Equal( new TextStyle( "Sans", 20, Halo: true ), tools.Text );
    }

    [Fact]
    public void ThePixelEraserCanBeTheStartingMode( )
    {
        Assert.Equal( EraserMode.Object, Scenario.Start( ).App.State.EraserMode );
        Assert.Equal( EraserMode.Pixel, Scenario
            .Start( new AppConfig { Drawing = new( ) { EraserMode = DefaultEraserMode.Pixel } } )
            .App.State.EraserMode );
    }

    [Fact]
    public void ResetToolDefaultsAndANewSessionGiveTheConfiguredEraserBack( )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { EraserMode = DefaultEraserMode.Pixel } } )
            .Command( CommandNames.EraserModeObject )
            .Command( CommandNames.ClearSavedToolState );
        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );

        s.Command( CommandNames.EraserModeObject );
        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        var open = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open…" } ).Bounds.Center;

        s
            .Press( open.X, open.Y )
            .Release( );
        s.Complete( s
            .Effects.OfType<SessionFileRequest>( )
            .Last( ), new SessionFileResolved( s.App.CreateSession( "Next" ), true, true, "Created" ) { Created = true } );

        Assert.Equal( EraserMode.Pixel, s.App.State.EraserMode );
    }

    [Fact]
    public void TheHighlighterKeepsItsWidthBeyondTheThicknessRangeWhenItsOpacityIsSet( )
    {
        var drawing = new DrawingConfig { DefaultThickness = 30, MaxThickness = 50, HighlighterOpacity = 0.6f };

        var tools = SessionDefaults.DefaultTools( new AppConfig { Drawing = drawing }.Normalize( ) );

        Assert.Equal( 75, tools.StyleFor( Tool.Highlighter ).Width );
        Assert.Equal( 0.6f, tools.StyleFor( Tool.Highlighter ).Opacity );
    }

    [Theory]
    [InlineData( "whiteboard" )]
    [InlineData( "blackboard" )]
    public void ASessionStartingOnABoardKeepsTheConfiguredHighlighterOpacity( string start )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { HighlighterOpacity = 0.6f }, Boards = new( ) { Start = start } } );

        Assert.Equal( 0.6f, s.Session.Tools.StyleFor( Tool.Highlighter ).Opacity );
        Assert.Equal( 0.6f, s.App.CreateSession( "Next" ).Tools.StyleFor( Tool.Highlighter ).Opacity );

        s.Command( CommandNames.ReturnToTransparent );
        Assert.Equal( 0.6f, s.Session.Tools.StyleFor( Tool.Highlighter ).Opacity );
    }

    [Fact]
    public void TheUndoLimitCapsEachPagesHistory( )
    {
        var s = Scenario.Start( new AppConfig { Drawing = new( ) { UndoLimit = 10 } } );
        for ( var index = 0; index < 12; index++ )
        {
            s
                .Press( 100 + index * 20, 200 )
                .Move( 110 + index * 20, 260 )
                .Release( );
        }

        Assert.Equal( 12, s.Scene.Shapes.Length );
        Assert.Equal( 10, s.Session.Histories[s.Scene.Id].Undo.Length );
    }

    [Theory]
    [InlineData( 6, false )]
    [InlineData( 20, true )]
    public void TheClickToleranceDecidesHowNearAClickSelects( float tolerance, bool selected )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { HitTolerance = tolerance } } )
            .Command( CommandNames.EnterLineMode )
            .Press( 300, 300 )
            .Move( 500, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 400, 314 )
            .Release( );

        Assert.Equal( selected, !s.App.State.Selection.IsEmpty );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void TheShapePenNamesWhatItRecognizedOnlyWhenAsked( bool feedback )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { ShapeRecognitionFeedback = feedback } } )
            .Key( TestKeys.S )
            .Press( 460, 300 );

        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        s.Release( );

        Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( feedback, s.App.Build( ).Any( node => node.Key.Owner == "recognition-chip" ) );
    }
}
