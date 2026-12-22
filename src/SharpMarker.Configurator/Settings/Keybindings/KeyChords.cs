using System.Globalization;
using Avalonia.Input;
using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Turns a key press into a chord in the configuration's keybinding syntax, for recording a binding.</summary>
internal static class KeyChords
{
    /// <summary>True for keys that only modify another key; recording waits past them.</summary>
    internal static bool IsModifier( Key key ) => key is Key.LeftCtrl
        or Key.RightCtrl
        or Key.LeftShift
        or Key.RightShift
        or Key.LeftAlt
        or Key.RightAlt
        or Key.LWin
        or Key.RWin
        or Key.CapsLock
        or Key.NumLock
        or Key.Scroll;

    /// <summary>
    /// Formats <paramref name="key"/> with <paramref name="modifiers"/> as the display form that
    /// <see cref="KeybindingSyntax.TryParse"/> gives it, or explains why the press cannot be bound.
    /// </summary>
    internal static bool TryFormat( Key key, KeyModifiers modifiers, out string chord, out BindingProblem? error )
    {
        chord = "";
        error = null;
        if ( modifiers.HasFlag( KeyModifiers.Meta ) )
        {
            error = new( BindingProblemKind.Super );

            return false;
        }

        if ( Token( key ) is not { } token )
        {
            error = new( BindingProblemKind.CannotBind, key.ToString( ) );

            return false;
        }

        if ( modifiers.HasFlag( KeyModifiers.Shift ) && ShiftTypesAnotherSymbol( key ) )
        {
            error = new( BindingProblemKind.ShiftedSymbol, token );

            return false;
        }

        if ( !TryParseChord( token, modifiers, out _, out var parsed, out error ) )
        {
            return false;
        }

        chord = parsed.Display;

        return true;
    }

    /// <summary>
    /// Formats a press by what it gives on the active layout, with the rule that the overlay uses, so the chord is one that the overlay
    /// matches. A key of another script, such as Cyrillic, is the Latin <paramref name="key"/> that the window system names for it. Without
    /// <paramref name="symbols"/> the chord follows <paramref name="key"/> alone.
    /// </summary>
    internal static bool TryFormat( Key key, KeyModifiers modifiers, PressedSymbols? symbols, out string chord, out BindingProblem? error )
    {
        var held = Held( modifiers );
        if ( symbols is not { } press || modifiers.HasFlag( KeyModifiers.Meta ) ||
             ShortcutChordRule.TypesOtherScript( press.Keysym, press.Unshifted, held ) )
        {
            return TryFormat( key, modifiers, out chord, out error );
        }

        chord = "";
        var pressed = ShortcutChordRule.Resolve( press.Keysym, held, shiftConsumed: true, press.Unshifted );
        if ( ShortcutChordRule.NameOf( pressed.Keysym ) is not { } token )
        {
            error = Refusal( key, press, held );

            return false;
        }

        if ( !TryParseChord( token, KeyModifiersOf( pressed.Modifiers ), out _, out var parsed, out error ) )
        {
            return false;
        }

        chord = parsed.Display;

        return true;
    }

    private static BindingProblem Refusal( Key key, PressedSymbols press, BindingModifiers held )
    {
        if ( held.HasFlag( BindingModifiers.Shift ) && press.Keysym != press.Unshifted && ShortcutChordRule.NameOf( press.Unshifted ) is { } plain )
        {
            return new( BindingProblemKind.ShiftedSymbol, plain );
        }

        return new( BindingProblemKind.CannotBind, Latin1Character( press.Keysym ) ?? key.ToString( ) );
    }

    /// <summary>The character of a keysym that is one, as those of Latin-1 are, or null.</summary>
    private static string? Latin1Character( uint keysym ) => keysym is > ' ' and <= '~' or > '\u00a0' and <= '\u00ff' ? (( char ) keysym).ToString( ) : null;

    private static BindingModifiers Held( KeyModifiers modifiers )
    {
        var held = modifiers.HasFlag( KeyModifiers.Control ) ? BindingModifiers.Ctrl : BindingModifiers.None;
        if ( modifiers.HasFlag( KeyModifiers.Shift ) )
        {
            held |= BindingModifiers.Shift;
        }

        return modifiers.HasFlag( KeyModifiers.Alt ) ? held | BindingModifiers.Alt : held;
    }

    private static KeyModifiers KeyModifiersOf( BindingModifiers modifiers )
    {
        var held = modifiers.HasFlag( BindingModifiers.Ctrl ) ? KeyModifiers.Control : KeyModifiers.None;
        if ( modifiers.HasFlag( BindingModifiers.Shift ) )
        {
            held |= KeyModifiers.Shift;
        }

        return modifiers.HasFlag( BindingModifiers.Alt ) ? held | KeyModifiers.Alt : held;
    }

    /// <summary>The side button a pointer press is, as the binding syntax names it, or null for a button that cannot be bound.</summary>
    internal static string? MouseToken( PointerUpdateKind kind ) => kind switch
    {
        PointerUpdateKind.XButton1Pressed => MouseButtonNames.Back,
        PointerUpdateKind.XButton2Pressed => MouseButtonNames.Forward,
        _ => null
    };

    /// <summary>Formats a side button pressed with <paramref name="modifiers"/> as <see cref="TryFormat"/> does a key.</summary>
    internal static bool TryFormatMouse( string token, KeyModifiers modifiers, out string chord, out BindingProblem? error )
    {
        chord = "";
        error = null;
        if ( modifiers.HasFlag( KeyModifiers.Meta ) )
        {
            error = new( BindingProblemKind.Super );

            return false;
        }

        if ( !TryParseChord( token, modifiers, out var text, out _, out error ) )
        {
            return false;
        }

        // The side buttons show as "Mouse Back", which the syntax does not read back, so the file keeps the canonical spelling.
        chord = text;

        return true;
    }

    private static bool TryParseChord( string token, KeyModifiers modifiers, out string text, out ParsedBinding parsed, out BindingProblem? error )
    {
        text = "";
        parsed = default;
        error = null;
        var parts = new List<string>( 4 );
        if ( modifiers.HasFlag( KeyModifiers.Control ) )
        {
            parts.Add( "Ctrl" );
        }

        if ( modifiers.HasFlag( KeyModifiers.Shift ) )
        {
            parts.Add( "Shift" );
        }

        if ( modifiers.HasFlag( KeyModifiers.Alt ) )
        {
            parts.Add( "Alt" );
        }

        parts.Add( token );
        text = string.Join( '+', parts );
        if ( !KeybindingSyntax.TryParseProblem( text, out parsed, out var problem ) )
        {
            error = problem;

            return false;
        }

        return true;
    }

    /// <summary>
    /// True for punctuation keys whose shifted level types another character. The overlay matches the character a press
    /// produces, with Shift consumed, so Ctrl+Shift+; arrives as Ctrl and a colon, which no binding can name. Only = and -
    /// keep their Shift chords: the overlay maps a shifted + or _ back to them.
    /// </summary>
    private static bool ShiftTypesAnotherSymbol( Key key ) => key is Key.OemComma
        or Key.OemPeriod
        or Key.OemQuestion
        or Key.OemSemicolon
        or Key.OemQuotes
        or Key.OemTilde
        or Key.OemOpenBrackets
        or Key.OemCloseBrackets
        or Key.OemPipe
        or Key.OemBackslash;

    private static string? Token( Key key ) => key switch
    {
        >= Key.A and <= Key.Z => key.ToString( ),
        >= Key.D0 and <= Key.D9 => (key - Key.D0).ToString( CultureInfo.InvariantCulture ),
        >= Key.F1 and <= Key.F24 => key.ToString( ),
        Key.Escape => "Escape",
        Key.Tab => "Tab",
        Key.Enter => "Enter",
        Key.Back => "Backspace",
        Key.Space => "Space",
        Key.Delete => "Delete",
        Key.Up => "Up",
        Key.Down => "Down",
        Key.Left => "Left",
        Key.Right => "Right",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        Key.Home => "Home",
        Key.End => "End",
        Key.Apps => "Menu",
        Key.OemPlus => "=",
        Key.OemMinus => "-",
        Key.OemComma => ",",
        Key.OemPeriod => ConfigTokens.StorageNames.CurrentDirectory,
        Key.OemQuestion => "/",
        Key.OemSemicolon => ";",
        Key.OemQuotes => "'",
        Key.OemTilde => "`",
        Key.OemOpenBrackets => "[",
        Key.OemCloseBrackets => "]",
        Key.OemPipe or Key.OemBackslash => "\\",
        _ => null
    };
}
