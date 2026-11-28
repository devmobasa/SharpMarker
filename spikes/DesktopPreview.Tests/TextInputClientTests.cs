using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class TextInputClientTests
{
    [AvaloniaFact]
    public void NativeClientExposesCaretAndSelectionAndKeepsPreeditOutOfTheDocument( )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        var client = RequestClient( host );
        Assert.True( client.SupportsPreedit );
        Assert.True( client.SupportsSurroundingText );
        host.Window.KeyTextInput( "a🙂b" );
        Assert.Equal( "a🙂b", client.SurroundingText );
        Assert.Equal( new TextSelection( 4, 4 ), client.Selection );
        Assert.True( client.CursorRectangle.Height > 0 );
        client.Selection = new( 2, 3 );
        Assert.Equal( new TextSelection( 1, 3 ), client.Selection );
        client.SetPreeditText( "é", 1 );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );
        Assert.Equal( "ab", host.Session.Controller.Router.TextInput!.Text );
        host.Window.KeyTextInput( "é" );
        Assert.Equal( "aéb", client.SurroundingText );
        host.Key( Key.Return );
        Assert.Equal( "aéb", Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) ).Text );
        Assert.Null( QueryClient( host ).Client );
        client.SetPreeditText( "stale" );
        Assert.Single( host.Session.Snapshot.Document.Active.Shapes );
    }

    [AvaloniaFact]
    public void BackwardSelectionRoundTripsWithoutMovingTheCaretOrCancellingPreedit( )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( "abcd" );
        var client = RequestClient( host );
        host.Key( Key.Left, RawInputModifiers.Shift );
        Assert.Equal( new TextSelection( 4, 3 ), client.Selection );
        client.Selection = client.Selection;
        client.Selection = new( 3, 4 );
        Assert.Equal( new TextSelection( 4, 3 ), client.Selection );
        host.Key( Key.Left, RawInputModifiers.Shift );
        Assert.Equal( new TextSelection( 4, 2 ), client.Selection );
        host.Window.KeyTextInput( "X" );
        Assert.Equal( "abX", client.SurroundingText );
        client.SetPreeditText( "に" );
        var resets = 0;
        client.ResetRequested += ( _, _ ) => resets++;
        client.Selection = client.Selection;
        Assert.Equal( 0, resets );
        Assert.Contains( host.Session.Controller.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
    }

    [AvaloniaFact]
    public void NativeReplacementDuringCompositionKeepsTheInputMethodAndReplacesTheRange( )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( "abcd" );
        var client = RequestClient( host );
        client.SetPreeditText( "に" );
        var resets = 0;
        client.ResetRequested += ( _, _ ) => resets++;

        // Avalonia's setMarkedText: select the replacement range, send Backspace, then show the new marked text.
        client.Selection = new( 1, 2 );
        host.Key( Key.Back );
        client.SetPreeditText( "か" );
        Assert.Equal( 0, resets );
        Assert.Equal( "acd", client.SurroundingText );
        Assert.Contains( host.Session.Controller.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );

        host.Window.KeyTextInput( "か" );
        Assert.Equal( "aかcd", client.SurroundingText );
    }

    [AvaloniaFact]
    public void ImeProcessedAndOptionCharacterKeysStayUnhandledForAppKit( )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        var delivered = new List<bool>( );
        host.Canvas.AddHandler( InputElement.KeyDownEvent, ( _, args ) => delivered.Add( args.Handled ), handledEventsToo: true );
        host.Window.KeyPress( Key.ImeProcessed, RawInputModifiers.None, PhysicalKey.E, "e" );
        host.Window.KeyRelease( Key.ImeProcessed, RawInputModifiers.None, PhysicalKey.E, "e" );
        host.Window.KeyPress( Key.E, RawInputModifiers.Alt, PhysicalKey.E, "´" );
        host.Window.KeyRelease( Key.E, RawInputModifiers.Alt, PhysicalKey.E, "´" );
        Assert.Equal( [false, false], delivered );
        host.Window.KeyTextInput( "é" );
        host.Key( Key.Return );
        Assert.Equal( "é", Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) ).Text );
    }

    private static TextInputMethodClient RequestClient( EditingTestHost host )
    {
        var query = QueryClient( host );
        Assert.NotNull( query.Client );

        return query.Client;
    }

    private static TextInputMethodClientRequestedEventArgs QueryClient( EditingTestHost host )
    {
        var query = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        host.Canvas.RaiseEvent( query );

        return query;
    }
}
