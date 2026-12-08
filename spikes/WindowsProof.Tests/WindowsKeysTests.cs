using Avalonia.Input;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsKeysTests
{
    [Fact]
    public void LettersMapToTheirVirtualKeys( )
    {
        Assert.Equal( 0x41u, WindowsKeys.VirtualKey( new PreviewShortcut( Key.A, KeyModifiers.Control ) ) );
        Assert.Equal( 0x44u, WindowsKeys.VirtualKey( new PreviewShortcut( Key.D, KeyModifiers.Control ) ) );
        Assert.Equal( 0x5Au, WindowsKeys.VirtualKey( new PreviewShortcut( Key.Z, KeyModifiers.Control ) ) );
    }

    [Fact]
    public void TemporaryF6IsAModifierFreeNonRepeatingWindowsHotkey( )
    {
        Assert.Equal( 0x75u, WindowsKeys.VirtualKey( WindowsKeys.TemporaryF6 ) );
        Assert.Equal( 0x4000u, WindowsKeys.Modifiers( WindowsKeys.TemporaryF6 ) );
        Assert.True( WindowsKeys.IsChordDown( WindowsKeys.TemporaryF6, Down( 0x75 ) ) );
        Assert.False( WindowsKeys.TemporaryF6.IsValid );
        Assert.True( WindowsKeys.IsF6Repeat( 0x75, 1 << 30 ) );
        Assert.False( WindowsKeys.IsF6Repeat( 0x75, 1 ) );
        Assert.False( WindowsKeys.IsF6Repeat( 0x44, 1 << 30 ) );
    }

    [Fact]
    public void ModifiersMapToRegisterHotKeyBitsWithoutRepeats( )
    {
        Assert.Equal( 0x4006u, WindowsKeys.Modifiers( PreviewShortcut.WindowsDefault ) );
        Assert.Equal( 0x400Bu, WindowsKeys.Modifiers( new PreviewShortcut( Key.D, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta ) ) );
    }

    [Fact]
    public void TheChordIsDownOnlyWhileTheLetterAndEveryRequiredModifierAreDown( )
    {
        var gesture = PreviewShortcut.WindowsDefault;

        Assert.True( WindowsKeys.IsChordDown( gesture, Down( 0x44, 0x11, 0x10 ) ) );
        Assert.False( WindowsKeys.IsChordDown( gesture, Down( 0x44, 0x11 ) ) );
        Assert.False( WindowsKeys.IsChordDown( gesture, Down( 0x11, 0x10 ) ) );
        Assert.False( WindowsKeys.IsChordDown( gesture, Down( ) ) );
    }

    [Fact]
    public void EitherWindowsKeySatisfiesTheMetaModifier( )
    {
        var gesture = new PreviewShortcut( Key.D, KeyModifiers.Control | KeyModifiers.Meta );

        Assert.True( WindowsKeys.IsChordDown( gesture, Down( 0x44, 0x11, 0x5B ) ) );
        Assert.True( WindowsKeys.IsChordDown( gesture, Down( 0x44, 0x11, 0x5C ) ) );
        Assert.False( WindowsKeys.IsChordDown( gesture, Down( 0x44, 0x11 ) ) );
    }

    private static Func<int, bool> Down( params int[] keys ) => key => keys.Contains( key );
}
