using SharpMarker.Config;

namespace SharpMarker.Services.Shortcuts;

public static partial class HyprlandBindText
{
    public static string ToggleCommand( string launcher ) => ShellWord( launcher ) + " " + CommandLineNames.DaemonToggle;

    public static string ToggleBinding( string launcher ) => "bind = CTRL SHIFT, G, exec, " + ToggleCommand( launcher );

    /// <summary>A suggested global bind from the command's first chord, with Super so an application keeps its ordinary keys.</summary>
    public static string ForCommand( CommandSpecification command, IReadOnlyList<string> chords, bool lua, string launcher )
    {
        if ( command.RequiresValue )
        {
            throw new ArgumentException( "Compositor binds can't run commands that need a value", nameof( command ) );
        }

        var chord = SuggestedChord( chords );
        var modifiers = GlobalModifiers( chord.Modifiers );
        var key = HyprlandKey( chord.Key );
        var action = ShellWord( launcher ) + " " + CommandLineNames.DaemonAction + " " + ShellWord( command.Name );
        if ( lua )
        {
            var keys = string.Join( " + ", modifiers.Append( key ) );

            return $"hl.bind(\"{keys}\", hl.dsp.exec_cmd(\"{LuaString( action )}\"))";
        }

        if ( action.Any( char.IsControl ) )
        {
            throw new ArgumentException( "A hyprland.conf command must fit on one line", nameof( launcher ) );
        }

        return $"bind = {string.Join( ' ', modifiers )}, {key}, exec, {action}";
    }

    private static BindingChord SuggestedChord( IReadOnlyList<string> chords )
    {
        if ( chords.Count > 0 && KeybindingSyntax.TryParse( chords[0], out var parsed, out _ ) )
        {
            return parsed.Chord;
        }

        return new( LocalNames.SuggestedKey, BindingModifiers.Shift );
    }

    private static List<string> GlobalModifiers( BindingModifiers modifiers )
    {
        var names = new List<string> { "SUPER" };
        if ( modifiers.HasFlag( BindingModifiers.Ctrl ) )
        {
            names.Add( "CTRL" );
        }

        if ( modifiers.HasFlag( BindingModifiers.Alt ) )
        {
            names.Add( "ALT" );
        }

        if ( modifiers.HasFlag( BindingModifiers.Shift ) )
        {
            names.Add( "SHIFT" );
        }

        return names;
    }

    /// <summary>The canonical overlay key as an XKB keysym or evdev mouse key.</summary>
    private static string HyprlandKey( string key ) => key.ToLowerInvariant( ) switch
    {
        "arrowup" => "Up",
        "arrowdown" => "Down",
        "arrowleft" => "Left",
        "arrowright" => "Right",
        "enter" => "Return",
        "pageup" => "Prior",
        "pagedown" => "Next",
        "leftbracket" => "bracketleft",
        "rightbracket" => "bracketright",
        "equal" => "equal",
        "mouseback" => "mouse:275",
        "mouseforward" => "mouse:276",
        "mouseextra1" => "mouse:279",
        "mouseextra2" => "mouse:280",
        "mouseextra3" => "mouse:281",
        "mouseextra4" => "mouse:282",
        _ => key
    };

    private static string ShellWord( string launcher )
    {
        if ( launcher.Length > 0 && launcher.All( character => char.IsAsciiLetterOrDigit( character ) || character is '/' or '.' or '_' or '-' or '+' ) )
        {
            return launcher;
        }

        return "'" + launcher.Replace( "'", "'\\''", StringComparison.Ordinal ) + "'";
    }

    private static string LuaString( string value ) => value
        .Replace( "\\", "\\\\", StringComparison.Ordinal )
        .Replace( "\"", "\\\"", StringComparison.Ordinal )
        .Replace( "\r", "\\r", StringComparison.Ordinal )
        .Replace( "\n", "\\n", StringComparison.Ordinal );
}

file static class LocalNames
{
    internal const string SuggestedKey = "F";
}
