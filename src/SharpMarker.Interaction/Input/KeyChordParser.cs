using SharpMarker.Config;

namespace SharpMarker.Interaction.Input;

public static class KeyChordParser
{
    public static bool TryParse( string input, out ParsedChord parsed, out string? error )
    {
        parsed = default;
        if ( !KeybindingSyntax.TryParse( input, out var binding, out error ) || !Enum.TryParse<KeyCode>( binding.Chord.Key, out var key ) )
        {
            return false;
        }

        parsed = new( new( key, ( Modifiers ) binding.Chord.Modifiers ), binding.Label, binding.Display );

        return true;
    }
}
