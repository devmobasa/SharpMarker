using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Widgets;
using SkiaSharp;
using DomainPoint = SharpMarker.Domain.Point2;
using Modifiers = SharpMarker.Interaction.Input.Modifiers;
using MouseButton = Avalonia.Input.MouseButton;
using Slider = SharpMarker.Interaction.Widgets.Slider;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ToolbarPointerTests
{
    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void PointerClicksEditToolsColorsWidthAndHistoryWithoutDrawingOnTheToolbar( double scale )
    {
        var session = new PreviewSession( );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 960, Height = 640, Content = canvas };
        try
        {
            window.SetRenderScaling( scale );
            window.Show( );
            canvas.Resume( );
            Dispatcher.UIThread.RunJobs( );
            var toolbar = EditingTestHost.FindToolbar( session );
            var pen = toolbar.Layout.Find( "tool.pen" )!.Bounds.Center + toolbar.Shift;
            var padding = new Point( pen.X, pen.Y );
            window.MouseDown( padding, MouseButton.Left );
            window.MouseMove( padding + new Vector( 0, 100 ) );
            window.MouseUp( padding + new Vector( 0, 100 ), MouseButton.Left );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            Click( window, toolbar, "tool.pen" );
            Assert.Equal( Tool.Pen, session.Snapshot.Tools.CurrentTool );
            Click( window, toolbar, "tool.highlighter" );
            Assert.Equal( Tool.Highlighter, session.Snapshot.Tools.CurrentTool );
            Click( window, toolbar, "tool.arrow" );
            Assert.Equal( Tool.Arrow, session.Snapshot.Tools.CurrentTool );
            Click( window, toolbar, "tool.line" );
            Assert.Equal( Tool.Line, session.Snapshot.Tools.CurrentTool );
            Click( window, toolbar, "swatch:0" );
            var width = Assert.IsType<Slider>( toolbar.Layout.Find( "width" )!.Widget );
            var track = width.TrackIn( toolbar.Layout.Find( "width" )!.Bounds );
            var thick = new Point( track.Right, track.Center.Y );
            window.MouseDown( thick, MouseButton.Left );
            window.MouseUp( thick, MouseButton.Left );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            Assert.Equal( EditingTestHost.Swatch( session, 0 ), session.Snapshot.Tools.StyleFor( Tool.Line ).Stroke );
            Assert.Equal( session.Snapshot.Tools.MaxThickness, session.Snapshot.Tools.StyleFor( Tool.Line ).Width );
            window.MouseDown( new( 100, 350 ), MouseButton.Left );
            window.MouseMove( new( 200, 450 ) );
            window.MouseUp( new( 200, 450 ), MouseButton.Left );
            var shape = Assert.Single( session.Snapshot.Document.Active.Shapes );
            Assert.Equal( EditingTestHost.Swatch( session, 0 ), shape.Style.Stroke );
            Assert.Equal( session.Snapshot.Tools.MaxThickness, shape.Style.Width );
            Click( window, toolbar, "edit.undo" );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            Click( window, toolbar, "edit.redo" );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
            session.Execute( CommandNames.ClearCanvas );
            Dispatcher.UIThread.RunJobs( );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            Click( window, toolbar, "edit.undo" );
            Assert.Single( session.Snapshot.Document.Active.Shapes );
            canvas.RequestFrame( );
            Dispatcher.UIThread.RunJobs( );
            SaveEvidence( session, scale );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void WidthValueAcceptsKeyDeliveryAndWheelWithoutAddingInk( )
    {
        var session = new PreviewSession( );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 960, Height = 640, Content = canvas };
        try
        {
            KeyEventArgs? digit = null;
            window.AddHandler( InputElement.KeyDownEvent, ( _, args ) =>
            {
                if ( args.Key == Key.D8 )
                {
                    digit = args;
                }
            }, RoutingStrategies.Bubble, handledEventsToo: true );
            window.Show( );
            canvas.Resume( );
            Dispatcher.UIThread.RunJobs( );
            var toolbar = EditingTestHost.FindToolbar( session );
            var box = toolbar.Layout.Find( "width" )!;
            var slider = Assert.IsType<Slider>( box.Widget );
            var entry = slider.EntryIn( box.Bounds ).Center;
            var point = new Point( entry.X, entry.Y );
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            window.KeyPress( Key.D8, RawInputModifiers.None, PhysicalKey.Digit8, "8" );
            Assert.NotNull( digit );
            Assert.False( digit.Handled );
            window.KeyTextInput( "8" );
            window.KeyRelease( Key.D8, RawInputModifiers.None, PhysicalKey.Digit8, "8" );
            window.KeyPress( Key.Return, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.KeyRelease( Key.Return, RawInputModifiers.None, PhysicalKey.Enter, null );
            Assert.Equal( 8, session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
            window.MouseWheel( point, new( 0, 1 ) );
            Assert.Equal( 9, session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
            window.KeyPress( Key.D8, RawInputModifiers.None, PhysicalKey.Digit8, "8" );
            Assert.True( digit.Handled );
            window.KeyRelease( Key.D8, RawInputModifiers.None, PhysicalKey.Digit8, "8" );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
            Assert.False( session.Controller.HasGesture );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void GripMovesChromeWithPartialDamageAndFocusLossCancelsOnlyTheCurrentSliderEdit( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 1600, 900 ), 1 );
        var toolbar = EditingTestHost.FindToolbar( session );
        session.Render( );
        var before = toolbar.ScreenBounds;
        var grip = toolbar.Layout.Find( "grip" )!.Bounds.Center + toolbar.Shift;
        Pointer( session, grip, true );
        session.Handle( new SharpMarker.Interaction.Input.PointerMoved( session.Now, grip + new Vector2( 80, 120 ),
            SharpMarker.Interaction.Input.PointerButtons.Left, Modifiers.None ) );
        Pointer( session, grip + new Vector2( 80, 120 ), false );
        var frame = session.Render( );
        Assert.Equal( before.Left + 80, toolbar.ScreenBounds.Left, 1f );
        Assert.Equal( before.Top + 120, toolbar.ScreenBounds.Top, 1f );
        Assert.NotNull( frame.DeviceDamage );
        Assert.True( frame.DeviceDamage.Value.Height < session.Target!.Height );
        Assert.Empty( session.Snapshot.Document.Active.Shapes );
        var style = session.Snapshot.Tools.StyleFor( Tool.Pen );
        var slider = Assert.IsType<Slider>( toolbar.Layout.Find( "width" )!.Widget );
        var track = slider.TrackIn( toolbar.Layout.Find( "width" )!.Bounds );
        Pointer( session, new( track.Right, track.Center.Y ), true );
        Assert.NotNull( session.Controller.State.PreviewTools );
        session.CancelInput( );
        Pointer( session, new( track.Right, track.Center.Y ), false );
        Assert.Null( session.Controller.State.PreviewTools );
        Assert.Equal( style, session.Snapshot.Tools.StyleFor( Tool.Pen ) );
    }

    private static void Click( Window window, WidgetSurface toolbar, string id )
    {
        var box = toolbar.Layout.Find( id );
        Assert.NotNull( box );
        var point = box.Bounds.Center + toolbar.Shift;
        var position = new Point( point.X, point.Y );
        window.MouseDown( position, MouseButton.Left );
        window.MouseUp( position, MouseButton.Left );
        Dispatcher.UIThread.RunJobs( );
    }

    private static void Pointer( PreviewSession session, DomainPoint point, bool down ) =>
        session.Handle( new PointerButton( session.Now, point, SharpMarker.Interaction.Input.MouseButton.Left, down, Modifiers.None ) );

    private static void SaveEvidence( PreviewSession session, double scale )
    {
        var directory = Path.Combine( AppContext.BaseDirectory, EvidenceDirectory );
        Directory.CreateDirectory( directory );
        using var image = session.Target!.Encode( SKEncodedImageFormat.Png, PngQuality );
        File.WriteAllBytes( Path.Combine( directory, $"toolbar-{scale}.png" ), image.ToArray( ) );
    }

    private const string EvidenceDirectory = "toolbar-evidence";

    private const int PngQuality = 100;
}
