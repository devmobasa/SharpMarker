using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Widgets;
using MouseButton = Avalonia.Input.MouseButton;
using Slider = SharpMarker.Interaction.Widgets.Slider;

namespace SharpMarker.Desktop.Tests;

internal sealed class EditingTestHost : IDisposable
{
    internal EditingTestHost( double scale = 1, IPreviewClipboard? clipboard = null, TimeProvider? time = null, PreviewSession? session = null )
    {
        Session = session ?? new( new PreviewSessionServices { Time = time } );
        Canvas = new( Session, clipboard ) { Focusable = true };
        Session.CursorRequested += Canvas.SetCursorShape;
        Window = new( ) { Width = CanvasWidth, Height = CanvasHeight, Content = Canvas };
        Window.SetRenderScaling( scale );
        Window.Show( );
        Canvas.Resume( );
        Pump( );
    }

    internal PreviewSession Session { get; }

    /// <summary>The chosen palette's colour behind the toolbar swatch at <paramref name="index"/>.</summary>
    internal static Rgba Swatch( PreviewSession session, int index )
    {
        var styles = session.Controller.State.StyleLibrary;

        return styles.Palettes[styles.ChosenPalette].Colors[index];
    }

    internal PreviewCanvas Canvas { get; }

    internal Window Window { get; }

    internal WidgetSurface Toolbar => FindToolbar( Session );

    internal void Click( string id )
    {
        var toolbar = Toolbar;
        var box = toolbar.Layout.Find( id );
        Assert.NotNull( box );
        var point = box.Bounds.Center + toolbar.Shift;
        ClickAt( new( point.X, point.Y ) );
    }

    internal void ClickAt( Point point )
    {
        Window.MouseDown( point, MouseButton.Left );
        Window.MouseUp( point, MouseButton.Left );
        Pump( );
    }

    internal void Drag( Point from, Point to )
    {
        Window.MouseDown( from, MouseButton.Left );
        Window.MouseMove( to );
        Window.MouseUp( to, MouseButton.Left );
        Pump( );
    }

    internal ShapeId Rectangle( Point from, Point to )
    {
        Session.Execute( CommandNames.EnterRectangleMode );
        Drag( from, to );

        return Session.Snapshot.Document.Active.Shapes[^1].Id;
    }

    internal RectangleShape Rectangle( ShapeId id ) =>
        Assert.IsType<RectangleShape>( Session.Snapshot.Document.Active.Shapes.Single( shape => shape.Id == id ) );

    internal void Width( string value ) => Entry( "width", value );

    internal void Entry( string id, string value )
    {
        var toolbar = Toolbar;
        var box = toolbar.Layout.Find( id );
        Assert.NotNull( box );
        var slider = Assert.IsType<Slider>( box.Widget );
        var entry = slider.EntryIn( box.Bounds ).Center + toolbar.Shift;
        ClickAt( new( entry.X, entry.Y ) );
        Window.KeyTextInput( value );
        Key( Avalonia.Input.Key.Return );
    }

    internal void Key( Key key, RawInputModifiers modifiers = RawInputModifiers.None )
    {
        Window.KeyPress( key, modifiers, PhysicalKey.None, null );
        Window.KeyRelease( key, modifiers, PhysicalKey.None, null );
        Pump( );
    }

    internal static void Pump( ) => Dispatcher.UIThread.RunJobs( );

    public void Dispose( )
    {
        Canvas.Pause( );
        Window.Close( );
        Canvas.Dispose( );
    }

    private const int CanvasWidth = 1200;

    private const int CanvasHeight = 800;

    /// <summary>The session's toolbar surface, after building and settling the controller's visuals.</summary>
    internal static WidgetSurface FindToolbar( PreviewSession session )
    {
        session.Controller.Build( );
        session.Controller.SettleVisualTransitions( );

        return Assert.IsAssignableFrom<WidgetSurface>( Assert.Single( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "toolbar" ) );
    }

}
