using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class LayoutKeyTests
{
    [AvaloniaFact]
    public void GermanControlOptionLReachesTheCanvasShortcutThroughTheLayout( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        host.Session.Execute( CommandNames.ZoomIn );
        var locked = host.Session.Controller.State.Viewport.Locked;

        RawKey( host.Window, Key.L, PhysicalKey.L, RawInputModifiers.Control | RawInputModifiers.Alt, "@", "l", RawInputModifiers.Alt );

        Assert.Equal( !locked, host.Session.Controller.State.Viewport.Locked );
    }

    [AvaloniaFact]
    public void GermanCommandOptionLReachesTheSameShortcutFromTheControls( )
    {
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            var draw = panel
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Single( item => item.Content as string == "Draw" );
            Assert.True( draw.Focus( ) );
            Assert.True( panel.IsDrawing );
            Bind( session, CommandIds.StyleIncreaseThickness, "Ctrl+Alt+L" );
            var width = session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

            var handled = RawKey( panel, Key.L, PhysicalKey.L, RawInputModifiers.Meta | RawInputModifiers.Alt, "@", "l", RawInputModifiers.Alt );

            Assert.True( handled );
            Assert.True( session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > width );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( Key.OemPeriod, PhysicalKey.Comma, ".", ".", RawInputModifiers.Shift, "." )]
    [InlineData( Key.D1, PhysicalKey.Digit1, "!", "!", RawInputModifiers.Shift, "Shift+1" )]
    [InlineData( Key.OemPlus, PhysicalKey.Equal, "+", null, null, "+" )]
    public void ShiftedPunctuationUsesTheLayoutWithUsNumberAndMissingMetadataFallbacks( Key key, PhysicalKey physical, string symbol,
        string? alternate, RawInputModifiers? consumed, string shortcut )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, shortcut );
        var width = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        RawKey( host.Window, key, physical, RawInputModifiers.Shift, symbol, alternate, consumed );

        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > width );
    }

    [AvaloniaTheory]
    [InlineData( "" )]
    [InlineData( "==" )]
    [InlineData( "\u001b" )]
    public void AnAlternateWithoutASinglePrintableCharacterDoesNotUseTheFallback( string alternate )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        var width = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        RawKey( host.Window, Key.OemPlus, PhysicalKey.Equal, RawInputModifiers.None, "=", alternate, RawInputModifiers.None );

        Assert.Equal( width, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
    }

    [AvaloniaFact]
    public void AReleaseWithoutAlternateTextEndsTheLayoutShortcutsHold( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.ToolHoldEraser, "Ctrl+Alt+L" );
        var modifiers = RawInputModifiers.Control | RawInputModifiers.Alt;

        RawKey( host.Window, Key.L, PhysicalKey.L, modifiers, "@", "l", RawInputModifiers.Alt );
        Assert.Equal( Tool.Eraser, host.Session.Snapshot.Tools.CurrentTool );

        host.Window.KeyRelease( Key.L, modifiers, PhysicalKey.L, "@" );
        Assert.Equal( Tool.Pen, host.Session.Snapshot.Tools.CurrentTool );
    }

    [AvaloniaTheory]
    [InlineData( Key.L, PhysicalKey.L, "@", "@", "l", "@" )]
    [InlineData( Key.L, PhysicalKey.L, null, "@", "l", "@" )]
    [InlineData( Key.E, PhysicalKey.E, "´", null, "e", "é" )]
    public void ConsumedOptionLetsTheNativeTextInputMethodCommit( Key key, PhysicalKey physical, string? symbol, string? keyText, string alternate,
        string committed )
    {
        using var host = new EditingTestHost( );
        OpenText( host );

        var handled = RawKey( host.Window, key, physical, RawInputModifiers.Alt, symbol, alternate, RawInputModifiers.Alt, keyText,
            KnownPlatformKeyInfoFormats.MacOS );
        Assert.False( handled );
        Assert.Empty( host.Session.Controller.Router.TextInput!.Text );

        host.Window.KeyTextInput( committed );
        host.Window.KeyRelease( key, RawInputModifiers.Alt, physical, symbol );
        host.Key( Key.Return );

        var text = Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( committed, text.Text );
    }

    [AvaloniaFact]
    public void UnconsumedOptionStaysWithTheRouterEvenWithPrintableText( )
    {
        using var host = new EditingTestHost( );
        OpenText( host );

        var handled = RawKey( host.Window, Key.L, PhysicalKey.L, RawInputModifiers.Alt, "l", "l", RawInputModifiers.None, "l",
            KnownPlatformKeyInfoFormats.MacOS );

        Assert.True( handled );
        Assert.Empty( host.Session.Controller.Router.TextInput!.Text );
    }

    private static void OpenText( EditingTestHost host )
    {
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
    }

    private static void Bind( PreviewSession session, string command, string shortcut )
    {
        var preferences = session.Preferences;
        var config = preferences.Authored;
        var bindings = config.Keybindings.SetItem( new( command ), [shortcut] );

        session.ApplyPreferences( preferences with { Authored = config with { Keybindings = bindings } } );
    }

    private static bool RawKey( Window window, Key key, PhysicalKey physical, RawInputModifiers modifiers, string? symbol, string? alternate,
        RawInputModifiers? consumed, string? keyText = null, string? platform = null, ulong? platformModifiers = null )
    {
        var keyboard = AvaloniaLocator.Current.GetRequiredService<IKeyboardDevice>( );
        var root = Assert.IsAssignableFrom<IInputRoot>( InputRoot.GetValue( window ) );
        var args = new RawKeyEventArgs( keyboard, 0, root, RawKeyEventType.KeyDown, key, modifiers, physical, symbol )
        {
            AlternateKeyText = alternate,
            ConsumedModifiers = consumed,
            KeyText = keyText,
            PlatformKeyInfo = platform is null ? null : new PlatformKeyInfo( platform ) { Modifiers = platformModifiers }
        };

        window.PlatformImpl!.Input!( args );

        return args.Handled;
    }

    private static readonly PropertyInfo InputRoot = typeof( TopLevel ).GetProperty( "InputRoot", BindingFlags.Instance | BindingFlags.NonPublic )!;
}
