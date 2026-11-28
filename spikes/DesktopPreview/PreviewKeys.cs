using System.Buffers;
using System.Text;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewKeys
{
    internal static KeyChord ResolveChord( KeyEventArgs args )
    {
        if ( IsWindowsLeftControlAltLetter( args ) )
        {
            return new( FallbackCharacter( args.Key ), TranslateModifiers( args.KeyModifiers ) );
        }

        var mods = ShortcutModifiers( args );
        if ( KeypadKeysym( args ) is { } keypad )
        {
            return KeyChord.ResolveKeysym( keypad, mods );
        }

        var named = NamedKey( args.Key );
        var alternate = args.AlternateKeyText;
        if ( alternate is null )
        {
            var unmodified = named == KeyCode.None ? FallbackCharacter( args.Key ) : named;

            return ResolveFallback( unmodified, args.KeySymbol, mods );
        }

        if ( named != KeyCode.None )
        {
            return new( named, mods );
        }

        if ( !IsShortcutCharacter( alternate, out var rune ) )
        {
            return new( KeyCode.None, mods );
        }

        var resolved = Keysym( rune );
        var shiftConsumed = args.ConsumedModifiers?.HasFlag( KeyModifiers.Shift ) == true;
        var number = ShortcutNumber( args.Key, rune, shiftConsumed );

        return KeyChord.ResolveKeysym( resolved, mods, shiftConsumed, number );
    }

    private static KeyChord ResolveFallback( KeyCode unmodified, string? symbol, Modifiers mods )
    {
        var resolved = ( uint ) unmodified;
        if ( IsPrintable( unmodified ) && !string.IsNullOrEmpty( symbol ) )
        {
            resolved = Keysym( Rune.GetRuneAt( symbol, 0 ) );
        }

        var consumed = IsPrintable( unmodified ) && resolved != ( uint ) unmodified;

        return KeyChord.ResolveKeysym( resolved, mods, consumed, ( uint ) unmodified );
    }

    private static bool IsShortcutCharacter( string value, out Rune rune ) =>
        Rune.DecodeFromUtf16( value.AsSpan( ), out rune, out var read ) == OperationStatus.Done && read == value.Length && !Rune.IsControl( rune );

    private static uint Keysym( Rune rune ) => ( uint ) rune.Value > Latin1Maximum ? ( uint ) rune.Value | UnicodeKeysym : ( uint ) rune.Value;

    // Avalonia has no level-zero symbol. For common number rows a consumed Shift that produces a digit selects that digit from a
    // non-digit base. When it produces punctuation instead, retain the logical digit (for example German Shift+3 types §).
    private static uint? ShortcutNumber( Key key, Rune rune, bool shiftConsumed )
    {
        if ( shiftConsumed && key is >= Key.D0 and <= Key.D9 && (Rune.IsPunctuation( rune ) || Rune.IsSymbol( rune )) )
        {
            return ( uint ) KeyCode.Digit0 + ( uint ) (key - Key.D0);
        }

        return null;
    }

    internal static bool IsWindowsKey( KeyEventArgs args ) => args.PlatformKeyInfo is { Format: KnownPlatformKeyInfoFormats.Win32 };

    // Win32 reports AltGr as Right Alt with a synthesized Left Ctrl. The native flags distinguish the explicit left-side chord.
    internal static bool IsWindowsLeftControlAltLetter( KeyEventArgs args ) =>
        args.Key is >= Key.A and <= Key.Z &&
        args.PlatformKeyInfo is { Format: KnownPlatformKeyInfoFormats.Win32, Modifiers: { } native } &&
        (native & WindowsControlAltSides) == WindowsLeftControlAlt;

    internal static KeyModifiers UnconsumedModifiers( KeyEventArgs args ) => args.KeyModifiers & ~(args.ConsumedModifiers ?? KeyModifiers.None);

    private static Modifiers ShortcutModifiers( KeyEventArgs args )
    {
        var modifiers = args.KeyModifiers;
        if ( IsWindowsKey( args ) )
        {
            // The keysym resolver consumes Shift after applying the shared Shift+digit and Shift+letter rules.
            modifiers = UnconsumedModifiers( args ) | (modifiers & KeyModifiers.Shift);
        }

        return TranslateModifiers( modifiers );
    }

    internal static Modifiers TranslateModifiers( KeyModifiers value )
    {
        var result = Modifiers.None;
        if ( value.HasFlag( KeyModifiers.Control ) )
        {
            result |= Modifiers.Ctrl;
        }

        if ( value.HasFlag( KeyModifiers.Shift ) )
        {
            result |= Modifiers.Shift;
        }

        if ( value.HasFlag( KeyModifiers.Alt ) )
        {
            result |= Modifiers.Alt;
        }

        if ( value.HasFlag( KeyModifiers.Meta ) )
        {
            result |= Modifiers.Super;
        }

        return result;
    }

    private static void Deliver( PreviewSession session, KeyEvent input, Modifiers modifiers )
    {
        // Ctrl+Q hides all ink at once, even while typing, and the hide keeps typed text; a held key hides once.
        if ( input is { Key: KeyCode.Q, Mods: Modifiers.Ctrl } )
        {
            if ( input is { Pressed: true, Repeat: false } )
            {
                session.RequestHide( );
            }

            return;
        }

        session.Handle( input.Mods == modifiers ? input : input with { Mods = modifiers } );
    }

    private static KeyEvent? CommandInput( PreviewSession session, KeyEvent input )
    {
        if ( input is { Key: KeyCode.Q, Mods: Modifiers.Ctrl } or { Key: KeyCode.Escape, Mods: Modifiers.None } )
        {
            return input;
        }

        if ( session.Controller.Router.AcceptsText )
        {
            var text = TextCommand( input );
            if ( text is not null )
            {
                return text;
            }
        }
        else if ( input is { Key: KeyCode.Backspace, Mods: Modifiers.None } )
        {
            return input with { Key = KeyCode.Delete };
        }

        if ( !IsForwardedCommandChord( input ) )
        {
            return null;
        }

        // The shared bindings use Ctrl; Command chords reach them as Ctrl, and the router still decides which surface receives them.
        return input with { Mods = (input.Mods & ~Modifiers.Super) | Modifiers.Ctrl };
    }

    /// <summary>A Command chord without Control, apart from those macOS keeps for the app and the system.</summary>
    private static bool IsForwardedCommandChord( KeyEvent input ) =>
        input.Mods.HasFlag( Modifiers.Super ) && !input.Mods.HasFlag( Modifiers.Ctrl ) && !SystemCommandKeys.Contains( input.Key );

    /// <summary>Quit, Hide, Minimize and Close the window, switching apps and windows, and Spotlight.</summary>
    private static readonly HashSet<KeyCode> SystemCommandKeys = [KeyCode.Q, KeyCode.H, KeyCode.M, KeyCode.W, KeyCode.Tab, KeyCode.Space, KeyCode.Grave];

    private static bool ShouldProduceText( KeyEvent input ) => input.Pressed &&
        input.Mods is Modifiers.None or Modifiers.Shift && IsPrintableSymbol( input.Symbol );

    internal static bool IsPrintableSymbol( string? symbol )
    {
        if ( string.IsNullOrEmpty( symbol ) || !Rune.TryGetRuneAt( symbol, 0, out var rune ) )
        {
            return false;
        }

        return !Rune.IsControl( rune );
    }

    private static bool IsPrintable( KeyCode key ) => key is >= KeyCode.Space and <= ( KeyCode ) Latin1Maximum;

    // Win32 console dwControlKeyState flags, as exposed by Avalonia's PlatformKeyInfo.
    private const ulong WindowsRightAlt = 0x1;

    private const ulong WindowsLeftAlt = 0x2;

    private const ulong WindowsRightControl = 0x4;

    private const ulong WindowsLeftControl = 0x8;

    private const ulong WindowsLeftControlAlt = WindowsLeftControl | WindowsLeftAlt;

    private const ulong WindowsControlAltSides = WindowsLeftControlAlt | WindowsRightControl | WindowsRightAlt;

    private const uint Latin1Maximum = 0xff;

    private const uint UnicodeKeysym = 0x01000000;
}
