using System.Runtime.Versioning;
using Avalonia.Input;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof;

/// <summary>Maps the preview shortcuts to RegisterHotKey values and reads whether a chord is down.</summary>
internal static class WindowsKeys
{
    internal static PreviewShortcut TemporaryF6 => new( Key.F6, KeyModifiers.None );

    internal static uint VirtualKey( PreviewShortcut gesture ) =>
        gesture.Key == Key.F6 ? Codes.F6 : Codes.LetterA + ( uint ) (gesture.Key - Key.A);

    // WM_KEYDOWN bit 30 says the key was already down, including repeats delivered after focus returned.
    internal static bool IsF6Repeat( nint key, nint keyData ) => key == Codes.F6 && (keyData & Codes.PreviousKeyState) != 0;

    internal static uint Modifiers( PreviewShortcut gesture )
    {
        var result = Codes.NoRepeat;
        foreach ( var (modifier, native, _) in ModifierMap )
        {
            if ( gesture.Modifiers.HasFlag( modifier ) )
            {
                result |= native;
            }
        }

        return result;
    }

    /// <summary>The full chord counts as held only while the letter and every required modifier are down.</summary>
    internal static bool IsChordDown( PreviewShortcut gesture, Func<int, bool> isDown )
    {
        if ( !isDown( ( int ) VirtualKey( gesture ) ) )
        {
            return false;
        }

        foreach ( var (modifier, _, keys) in ModifierMap )
        {
            if ( gesture.Modifiers.HasFlag( modifier ) && !keys.Any( isDown ) )
            {
                return false;
            }
        }

        return true;
    }

    [SupportedOSPlatform( "windows" )]
    internal static bool IsDown( int key ) => (NativeMethods.GetAsyncKeyState( key ) & NativeMethods.KeyDownBit) != 0;

    private static readonly (KeyModifiers Modifier, uint Native, int[] Keys)[] ModifierMap =
    [
        (KeyModifiers.Control, Codes.ModControl, [Codes.Control]),
        (KeyModifiers.Shift, Codes.ModShift, [Codes.Shift]),
        (KeyModifiers.Alt, Codes.ModAlt, [Codes.Alt]),
        (KeyModifiers.Meta, Codes.ModWindows, [Codes.LeftWindows, Codes.RightWindows])
    ];

    /// <summary>RegisterHotKey modifier bits and virtual-key codes (winuser.h); plain values, usable on every OS.</summary>
    private static class Codes
    {
        internal const uint ModAlt = 0x0001;

        internal const uint ModControl = 0x0002;

        internal const uint ModShift = 0x0004;

        internal const uint ModWindows = 0x0008;

        internal const uint NoRepeat = 0x4000;

        internal const int Shift = 0x10;

        internal const int Control = 0x11;

        internal const int Alt = 0x12;

        internal const int LeftWindows = 0x5B;

        internal const int RightWindows = 0x5C;

        internal const uint LetterA = 0x41;

        internal const int F6 = 0x75;

        internal const int PreviousKeyState = 1 << 30;
    }
}
