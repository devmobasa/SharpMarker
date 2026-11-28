using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class DrawingDefaultsConfigTests
{
    [Fact]
    public void OutOfRangeDefaultsClampAndUnknownChoicesFallBack( )
    {
        var drawing = new DrawingConfig
        {
            HighlighterOpacity = 2,
            PolygonSides = 40,
            RedactionStyle = ( DefaultRedactionStyle ) 99,
            EraserMode = ( DefaultEraserMode ) 99,
            EraserSize = 500,
            EraserShape = ( DefaultEraserShape ) 99,
            TextHaloColor = ( TextHaloColor ) 99,
            FontWeight = 50,
            UndoLimit = 5,
            HitTolerance = float.NaN
        }.Normalize( );

        Assert.Equal( DrawingDefaultLimits.MaximumHighlighterOpacity, drawing.HighlighterOpacity );
        Assert.Equal( DrawingDefaultLimits.MaximumPolygonSides, drawing.PolygonSides );
        Assert.Equal( DefaultRedactionStyle.Secure, drawing.RedactionStyle );
        Assert.Equal( DefaultEraserMode.Object, drawing.EraserMode );
        Assert.Equal( drawing.MaxThickness, drawing.EraserSize );
        Assert.Equal( DefaultEraserShape.Round, drawing.EraserShape );
        Assert.Equal( TextHaloColor.Ink, drawing.TextHaloColor );
        Assert.Equal( DrawingDefaultLimits.MinimumFontWeight, drawing.FontWeight );
        Assert.Equal( DrawingDefaultLimits.MinimumUndoLimit, drawing.UndoLimit );
        Assert.Equal( DrawingDefaultLimits.DefaultHitTolerance, drawing.HitTolerance );
    }

    [Fact]
    public void AnEraserSizeOfZeroKeepsFollowingThePen( )
    {
        Assert.Equal( 0, new DrawingConfig { EraserSize = 0 }.Normalize( ).EraserSize );
        Assert.Equal( 1, new DrawingConfig { EraserSize = -3 }.Normalize( ).EraserSize );
    }

    /// <summary>Step undo and Step redo take 1–500 steps, as Wayscriber's <c>custom_undo_steps</c> and <c>custom_redo_steps</c>.</summary>
    [Fact]
    public void StepCountsDefaultToFiveAndClampToWayscribersRange( )
    {
        var defaults = new DrawingConfig( ).Normalize( );
        var low = new DrawingConfig { CustomUndoSteps = 0, CustomRedoSteps = -4 }.Normalize( );
        var high = new DrawingConfig { CustomUndoSteps = 9999, CustomRedoSteps = 501 }.Normalize( );

        Assert.Equal( (5, 5), (defaults.CustomUndoSteps, defaults.CustomRedoSteps) );
        Assert.Equal( (1, 1), (low.CustomUndoSteps, low.CustomRedoSteps) );
        Assert.Equal( (500, 500), (high.CustomUndoSteps, high.CustomRedoSteps) );
    }

    [Fact]
    public void AuthoredStepCountsRoundTripThroughTheStore( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-step-counts-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """{"drawing":{"customUndoSteps":12,"customRedoSteps":9}}""" );

            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.True( store.Save( loaded.Config ).Success );

            var saved = JsonNode.Parse( File.ReadAllText( paths.Config ) )!["drawing"]!;
            Assert.Equal( 12, saved["customUndoSteps"]!.GetValue<int>( ) );
            Assert.Equal( 9, saved["customRedoSteps"]!.GetValue<int>( ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [Fact]
    public void AuthoredDrawingDefaultsRoundTripThroughTheStore( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-drawing-defaults-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """
                {"drawing":{"highlighterOpacity":0.5,"polygonSides":8,"redactionStyle":"Pixelate","eraserMode":"Pixel","eraserSize":30,
                 "eraserShape":"Rectangle","fillShapes":true,"fontWeight":700,"fontItalic":true,"textBackground":true,"textHalo":false,
                 "textHaloColor":"Background","shapeRecognitionFeedback":false,
                 "undoLimit":500,"hitTolerance":12}}
                """ );

            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.True( store.Save( loaded.Config ).Success );

            var saved = JsonNode.Parse( File.ReadAllText( paths.Config ) )!["drawing"]!;
            Assert.Equal( 0.5f, saved["highlighterOpacity"]!.GetValue<float>( ) );
            Assert.Equal( 8, saved["polygonSides"]!.GetValue<int>( ) );
            Assert.Equal( "Pixelate", saved["redactionStyle"]!.GetValue<string>( ) );
            Assert.Equal( "Pixel", saved["eraserMode"]!.GetValue<string>( ) );
            Assert.Equal( 30, saved["eraserSize"]!.GetValue<float>( ) );
            Assert.Equal( "Rectangle", saved["eraserShape"]!.GetValue<string>( ) );
            Assert.True( saved["fillShapes"]!.GetValue<bool>( ) );
            Assert.Equal( 700, saved["fontWeight"]!.GetValue<int>( ) );
            Assert.True( saved["fontItalic"]!.GetValue<bool>( ) );
            Assert.True( saved["textBackground"]!.GetValue<bool>( ) );
            Assert.False( saved["textHalo"]!.GetValue<bool>( ) );
            Assert.Equal( "Background", saved["textHaloColor"]!.GetValue<string>( ) );
            Assert.False( saved["shapeRecognitionFeedback"]!.GetValue<bool>( ) );
            Assert.Equal( 500, saved["undoLimit"]!.GetValue<int>( ) );
            Assert.Equal( 12, saved["hitTolerance"]!.GetValue<float>( ) );
            Assert.Equal( ConfigurationStore.Format( loaded.Config ), ConfigurationStore.Format( store.Load( ).Config ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
