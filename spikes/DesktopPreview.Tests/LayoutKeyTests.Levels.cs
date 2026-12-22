using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class LayoutKeyTests
{
    [AvaloniaTheory]
    [InlineData( KnownPlatformKeyInfoFormats.MacOS, Key.D3, PhysicalKey.Digit3, "§", "Ctrl+Shift+3" )]
    [InlineData( KnownPlatformKeyInfoFormats.Win32, Key.D3, PhysicalKey.Digit3, "§", "Ctrl+Shift+3" )]
    [InlineData( KnownPlatformKeyInfoFormats.MacOS, Key.D1, PhysicalKey.Digit1, "1", "Ctrl+Shift+1" )]
    [InlineData( KnownPlatformKeyInfoFormats.Win32, Key.D1, PhysicalKey.Digit1, "1", "Ctrl+Shift+1" )]
    public void ConsumedShiftFollowsTheNumberRowBinding( string platform, Key key, PhysicalKey physical, string alternate, string shortcut )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, shortcut );
        var before = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        RawKey( host.Window, key, physical, RawInputModifiers.Control | RawInputModifiers.Shift, null, alternate, RawInputModifiers.Shift,
            platform: platform );

        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > before );
    }

    [Theory]
    [InlineData( Key.Add, PhysicalKey.NumPadAdd, "+", 0xffab )]
    [InlineData( Key.Subtract, PhysicalKey.NumPadSubtract, "-", 0xffad )]
    [InlineData( Key.Multiply, PhysicalKey.NumPadMultiply, "*", 0xffaa )]
    [InlineData( Key.Divide, PhysicalKey.NumPadDivide, "/", 0xffaf )]
    [InlineData( Key.Decimal, PhysicalKey.NumPadDecimal, ".", 0xffae )]
    [InlineData( Key.Separator, PhysicalKey.NumPadComma, ",", 0xffac )]
    [InlineData( Key.OemPlus, PhysicalKey.NumPadEqual, "=", 0xffbd )]
    [InlineData( Key.Return, PhysicalKey.NumPadEnter, "\r", 0xff8d )]
    public void KeypadOperatorsHaveTheWaylandShortcutIdentity( Key key, PhysicalKey physical, string alternate, int keysym )
    {
        var args = new KeyEventArgs { Key = key, PhysicalKey = physical, AlternateKeyText = alternate };
        var expected = KeyChord.ResolveKeysym( ( uint ) keysym, Modifiers.None );

        Assert.Equal( expected, PreviewKeys.ResolveChord( args ) );
    }

    [AvaloniaFact]
    public void KeypadPlusDoesNotTriggerIncreaseThickness( )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        var before = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        RawKey( host.Window, Key.Add, PhysicalKey.NumPadAdd, RawInputModifiers.None, "+", "+", RawInputModifiers.None );

        Assert.Equal( before, host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
    }

    [AvaloniaTheory]
    [InlineData( Key.Q, PhysicalKey.Q, "@", Win32AltGr )]
    [InlineData( Key.E, PhysicalKey.E, "€", Win32AltGr )]
    [InlineData( Key.E, PhysicalKey.E, "€", null )]
    public void WindowsAltGrLeavesThePairedTextForTextInput( Key key, PhysicalKey physical, string text, ulong? nativeModifiers )
    {
        using var host = new EditingTestHost( );
        OpenText( host );
        var altGr = RawInputModifiers.Control | RawInputModifiers.Alt;

        var handled = RawKey( host.Window, key, physical, altGr, text, text, altGr, text, KnownPlatformKeyInfoFormats.Win32,
            platformModifiers: nativeModifiers );

        Assert.False( handled );
        host.Window.KeyTextInput( text );
        host.Key( Key.Return );
        var shape = Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( text, shape.Text );
    }

    [AvaloniaTheory]
    [InlineData( Key.D8, PhysicalKey.Digit8, "[", "[", RawInputModifiers.Control | RawInputModifiers.Alt )]
    [InlineData( Key.D9, PhysicalKey.Digit9, "]", "]", RawInputModifiers.Control | RawInputModifiers.Alt )]
    [InlineData( Key.E, PhysicalKey.E, "e", "Ctrl+Alt+E", RawInputModifiers.None )]
    public void WindowsUsesOnlyUnconsumedModifiersForLayoutChords( Key key, PhysicalKey physical, string alternate, string shortcut,
        RawInputModifiers consumed )
    {
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        Bind( host.Session, CommandIds.StyleIncreaseThickness, shortcut );
        var before = host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;

        RawKey( host.Window, key, physical, RawInputModifiers.Control | RawInputModifiers.Alt, alternate, alternate, consumed,
            platform: KnownPlatformKeyInfoFormats.Win32 );

        Assert.True( host.Session.Snapshot.Tools.StyleFor( Tool.Pen ).Width > before );
    }

    [AvaloniaFact]
    public async Task WindowsLeftControlAltEInvokesSaveCanvasEvenWithPairedEuroText( )
    {
        using var files = new ExportTestDirectory( );
        using var host = new EditingTestHost( );
        Assert.True( host.Canvas.Focus( ) );
        var preferences = host.Session.Preferences;
        host.Session.ApplyPreferences( preferences with { Authored = preferences.Authored with { Capture = files.Config } } );
        var controlAlt = RawInputModifiers.Control | RawInputModifiers.Alt;

        Assert.True( RawKey( host.Window, Key.E, PhysicalKey.E, controlAlt, "E", "€", controlAlt, "€", KnownPlatformKeyInfoFormats.Win32,
            platformModifiers: Win32LeftControlAlt ) );
        await host.Session.CaptureWork;

        Assert.Single( Directory.GetFiles( files.Path, "*.png" ) );
    }

    [AvaloniaFact]
    public void WindowsLeftControlAltEStaysWithTheRouterWhileTyping( )
    {
        using var host = new EditingTestHost( );
        OpenText( host );
        var controlAlt = RawInputModifiers.Control | RawInputModifiers.Alt;

        Assert.True( RawKey( host.Window, Key.E, PhysicalKey.E, controlAlt, "E", "€", controlAlt, "€", KnownPlatformKeyInfoFormats.Win32,
            platformModifiers: Win32LeftControlAlt ) );
    }

    private const ulong Win32AltGr = 0x9;

    private const ulong Win32LeftControlAlt = 0xa;
}
