using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using Slider = SharpMarker.Interaction.Widgets.Slider;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class LifecycleInputTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public void SuspensionCancelsSliderAndNumberEntryWithoutPhantomHistory( bool number )
    {
        using var host = new EditingTestHost( );
        host.Rectangle( new( 80, 350 ), new( 220, 450 ) );
        host.Session.Execute( CommandNames.EnterSelectMode );
        host.Session.Execute( CommandNames.SelectAllObjects );
        host.Canvas.RequestFrame( );
        EditingTestHost.Pump( );
        var before = host.Session.Snapshot;
        var toolbar = host.Toolbar;
        var box = toolbar.Layout.Find( "width" )!;
        var slider = Assert.IsType<Slider>( box.Widget );
        var target = number ? slider.EntryIn( box.Bounds ).Center : slider.TrackIn( box.Bounds ).Center;
        var point = new Point( target.X + toolbar.Shift.X, target.Y + toolbar.Shift.Y );
        host.Window.MouseDown( point, Avalonia.Input.MouseButton.Left );
        if ( number )
        {
            host.Window.MouseUp( point, Avalonia.Input.MouseButton.Left );
            host.Window.KeyTextInput( "87" );
            Assert.True( host.Session.Controller.Router.AcceptsText );
        }
        else
        {
            host.Window.MouseMove( point + new Vector( 30, 0 ) );
            Assert.True( host.Session.Controller.HasGesture );
        }

        host.Canvas.Pause( );
        host.Window.MouseUp( point, Avalonia.Input.MouseButton.Left );
        host.Window.KeyTextInput( "99" );
        host.Key( Key.Return );
        Assert.False( host.Session.Controller.Router.AcceptsText );
        Assert.Null( host.Session.Controller.State.PreviewTools );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
        Assert.Equal( before.Tools, host.Session.Snapshot.Tools );
        host.Canvas.Resume( );
        host.Session.Execute( CommandNames.Undo );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public void ContactCancellationReleasesPointerAndHeldKeysAndRejectsOldImeClient( )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( "typed" );
        var query = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        host.Canvas.RaiseEvent( query );
        var client = query.Client;
        Assert.NotNull( client );
        host.Window.KeyPress( Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null );
        Assert.Equal( 4, host.Session.Controller.Router.TextInput!.Caret );
        client.SetPreeditText( "未確定" );

        host.Canvas.CancelInput( );

        client.SetPreeditText( "stale" );
        client.Selection = new( 0, 2 );
        Assert.Equal( "typed", host.Session.Controller.Router.TextInput!.Text );
        Assert.DoesNotContain( host.Session.Controller.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
        host.Window.KeyPress( Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null );
        Assert.Equal( 3, host.Session.Controller.Router.TextInput!.Caret );
        host.Key( Key.Return );
        host.Session.Execute( CommandNames.EnterRectangleMode );
        host.Window.MouseDown( new( 400, 350 ), Avalonia.Input.MouseButton.Left );
        host.Window.MouseMove( new( 500, 450 ) );
        Assert.NotNull( host.Session.Controller.Router.Captured );
        var before = host.Session.Snapshot;
        host.Canvas.Pause( );
        Assert.Null( host.Session.Controller.Router.Captured );
        host.Window.MouseUp( new( 500, 450 ), Avalonia.Input.MouseButton.Left );
        Assert.Same( before.Document, host.Session.Snapshot.Document );
        Assert.Same( before.Histories, host.Session.Snapshot.Histories );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PasteFromBeforeCancellationCannotReachTheDraftOrAReplacement( bool replace )
    {
        var clipboard = new PendingClipboard( );
        using var host = new EditingTestHost( clipboard: clipboard );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( "typed" );
        host.Key( Key.V, RawInputModifiers.Meta );
        Assert.Equal( 1, clipboard.Reads );
        host.Canvas.CancelInput( );
        Assert.False( host.Session.Controller.State.Operations.IsBusy( OperationSlot.TextPaste ) );
        if ( replace )
        {
            using var other = new PreviewSession( );
            host.Session.Restore( other.Snapshot );
        }

        clipboard.Read.SetResult( "stale paste" );
        await clipboard.Delivered.Task;
        EditingTestHost.Pump( );
        if ( replace )
        {
            Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );
        }
        else
        {
            Assert.Equal( "typed", host.Session.Controller.Router.TextInput!.Text );
        }
    }

    private sealed class PendingClipboard : IPreviewClipboard
    {
        internal TaskCompletionSource<string?> Read { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal TaskCompletionSource Delivered { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal int Reads { get; private set; }

        public async Task<string?> ReadAsync( CancellationToken stop = default )
        {
            Reads++;
            var text = await Read.Task;
            Avalonia.Threading.Dispatcher.UIThread.Post( ( ) => Delivered.SetResult( ), Avalonia.Threading.DispatcherPriority.Background );

            return text;
        }

        public Task WriteAsync( string text, CancellationToken stop = default ) => Task.CompletedTask;
    }
}
