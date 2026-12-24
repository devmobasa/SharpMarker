using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class ChromeThemePaintingTests
{
    [Theory]
    [InlineData( "picker" )]
    [InlineData( "loupe" )]
    [InlineData( "tool-preview" )]
    public void NewChromeUsesALightPlateAndDarkInkAndSurvivesThemeSwitches( string name )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var light = false;
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        using var fresh = new FrameComposer( text, lightChrome: ( ) => true );
        var (frame, size) = ThemeModel( name, text );
        using var pixels = new SKBitmap( ( int ) size.Width, ( int ) size.Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var expected = new SKBitmap( pixels.Info );
        composer.Render( pixels, frame, new( size ) );
        var dark = pixels.Bytes;

        light = true;
        composer.Render( pixels, frame, new( size ) );
        fresh.Render( expected, frame, new( size ) );

        Assert.NotEqual( dark, pixels.Bytes );
        Assert.Equal( expected.Bytes, pixels.Bytes );
        var plate = NewPlate( name, frame );
        var ground = pixels.GetPixel( ( int ) plate.Left + 3, ( int ) plate.Top + 10 );
        Assert.True( ground is { Red: > 180, Green: > 180, Blue: > 180 }, ground.ToString( ) );
        var ink = Darkest( pixels, NewInk( name, plate ) );
        Assert.True( ink is { Red: < 100, Green: < 100, Blue: < 100 }, ink.ToString( ) );

        light = false;
        composer.Render( pixels, frame, new( size ) );
        Assert.Equal( dark, pixels.Bytes );
    }

    [Theory]
    [InlineData( "regions" )]
    [InlineData( "tool-preview" )]
    [InlineData( "notice-buttons" )]
    [InlineData( "toolbar-popup" )]
    public void RepaintingNewLightChromeKeepsTheDarkAllocationCost( string name )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ChromePainter( text );
        var (frame, size) = ThemeModel( name, text );
        using var pixels = new SKBitmap( ( int ) size.Width, ( int ) size.Height );
        using var canvas = new SKCanvas( pixels );
        DisplayNode[] nodes = [.. frame.Where( node => node.Key.Layer > NodeLayer.Document && node.Payload is not LoupeVisual )];
        Assert.NotEmpty( nodes );
        var dark = WarmedPaintBytes( painter, canvas, nodes );
        painter.Light = true;
        var light = WarmedPaintBytes( painter, canvas, nodes );

        Assert.Equal( dark, light );
        if ( name is "regions" or "tool-preview" )
        {
            Assert.Equal( 0, light );
        }
    }

    private static long WarmedPaintBytes( ChromePainter painter, SKCanvas canvas, DisplayNode[] nodes )
    {
        for ( var index = 0; index < WarmupPaints; index++ )
        {
            PaintAll( painter, canvas, nodes );
        }

        return AllocationMeasurement.Minimum( ( ) =>
        {
            for ( var index = 0; index < MeasuredPaints; index++ )
            {
                PaintAll( painter, canvas, nodes );
            }
        } );
    }

    private static Rect2 NewPlate( string name, ImmutableArray<DisplayNode> frame ) => name switch
    {
        "picker" => frame.Single( node => node.Payload is ColorPickerVisual ).Bounds,
        "loupe" => frame.Single( node => node.Payload is LoupeVisual ).Bounds,
        _ => frame.Single( node => node.Payload is ToolPreviewVisual ).Bounds
    };

    private static Rect2 NewInk( string name, Rect2 plate ) => name switch
    {
        "picker" => new( plate.Left + 8, plate.Top + 8, plate.Right - 8, plate.Top + 30 ),
        "loupe" => new( plate.Left + 27, plate.Bottom - 26, plate.Right - 4, plate.Bottom - 4 ),
        _ => new( plate.Left + 6, plate.Top + 6, plate.Left + 18, plate.Bottom - 6 )
    };

    private static (ImmutableArray<DisplayNode> Frame, Size2 Size) ThemeModel( string name, SkiaTextLayoutEngine text )
    {
        if ( name == "loupe" )
        {
            var loupe = new DisplayNode( new( NodeLayer.Overlay, "region-picker:loupe", 0 ), new( 226, 164, 326, 288 ), NodeSpace.Screen,
                new LoupeVisual( new( 208.5f, 145.5f ) ) );

            return (ComposerTests.Frame( [ComposerTests.Box( 210, 125 )], loupe ), new( 400, 300 ));
        }

        if ( name == "regions" )
        {
            var region = new ScreenRegionVisual( new( 80, 80, 240, 190 ), "Drag a region · Escape to cancel", Size: "160 × 110 px",
                SizeBounds: new( 250, 195, 370, 219 ), Candidates: [new( 40, 40, 280, 240 )] );
            var node = new DisplayNode( new( NodeLayer.Overlay, TestNodeNames.RegionPicker, 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen, region );

            return (ComposerTests.Frame( [], node ), new( 400, 300 ));
        }

        if ( name == "tool-preview" )
        {
            var visual = new ToolPreviewVisual( CommandIds.ToolPen, new( 255, 64, 64 ), 6, false );
            var node = new DisplayNode( new( NodeLayer.Presentation, "tool-preview", 0 ), new( 40, 40, 74, 64 ), NodeSpace.Screen, visual );

            return (ComposerTests.Frame( [], node ), new( 120, 100 ));
        }

        if ( name == "palette-match" )
        {
            var config = new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } };
            var app = new InteractionController( config, new ManualTimeProvider( ), text, new( 800, 600 ), Session.Create( ) );
            app.Execute( CommandNames.OpenCommandPalette );
            app.Handle( new TextCommit( 0, "status", 0, 0 ) );

            return (app.Build( ), new( 800, 600 ));
        }

        if ( name == "warning" )
        {
            var panel = new DisplayNode( new( NodeLayer.Chrome, "warning", 0 ), new( 20, 20, 380, 80 ), NodeSpace.Screen,
                new WidgetVisual( WidgetKind.Panel, "" ) );
            var warning = new DisplayNode( new( NodeLayer.Chrome, "warning", 1 ), new( 24, 28, 376, 72 ), NodeSpace.Screen,
                new WidgetVisual( WidgetKind.Hint, "Colour is hard to see on this board" ) { Warning = true } );

            return (ComposerTests.Frame( [], panel ).Add( warning ), new( 400, 100 ));
        }

        if ( name == "result-buttons" )
        {
            var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( 800, 600 ), Session.Create( ) );
            var admission = app.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
            var message = new OperationMessage( "Saved drawing.png", SavedPath: "/private/drawing.png" );
            app.Handle( new Completed( 0, admission.Id, OperationCompletion.Of( message ) ) );
            Assert.True( app.NoticeToastShown );
            var frame = app.Build( );
            Assert.Equal( ["Copy path", "Open folder"], frame
                .Where( node => node.Key.Owner.StartsWith( "saved:", StringComparison.Ordinal ) )
                .Select( node => node.Payload )
                .OfType<WidgetVisual>( )
                .Where( visual => visual.Kind == WidgetKind.ActionButton )
                .Select( visual => visual.Label ) );

            return (frame, new( 800, 600 ));
        }

        if ( name == "notice-buttons" )
        {
            var app = new InteractionController( new AppConfig( ), new ManualTimeProvider( ), text, new( 800, 600 ), Session.Create( ) );
            app.ShowDecision( new( DecisionKind.Configuration, "config", new ConfigurationFileNotice( "config.json", SettingsError.Io, true ),
                DecisionResolution.Settings ) );
            Assert.False( app.NoticeToastShown );

            return (app.Build( ), new( 800, 600 ));
        }

        return GoldenTests.Model( name, text );
    }
}
