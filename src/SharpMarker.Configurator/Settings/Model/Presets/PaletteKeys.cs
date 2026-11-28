using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>The keys that choose a palette's first eight colours in the overlay, from the key bindings being edited.</summary>
internal static class PaletteKeys
{
    /// <summary>The keys of the colour command for <paramref name="slot"/> as the edited configuration binds them, else its defaults; empty for none.</summary>
    internal static string Keys( AppConfig config, int slot, PresetsText text )
    {
        var name = QuickColorKeys.Commands[slot];
        var command = CommandSpecifications.ByName[name];
        var chords = config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.DefaultBindings;
        if ( chords.IsDefaultOrEmpty )
        {
            return "";
        }

        return text.AlternativeKeys( chords.Select( chord => MouseButtonNames.ToLabel( ChordText.Parse( chord ).Display ) ) );
    }
}
