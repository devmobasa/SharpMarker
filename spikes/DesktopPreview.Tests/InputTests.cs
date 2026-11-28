using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class InputTests
{
    [Fact]
    public void ControlQHidesOnFirstPressWithoutChangingDrawings( )
    {
        HidesAfter( Key.Q, KeyModifiers.Control );
    }

    [Fact]
    public void EscapeHidesAtOnceAsOnLinux( )
    {
        HidesAfter( Key.Escape, KeyModifiers.None );
    }

    private static void HidesAfter( Key key, KeyModifiers modifiers )
    {
        using var session = new PreviewSession( );
        session.AddTestScene( );
        var scene = session.Controller.State.Scene;
        var hides = 0;
        session.HideRequested += ( ) => hides++;
        var keys = new PreviewKeys( );
        var args = new KeyEventArgs { Key = key, KeyModifiers = modifiers };

        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteControls( session, args, pressed: true, canStart: true ) );
        Assert.Equal( 1, hides );
        Assert.Same( scene, session.Controller.State.Scene );

        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteControls( session, args, pressed: true, canStart: false ) );
        Assert.Equal( PreviewKeyRoute.Consumed, keys.RouteControls( session, args, pressed: true, canStart: true ) );
        Assert.Equal( PreviewKeyRoute.Consumed, keys.RouteControls( session, args, pressed: false, canStart: false ) );
        Assert.Equal( PreviewKeyRoute.Ignored, keys.RouteControls( session, args, pressed: true, canStart: false ) );
        Assert.Equal( 1, hides );
    }

    [Theory]
    [InlineData( Key.Escape, null, KeyModifiers.None, KeyCode.Escape, Modifiers.None )]
    [InlineData( Key.Left, null, KeyModifiers.Shift, KeyCode.ArrowLeft, Modifiers.Shift )]
    [InlineData( Key.F12, null, KeyModifiers.Control, KeyCode.F12, Modifiers.Ctrl )]
    [InlineData( Key.Tab, null, KeyModifiers.Shift, KeyCode.Tab, Modifiers.Shift )]
    [InlineData( Key.Z, "Z", KeyModifiers.Meta | KeyModifiers.Shift, KeyCode.Z, Modifiers.Super | Modifiers.Shift )]
    [InlineData( Key.OemPlus, "+", KeyModifiers.Shift, KeyCode.Equal, Modifiers.Shift )]
    [InlineData( Key.OemMinus, "_", KeyModifiers.Shift, KeyCode.Minus, Modifiers.Shift )]
    [InlineData( Key.D1, "!", KeyModifiers.Shift, KeyCode.Digit1, Modifiers.Shift )]
    [InlineData( Key.OemSemicolon, ":", KeyModifiers.Shift, ( KeyCode ) ':', Modifiers.None )]
    [InlineData( Key.E, "´", KeyModifiers.Alt, ( KeyCode ) 0xb4, Modifiers.Alt )]
    [InlineData( Key.None, "x", KeyModifiers.None, KeyCode.None, Modifiers.None )]
    public void NativeKeysBecomeCanonicalChords( Key key, string? symbol, KeyModifiers modifiers, KeyCode expected, Modifiers expectedModifiers )
    {
        var args = new KeyEventArgs { Key = key, KeySymbol = symbol, KeyModifiers = modifiers };

        Assert.Equal( new( expected, expectedModifiers ), PreviewKeys.ResolveChord( args ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HeldCommandEditsOnceAndFreshPressEditsAgain( bool redo )
    {
        using var session = new PreviewSession( );
        session.AddTestScene( );
        session.AddTestScene( );
        if ( redo )
        {
            session.Execute( CommandNames.Undo );
            session.Execute( CommandNames.Undo );
        }

        var keys = new PreviewKeys( );
        var mods = redo ? KeyModifiers.Meta | KeyModifiers.Shift : KeyModifiers.Meta;
        var args = new KeyEventArgs { Key = Key.Z, KeySymbol = "z", KeyModifiers = mods };

        Assert.Equal( PreviewKeyRoute.Delivered, Route( true ) );
        Assert.Single( session.Controller.State.Scene.Shapes );
        Assert.Equal( PreviewKeyRoute.Delivered, Route( true ) );
        Assert.Single( session.Controller.State.Scene.Shapes );
        Assert.Equal( PreviewKeyRoute.Delivered, Route( false ) );
        Assert.Single( session.Controller.State.Scene.Shapes );
        Assert.Equal( PreviewKeyRoute.Delivered, Route( true ) );
        Assert.Equal( redo ? 2 : 0, session.Controller.State.Scene.Shapes.Length );

        PreviewKeyRoute Route( bool pressed ) => keys.RouteControls( session, args, pressed, canStart: true );
    }

    [Fact]
    public void RepeatableThicknessKeepsRepeatingThroughRouter( )
    {
        using var session = new PreviewSession( );
        var keys = new PreviewKeys( );
        var args = new KeyEventArgs { Key = Key.OemPlus, KeySymbol = "+", KeyModifiers = KeyModifiers.Shift };

        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteCanvas( session, args, pressed: true, canStart: true ) );
        var first = session.Controller.State.Session.Tools;

        Assert.Equal( PreviewKeyRoute.Delivered, keys.RouteCanvas( session, args, pressed: true, canStart: true ) );
        Assert.NotEqual( first, session.Controller.State.Session.Tools );
    }
}
