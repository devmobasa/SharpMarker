using System.Globalization;

namespace SharpMarker.Config;

public static class KeybindingSyntax
{
    public static bool TryParse( string input, out ParsedBinding parsed, out string? error )
    {
        var success = TryParseProblem( input, out parsed, out var problem );
        error = problem?.FormatDiagnostic( );

        return success;
    }

    public static bool TryParseProblem( string input, out ParsedBinding parsed, out BindingProblem? error )
    {
        parsed = default;
        error = null;
        if ( string.IsNullOrWhiteSpace( input ) )
        {
            error = new( BindingProblemKind.Empty );

            return false;
        }

        var trimmed = input.Trim( );
        var tokens = SplitTokens( trimmed );
        if ( tokens.Count == 0 )
        {
            error = new( BindingProblemKind.NoTokens );

            return false;
        }

        BindingModifiers modifiers = BindingModifiers.None;
        var explicitShift = false;
        var explicitCtrl = false;
        var explicitAlt = false;
        var hasKey = false;
        KeyTokenInfo keyInfo = default;
        foreach ( var rawToken in tokens )
        {
            var token = rawToken.Trim( );
            if ( token.Length == 0 )
            {
                continue;
            }

            if ( IsModifier( token, out var modifier ) )
            {
                modifiers |= modifier;
                if ( modifier == BindingModifiers.Shift )
                {
                    explicitShift = true;
                }
                else if ( modifier == BindingModifiers.Ctrl )
                {
                    explicitCtrl = true;
                }
                else if ( modifier == BindingModifiers.Alt )
                {
                    explicitAlt = true;
                }

                continue;
            }

            if ( hasKey )
            {
                error = new( BindingProblemKind.MultipleKeys, input );

                return false;
            }

            if ( MouseButtonNames.IsPrimary( token ) )
            {
                error = new( BindingProblemKind.PrimaryMouse );

                return false;
            }

            if ( !TryParseKeyToken( token, out keyInfo ) )
            {
                error = new( BindingProblemKind.UnsupportedKey, token );

                return false;
            }

            hasKey = true;
        }

        if ( !hasKey )
        {
            error = new( BindingProblemKind.NoKey, input );

            return false;
        }

        if ( keyInfo.ImpliedShift )
        {
            modifiers |= BindingModifiers.Shift;
        }

        var chord = new BindingChord( keyInfo.Key, modifiers );
        var display = BuildDisplayLabel( keyInfo.Display, explicitCtrl, explicitShift, explicitAlt );
        parsed = new ParsedBinding( chord, display );

        return true;
    }

    private static List<string> SplitTokens( string input )
    {
        var tokens = new List<string>( );
        var plusKey = false;
        var remaining = input;
        if ( remaining.EndsWith( "++", StringComparison.Ordinal ) )
        {
            plusKey = true;
            remaining = remaining[..^2];
        }
        else if ( remaining.EndsWith( "+", StringComparison.Ordinal ) )
        {
            plusKey = true;
            remaining = remaining[..^1];
        }

        if ( remaining.Length > 0 )
        {
            var parts = remaining.Split( '+', StringSplitOptions.RemoveEmptyEntries );
            foreach ( var part in parts )
            {
                tokens.Add( part );
            }
        }

        if ( plusKey )
        {
            tokens.Add( "+" );
        }

        return tokens;
    }

    /// <summary>The token names a modifier by any name a binding accepts: Ctrl or Control, Alt or Option, Shift.</summary>
    public static bool IsModifierName( string token ) => IsModifier( token, out _ );

    private static bool IsModifier( string token, out BindingModifiers modifier )
    {
        switch ( token
                    .Trim( )
                    .ToUpperInvariant( ) )
        {
            case TokenNames.CTRL:
            case TokenNames.CONTROL:
                modifier = BindingModifiers.Ctrl;

                return true;
            case TokenNames.SHIFT:
                modifier = BindingModifiers.Shift;

                return true;
            case TokenNames.ALT:
            case TokenNames.OPTION:
                modifier = BindingModifiers.Alt;

                return true;
            default:
                modifier = BindingModifiers.None;

                return false;
        }
    }

    private static string BuildDisplayLabel( string keyDisplay, bool ctrl, bool shift, bool alt )
    {
        var parts = new List<string>( 4 );
        if ( ctrl )
        {
            parts.Add( "Ctrl" );
        }

        if ( shift )
        {
            parts.Add( "Shift" );
        }

        if ( alt )
        {
            parts.Add( "Alt" );
        }

        parts.Add( keyDisplay );

        return string.Join( "+", parts );
    }

    private static bool TryParseKeyToken( string token, out KeyTokenInfo info )
    {
        info = default;
        if ( token.Length == 1 )
        {
            var ch = token[0];
            if ( char.IsLetter( ch ) )
            {
                var upper = char.ToUpperInvariant( ch );
                if ( LetterKeyCodes.TryGetValue( upper, out var keyCode ) )
                {
                    info = new KeyTokenInfo( keyCode, upper.ToString( ), ImpliedShift: false );

                    return true;
                }
            }

            if ( char.IsDigit( ch ) )
            {
                if ( DigitKeyCodes.TryGetValue( ch, out var keyCode ) )
                {
                    info = new KeyTokenInfo( keyCode, ch.ToString( ), ImpliedShift: false );

                    return true;
                }
            }
        }

        var normalized = token.Trim( );
        if ( normalized.Length == 0 )
        {
            return false;
        }

        if ( TryParseFunctionKey( normalized, out var functionKey ) )
        {
            info = functionKey;

            return true;
        }

        return NamedKeyTokens.TryGetValue( normalized, out info );
    }

    private static readonly Dictionary<string, KeyTokenInfo> NamedKeyTokens = new( StringComparer.OrdinalIgnoreCase )
    {
        [KeyNames.ESC] = new( PropertyNames.Escape, KeyNames.Escape, ImpliedShift: false ),
        [KeyNames.ESCAPE] = new( PropertyNames.Escape, KeyNames.Escape, ImpliedShift: false ),
        [KeyNames.TAB] = new( PropertyNames.Tab, KeyNames.Tab, ImpliedShift: false ),
        [KeyNames.ENTER] = new( PropertyNames.Enter, KeyNames.Enter, ImpliedShift: false ),
        [KeyNames.RETURN] = new( PropertyNames.Enter, KeyNames.Enter, ImpliedShift: false ),
        [KeyNames.BACKSPACE] = new( PropertyNames.Backspace, KeyNames.Backspace, ImpliedShift: false ),
        [KeyNames.SPACE] = new( PropertyNames.Space, KeyNames.Space, ImpliedShift: false ),
        [KeyNames.DELETE] = new( PropertyNames.Delete, KeyNames.Delete, ImpliedShift: false ),
        [KeyNames.DEL] = new( PropertyNames.Delete, KeyNames.Delete, ImpliedShift: false ),
        [KeyNames.ARROWUP] = new( PropertyNames.ArrowUp, KeyNames.ArrowUp, ImpliedShift: false ),
        [KeyNames.UP] = new( PropertyNames.ArrowUp, KeyNames.ArrowUp, ImpliedShift: false ),
        [KeyNames.ARROWDOWN] = new( PropertyNames.ArrowDown, KeyNames.ArrowDown, ImpliedShift: false ),
        [KeyNames.DOWN] = new( PropertyNames.ArrowDown, KeyNames.ArrowDown, ImpliedShift: false ),
        [KeyNames.ARROWLEFT] = new( PropertyNames.ArrowLeft, KeyNames.ArrowLeft, ImpliedShift: false ),
        [KeyNames.LEFT] = new( PropertyNames.ArrowLeft, KeyNames.ArrowLeft, ImpliedShift: false ),
        [KeyNames.ARROWRIGHT] = new( PropertyNames.ArrowRight, KeyNames.ArrowRight, ImpliedShift: false ),
        [KeyNames.RIGHT] = new( PropertyNames.ArrowRight, KeyNames.ArrowRight, ImpliedShift: false ),
        [KeyNames.PAGEUP] = new( PropertyNames.PageUp, KeyNames.PageUp, ImpliedShift: false ),
        [KeyNames.PAGEDOWN] = new( PropertyNames.PageDown, KeyNames.PageDown, ImpliedShift: false ),
        [KeyNames.HOME] = new( PropertyNames.Home, KeyNames.Home, ImpliedShift: false ),
        [KeyNames.END] = new( PropertyNames.End, KeyNames.End, ImpliedShift: false ),
        [KeyNames.MENU] = new( PropertyNames.Menu, KeyNames.Menu, ImpliedShift: false ),
        [KeyNames.Plus] = new( PropertyNames.Equal, KeyNames.Plus, ImpliedShift: true ),
        [KeyNames.PLUS] = new( PropertyNames.Equal, KeyNames.Plus, ImpliedShift: true ),
        [KeyNames.EqualsSign] = new( PropertyNames.Equal, KeyNames.EqualsSign, ImpliedShift: false ),
        [KeyNames.EQUAL] = new( PropertyNames.Equal, KeyNames.EqualsSign, ImpliedShift: false ),
        [KeyNames.Hyphen] = new( PropertyNames.Minus, KeyNames.Hyphen, ImpliedShift: false ),
        [KeyNames.MINUS] = new( PropertyNames.Minus, KeyNames.Hyphen, ImpliedShift: false ),
        [KeyNames.Underscore] = new( PropertyNames.Minus, KeyNames.Underscore, ImpliedShift: true ),
        [KeyNames.UNDERSCORE] = new( PropertyNames.Minus, KeyNames.Underscore, ImpliedShift: true ),
        [KeyNames.Comma] = new( PropertyNames.Comma, KeyNames.Comma, ImpliedShift: false ),
        [KeyNames.COMMA] = new( PropertyNames.Comma, KeyNames.Comma, ImpliedShift: false ),
        [StorageNames.CurrentDirectory] = new( PropertyNames.Period, StorageNames.CurrentDirectory, ImpliedShift: false ),
        [KeyNames.PERIOD] = new( PropertyNames.Period, StorageNames.CurrentDirectory, ImpliedShift: false ),
        [KeyNames.Slash] = new( PropertyNames.Slash, KeyNames.Slash, ImpliedShift: false ),
        [KeyNames.SLASH] = new( PropertyNames.Slash, KeyNames.Slash, ImpliedShift: false ),
        [KeyNames.Semicolon] = new( PropertyNames.Semicolon, KeyNames.Semicolon, ImpliedShift: false ),
        [KeyNames.SEMICOLON] = new( PropertyNames.Semicolon, KeyNames.Semicolon, ImpliedShift: false ),
        [KeyNames.Apostrophe] = new( PropertyNames.Apostrophe, KeyNames.Apostrophe, ImpliedShift: false ),
        [KeyNames.APOSTROPHE] = new( PropertyNames.Apostrophe, KeyNames.Apostrophe, ImpliedShift: false ),
        [KeyNames.Backtick] = new( PropertyNames.Grave, KeyNames.Backtick, ImpliedShift: false ),
        [KeyNames.GRAVE] = new( PropertyNames.Grave, KeyNames.Backtick, ImpliedShift: false ),
        [KeyNames.OpenBracket] = new( PropertyNames.LeftBracket, KeyNames.OpenBracket, ImpliedShift: false ),
        [KeyNames.LEFTBRACKET] = new( PropertyNames.LeftBracket, KeyNames.OpenBracket, ImpliedShift: false ),
        [KeyNames.CloseBracket] = new( PropertyNames.RightBracket, KeyNames.CloseBracket, ImpliedShift: false ),
        [KeyNames.RIGHTBRACKET] = new( PropertyNames.RightBracket, KeyNames.CloseBracket, ImpliedShift: false ),
        [KeyNames.Backslash] = new( PropertyNames.Backslash, KeyNames.Backslash, ImpliedShift: false ),
        [KeyNames.BACKSLASH] = new( PropertyNames.Backslash, KeyNames.Backslash, ImpliedShift: false ),
        [MouseButtonNames.Back] = new( MouseButtonNames.Back, MouseButtonNames.Back, ImpliedShift: false ),
        [MouseButtonNames.Forward] = new( MouseButtonNames.Forward, MouseButtonNames.Forward, ImpliedShift: false ),
        [MouseButtonNames.Extra1] = new( MouseButtonNames.Extra1, MouseButtonNames.Extra1, ImpliedShift: false ),
        [MouseButtonNames.Extra2] = new( MouseButtonNames.Extra2, MouseButtonNames.Extra2, ImpliedShift: false ),
        [MouseButtonNames.Extra3] = new( MouseButtonNames.Extra3, MouseButtonNames.Extra3, ImpliedShift: false ),
        [MouseButtonNames.Extra4] = new( MouseButtonNames.Extra4, MouseButtonNames.Extra4, ImpliedShift: false ),
        [MouseButtonNames.StylusPrimary] = new( MouseButtonNames.StylusPrimary, MouseButtonNames.StylusPrimary, ImpliedShift: false ),
        [MouseButtonNames.StylusSecondary] = new( MouseButtonNames.StylusSecondary, MouseButtonNames.StylusSecondary, ImpliedShift: false ),
    };

    private static bool TryParseFunctionKey( string token, out KeyTokenInfo info )
    {
        info = default;
        if ( !token.StartsWith( "F", StringComparison.OrdinalIgnoreCase ) || token.Length < 2 || token.Length > 3 )
        {
            return false;
        }

        if ( !int.TryParse( token[1..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var number ) )
        {
            return false;
        }

        if ( !FunctionKeyCodes.TryGetValue( number, out var keyCode ) )
        {
            return false;
        }

        info = new KeyTokenInfo( keyCode, "F" + number.ToString( CultureInfo.InvariantCulture ), ImpliedShift: false );

        return true;
    }

    private static readonly Dictionary<char, string> LetterKeyCodes = new( )
    {
        ['A'] = KeyNames.A,
        ['B'] = KeyNames.B,
        ['C'] = KeyNames.C,
        ['D'] = KeyNames.D,
        ['E'] = KeyNames.E,
        ['F'] = KeyNames.F,
        ['G'] = KeyNames.G,
        ['H'] = KeyNames.H,
        ['I'] = KeyNames.I,
        ['J'] = KeyNames.J,
        ['K'] = KeyNames.K,
        ['L'] = KeyNames.L,
        ['M'] = KeyNames.M,
        ['N'] = KeyNames.N,
        ['O'] = KeyNames.O,
        ['P'] = KeyNames.P,
        ['Q'] = KeyNames.Q,
        ['R'] = KeyNames.R,
        ['S'] = KeyNames.S,
        ['T'] = KeyNames.T,
        ['U'] = KeyNames.U,
        ['V'] = KeyNames.V,
        ['W'] = KeyNames.W,
        ['X'] = KeyNames.X,
        ['Y'] = KeyNames.Y,
        ['Z'] = KeyNames.Z,
    };

    private static readonly Dictionary<char, string> DigitKeyCodes = new( )
    {
        ['0'] = KeyNames.Digit0,
        ['1'] = KeyNames.Digit1,
        ['2'] = KeyNames.Digit2,
        ['3'] = KeyNames.Digit3,
        ['4'] = KeyNames.Digit4,
        ['5'] = KeyNames.Digit5,
        ['6'] = KeyNames.Digit6,
        ['7'] = KeyNames.Digit7,
        ['8'] = KeyNames.Digit8,
        ['9'] = KeyNames.Digit9,
    };

    private static readonly Dictionary<int, string> FunctionKeyCodes = Enumerable
        .Range( 1, 24 )
        .ToDictionary( number => number, number => "F" + number.ToString( CultureInfo.InvariantCulture ) );

    private readonly record struct KeyTokenInfo( string Key, string Display, bool ImpliedShift );
}
