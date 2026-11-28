using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class EraserEditingTests
{
    [AvaloniaFact]
    public void ObjectEraserRemovesOnlyTheTouchedShapeAndUndoRestoresIt( )
    {
        using var host = new EditingTestHost( );
        var first = host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        var second = host.Rectangle( new( 400, 350 ), new( 520, 450 ) );
        host.Click( "tool.eraser" );
        Assert.Equal( Tool.Eraser, host.Session.Snapshot.Tools.CurrentTool );
        Assert.Equal( EraserMode.Object, host.Session.Controller.Widgets.EraserMode );
        Assert.Null( host.Toolbar.Layout.Find( "width" ) );
        Assert.Null( host.Toolbar.Layout.Find( "swatch:0" ) );
        host.ClickAt( new( 80, 390 ) );
        Assert.Equal( second, Assert.Single( host.Session.Snapshot.Document.Active.Shapes ).Id );
        host.Key( Key.Z, RawInputModifiers.Meta );
        Assert.Contains( host.Session.Snapshot.Document.Active.Shapes, shape => shape.Id == first );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.Length );
        host.Key( Key.Z, RawInputModifiers.Meta | RawInputModifiers.Shift );
        Assert.Equal( second, Assert.Single( host.Session.Snapshot.Document.Active.Shapes ).Id );
    }

    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void StrokeEraserCutsOnlyFreehandInkAndItsHistorySurvivesSaveAndOpen( double scale )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var host = new EditingTestHost( scale );
        var rectangle = host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        var untouched = host.Rectangle( rectangle );
        host.Click( "tool.pen" );
        host.Window.MouseDown( new( 80, 600 ), Avalonia.Input.MouseButton.Left );
        host.Window.MouseMove( new( 250, 600 ) );
        host.Window.MouseMove( new( 400, 600 ) );
        host.Window.MouseMove( new( 540, 600 ) );
        host.Window.MouseUp( new( 540, 600 ), Avalonia.Input.MouseButton.Left );
        var stroke = Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<StrokeShape>( ) );
        var penWidth = stroke.Style.Width;
        host.Click( "tool.eraser" );
        host.Click( "eraser-pixel" );
        Assert.Equal( EraserMode.Pixel, host.Session.Controller.Widgets.EraserMode );
        Assert.Null( host.Toolbar.Layout.Find( "swatch:0" ) );
        host.Width( "30" );
        Assert.Equal( 30, host.Session.Snapshot.Tools.StyleFor( Tool.Eraser ).Width );
        Assert.Equal( penWidth, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
        host.Drag( new( 300, 560 ), new( 300, 640 ) );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.OfType<StrokeShape>( ).Count( ) );
        Assert.Equal( untouched, host.Rectangle( rectangle ) );
        host.Window.MouseMove( new( 900, 700 ) );
        EditingTestHost.Pump( );
        host.Session.Render( );
        Assert.Equal( ( byte ) 0, host.Session.Target!.GetPixel( ( int ) (300 * scale), ( int ) (600 * scale) ).Alpha );
        var path = directory.File( "erased.wayscriber" );
        SavedDrawings.Save( path, host.Session.Snapshot );
        host.Session.Restore( SavedDrawings.Load( path ) );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.OfType<StrokeShape>( ).Count( ) );
        host.Key( Key.Z, RawInputModifiers.Meta );
        var restored = Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<StrokeShape>( ) );
        Assert.Equal( stroke.Id, restored.Id );
        Assert.Equal( stroke.Points.Length, restored.Points.Length );
        host.Key( Key.Z, RawInputModifiers.Meta | RawInputModifiers.Shift );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.OfType<StrokeShape>( ).Count( ) );
    }
}
