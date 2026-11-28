using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class NativePressRejectionTests
{
    private const uint UnknownButtonCode = 0xffff;

    private const uint PrimaryStylusButtonCode = 0x14b;

    private const uint AllSeatCapabilities = 7;

    [Theory]
    [InlineData( "input-disabled", true, true )]
    [InlineData( "input-disabled", true, false )]
    [InlineData( "not-entered", true, true )]
    [InlineData( "not-entered", true, false )]
    [InlineData( "unknown-code", true, true )]
    [InlineData( "unknown-code", true, false )]
    [InlineData( "input-disabled", false, true )]
    [InlineData( "input-disabled", false, false )]
    public void MouseAdmissionRejectionInterruptsOnlyPressesBeforeTheLastTouchLift( string rejection, bool pressed, bool gestures )
    {
        var time = new ManualTimeProvider( );
        var app = ControllerWithStroke( time, gestures );
        var raw = new List<InputEvent>( );
        using var client = new TouchFrameClient( input =>
        {
            raw.Add( input );
            app.Handle( input );
        }, time );

        if ( rejection != "not-entered" )
        {
            client.Server.EnterPointer( 50, 80, "A" );
        }

        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Server.TouchDown( 2, 200, 120, "A" );
        client.Roundtrip( );
        time.Advance( TimeSpan.FromMilliseconds( 150 ) );
        client.Server.TouchUp( 1 );
        client.Roundtrip( );
        var history = app.State.Session.Histories[app.State.Scene.Id];
        Assert.Equal( gestures ? 1 : 2, app.State.Scene.Shapes.Length );
        if ( rejection == "input-disabled" )
        {
            client.Surface.UnmapForDialog( );
            Assert.False( client.Surface.AcceptsInput );
        }

        time.Advance( TimeSpan.FromMilliseconds( 10 ) );
        client.Server.Button( rejection == "unknown-code" ? UnknownButtonCode : EvdevButtons.Left, pressed );
        client.Server.TouchUp( 2 );
        client.Roundtrip( );
        if ( pressed || !gestures )
        {
            Assert.Same( history, app.State.Session.Histories[app.State.Scene.Id] );
            Assert.Equal( gestures ? 1 : 2, app.State.Scene.Shapes.Length );
        }
        else
        {
            // A queued release is not an intervening press: the otherwise eligible tap still undoes.
            Assert.Empty( app.State.Scene.Shapes );
        }

        Assert.False( app.HasGesture );
        Assert.False( app.Router.ButtonsHeld );
        if ( rejection == "input-disabled" && pressed )
        {
            client.Surface.RemapAfterDialog( );
            client.Roundtrip( );
            Assert.True( client.Surface.AcceptsInput );
            client.Server.LeftButton( false );
            client.Roundtrip( );

            // The early guard must not mark the button swallowed: its later ordinary release still reaches Host.
            Assert.Single( raw.OfType<PointerButton>( ), button => !button.Pressed );
        }
    }

    [Theory]
    [InlineData( "tip-disabled", true )]
    [InlineData( "tip-disabled", false )]
    [InlineData( "tip-not-near", true )]
    [InlineData( "tip-not-near", false )]
    [InlineData( "tip-no-position", true )]
    [InlineData( "tip-no-position", false )]
    [InlineData( "barrel-disabled", true )]
    [InlineData( "barrel-disabled", false )]
    [InlineData( "barrel-not-near", true )]
    [InlineData( "barrel-not-near", false )]
    [InlineData( "barrel-no-position", true )]
    [InlineData( "barrel-no-position", false )]
    [InlineData( "barrel-unknown-code", true )]
    [InlineData( "barrel-unknown-code", false )]
    public void RejectedTabletPressesAlsoInterruptPendingTaps( string rejection, bool gestures )
    {
        var time = new ManualTimeProvider( );
        var app = ControllerWithStroke( time, gestures );
        using var client = new TabletClient( fingerDrawing: FingerDrawingMode.Always, time: time );
        client.Input = input => app.Handle( input );
        client.Compositor.SeatCapabilities( AllSeatCapabilities );
        client.Roundtrip( );
        client.Roundtrip( );
        var tool = client.AddTree( );
        if ( !rejection.EndsWith( "not-near", StringComparison.Ordinal ) )
        {
            var frame = new FakeTabletFrame { Near = true };
            if ( !rejection.EndsWith( "no-position", StringComparison.Ordinal ) )
            {
                frame = frame with { Position = (50, 80) };
            }

            client.Frame( tool, frame );
        }
        else
        {
            // Keep position valid so this case proves the missing-proximity guard independently.
            client.Frame( tool, new( ) { Position = (50, 80) } );
        }

        client.Compositor.TouchDown( 1, 100, 120 );
        client.Compositor.TouchDown( 2, 200, 120 );
        client.Roundtrip( );
        time.Advance( TimeSpan.FromMilliseconds( 150 ) );
        client.Compositor.TouchUp( 1 );
        client.Roundtrip( );
        var history = app.State.Session.Histories[app.State.Scene.Id];
        Assert.Equal( gestures ? 1 : 2, app.State.Scene.Shapes.Length );
        if ( rejection.EndsWith( "disabled", StringComparison.Ordinal ) )
        {
            client.Surface.UnmapForDialog( );
            Assert.False( client.Surface.AcceptsInput );
        }

        time.Advance( TimeSpan.FromMilliseconds( 10 ) );
        var press = new FakeTabletFrame( );
        if ( rejection.StartsWith( "tip", StringComparison.Ordinal ) )
        {
            press = press with { Down = true };
        }
        else
        {
            var code = rejection == "barrel-unknown-code" ? UnknownButtonCode : PrimaryStylusButtonCode;
            press = press with { Button = (code, true) };
        }

        client.Events.Clear( );
        client.Frame( tool, press );
        client.Compositor.TouchUp( 2 );
        client.Roundtrip( );

        Assert.DoesNotContain( client.Events, input => input is PointerButton { Pressed: true } );
        Assert.Same( history, app.State.Session.Histories[app.State.Scene.Id] );
        Assert.Equal( gestures ? 1 : 2, app.State.Scene.Shapes.Length );
        Assert.False( app.HasGesture );
        Assert.False( app.Router.ButtonsHeld );
    }

    private static InteractionController ControllerWithStroke( ManualTimeProvider time, bool gestures )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false } };
        var app = new InteractionController( TouchTestConfig.WithOptions( config, new( gestures ) ), time, new TestTextLayout( ), new( 400, 240 ) );
        app.Execute( CommandNames.ToggleWhiteboard );
        app.Handle( new PointerButton( 0, new( 50, 80 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 0, new( 80, 100 ), PointerButtons.Left, Modifiers.None ) );
        app.Handle( new PointerButton( 0, new( 80, 100 ), MouseButton.Left, false, Modifiers.None ) );
        Assert.Single( app.State.Scene.Shapes );

        return app;
    }
}
