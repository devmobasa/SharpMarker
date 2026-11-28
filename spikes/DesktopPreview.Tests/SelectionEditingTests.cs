using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Domain;
using SharpMarker.Interaction.Widgets;
using MouseButton = Avalonia.Input.MouseButton;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SelectionEditingTests
{
    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void SelectionMovesResizesRecolorsAndDeletesOnlyTheChosenShape( double scale )
    {
        using var host = new EditingTestHost( scale );
        host.Click( "swatch:0" );
        var first = host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        host.Click( "swatch:4" );
        host.Width( "12" );
        var second = host.Rectangle( new( 400, 350 ), new( 520, 450 ) );
        var untouched = host.Rectangle( second );
        var defaults = host.Session.Snapshot.Tools;
        host.Click( "tool.select" );
        host.ClickAt( new( 80, 370 ) );
        Assert.Equal( [first], host.Session.Controller.State.Selection );
        var width = Assert.IsType<Slider>( host.Toolbar.Layout.Find( "width" )!.Widget );
        Assert.Equal( host.Rectangle( first ).Style.Width, width.Value );
        host.Drag( new( 80, 370 ), new( 130, 420 ) );
        Assert.Equal( new Point2( 130, 400 ), host.Rectangle( first ).Placement.Origin );
        var handle = Assert.Single( host.Session.Controller.Build( ), node => node.Key.Owner == "selection:se" ).Bounds.Center;
        host.Drag( new( handle.X, handle.Y ), new( handle.X + 40, handle.Y + 30 ) );
        Assert.Equal( new Size2( 180, 130 ), host.Rectangle( first ).Size );
        host.Click( "swatch:1" );
        host.Width( "11" );
        Assert.Equal( EditingTestHost.Swatch( host.Session, 1 ), host.Rectangle( first ).Style.Stroke );
        Assert.Equal( 11, host.Rectangle( first ).Style.Width );
        Assert.Equal( untouched, host.Rectangle( second ) );
        Assert.Equal( defaults.StyleFor( Tool.Rectangle ), host.Session.Snapshot.Tools.StyleFor( Tool.Rectangle ) );
        host.Key( Key.Back );
        Assert.Equal( second, Assert.Single( host.Session.Snapshot.Document.Active.Shapes ).Id );
        host.Key( Key.Z, RawInputModifiers.Meta );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.Length );
        Assert.Equal( 11, host.Rectangle( first ).Style.Width );
        host.Key( Key.Z, RawInputModifiers.Meta | RawInputModifiers.Shift );
        Assert.Equal( second, Assert.Single( host.Session.Snapshot.Document.Active.Shapes ).Id );
    }

    [AvaloniaFact]
    public void CommandAAndArrowKeysWorkAndMixedSelectionStylesApplyToEverySelectedShape( )
    {
        using var host = new EditingTestHost( );
        host.Click( "swatch:0" );
        var first = host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        host.Click( "swatch:4" );
        host.Width( "12" );
        var second = host.Rectangle( new( 400, 350 ), new( 520, 450 ) );
        host.Click( "tool.select" );
        host.Key( Key.A, RawInputModifiers.Meta );
        Assert.Equal( 2, host.Session.Controller.State.Selection.Length );
        host.Click( "swatch:1" );
        host.Width( "9" );
        Assert.All( host.Session.Snapshot.Document.Active.Shapes, shape =>
        {
            Assert.Equal( EditingTestHost.Swatch( host.Session, 1 ), shape.Style.Stroke );
            Assert.Equal( 9, shape.Style.Width );
        } );
        var origin = host.Rectangle( first ).Placement.Origin;
        host.Key( Key.Right );
        Assert.Equal( origin + new Vector2( 1, 0 ), host.Rectangle( first ).Placement.Origin );
        Assert.Equal( 2, host.Session.Controller.State.Selection.Length );
        host.Key( Key.Delete );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );
        host.Key( Key.Z, RawInputModifiers.Meta );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.Length );
        Assert.Contains( host.Session.Snapshot.Document.Active.Shapes, shape => shape.Id == second );
    }

    [AvaloniaFact]
    public void LosingFocusCancelsASelectionMoveWithoutCommittingOrConnectingTheNextDrawing( )
    {
        using var host = new EditingTestHost( );
        var first = host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        host.Click( "tool.select" );
        host.ClickAt( new( 80, 370 ) );
        var before = host.Session.Snapshot.Document;
        host.Window.MouseDown( new( 80, 370 ), MouseButton.Left );
        host.Window.MouseMove( new( 180, 470 ) );
        Assert.True( host.Session.Controller.HasGesture );
        host.Canvas.CancelInput( );
        host.Window.MouseUp( new( 180, 470 ), MouseButton.Left );
        Assert.False( host.Session.Controller.HasGesture );
        Assert.Same( before, host.Session.Snapshot.Document );
        Assert.Equal( new Point2( 80, 350 ), host.Rectangle( first ).Placement.Origin );
        host.Rectangle( new( 500, 500 ), new( 600, 600 ) );
        Assert.Equal( 2, host.Session.Snapshot.Document.Active.Shapes.Length );
    }
}
