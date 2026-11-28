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
