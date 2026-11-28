using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>What an empty preset slot says about saving the current tool into it, from the key bindings being edited.</summary>
internal static class SlotHints
{
    /// <summary>The line an empty slot shows: the key that saves into it, or that none does and where to set one.</summary>
    internal static string Empty( AppConfig config, int index, PresetsText text )
    {
        var chords = SaveChords( config, index );
        if ( chords.IsDefaultOrEmpty )
        {
            return text.UnboundSlot( index + 1 );
        }

        var keys = text.AlternativeKeys( chords.Select( chord => MouseButtonNames.ToLabel( ChordText.Parse( chord ).Display ) ) );

        return text.SaveSlot( keys );
    }

    /// <summary>The chords of <c>save_preset_N</c> as the edited configuration holds them, else its defaults.</summary>
    private static ImmutableArray<string> SaveChords( AppConfig config, int index )
    {
        var name = PresetSlotCommands.Save( index + 1 );
        var command = CommandSpecifications.ByName[name];

        return config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.DefaultBindings;
    }
}
