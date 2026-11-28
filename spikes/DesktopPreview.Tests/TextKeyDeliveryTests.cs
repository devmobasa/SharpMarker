using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class TextKeyDeliveryTests
{
    [AvaloniaTheory]
    [InlineData( Key.A, "ф" )]
    [InlineData( Key.A, "α" )]
    [InlineData( Key.S, "š" )]
    [InlineData( Key.A, "a" )]
    public void PrintableSymbolsAllowNativeCommittedTextDelivery( Key key, string symbol )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );

        KeyEventArgs? delivered = null;
        host.Window.AddHandler( InputElement.KeyDownEvent, ( _, args ) => delivered = args, RoutingStrategies.Bubble, handledEventsToo: true );

        host.Window.KeyPress( key, RawInputModifiers.None, PhysicalKey.None, symbol );
        Assert.NotNull( delivered );
        Assert.False( delivered.Handled );

        // Avalonia.Native sends this separate event only after an unhandled character KeyDown.
        host.Window.KeyTextInput( symbol );
        host.Window.KeyRelease( key, RawInputModifiers.None, PhysicalKey.None, symbol );
        host.Key( Key.Return );
        var text = Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( symbol, text.Text );
    }

    [AvaloniaTheory]
    [InlineData( Key.Back, "\b", "one " )]
    [InlineData( Key.Back, "\u007f", "one " )]
    [InlineData( Key.Delete, "\u007f", " two" )]
    public void OptionWordDeletionRoutesControlSymbolsToTheEditor( Key key, string symbol, string expected )
    {
        using var host = new EditingTestHost( );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( "one two" );
        if ( key == Key.Delete )
        {
            host.Key( Key.Home );
        }

        KeyEventArgs? delivered = null;
        host.Window.AddHandler( InputElement.KeyDownEvent, ( _, args ) => delivered = args, RoutingStrategies.Bubble, handledEventsToo: true );

        host.Window.KeyPress( key, RawInputModifiers.Alt, PhysicalKey.None, symbol );
        Assert.NotNull( delivered );
        Assert.True( delivered.Handled );
        host.Window.KeyRelease( key, RawInputModifiers.Alt, PhysicalKey.None, symbol );
        Assert.Equal( expected, host.Session.Controller.Router.TextInput!.Text );
        host.Key( Key.Return );
        var text = Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( expected, text.Text );
    }
}
