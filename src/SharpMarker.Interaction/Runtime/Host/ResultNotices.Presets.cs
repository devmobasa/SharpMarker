using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>What the numbered preset slots say when one changes, and the way back from a slot that was cleared or replaced.</summary>
internal sealed partial class ResultNotices
{
    /// <summary>
    /// Puts <paramref name="slot"/> in place of the one at <paramref name="index"/> and saves the slots. When that clears or replaces a kept
    /// tool, <paramref name="message"/> offers Undo, whether or not preset notices are on: they turn off success messages, not the way back.
    /// </summary>
    internal Outcome ChangePreset( int index, PresetSlot? slot, string message )
    {
        var old = owner.State.StyleLibrary.PresetSlots[index];
        owner.State.StyleLibrary.SetSlot( index, slot );

        if ( old is null || old == slot )
        {
            TellPreset( message );
        }
        else
        {
            OfferPresetUndo( index, old, slot, message );
        }

        return SavePresets( );
    }

    internal void TellPreset( string message )
    {
        if ( owner.State.StyleLibrary.PresetToasts )
        {
            owner.State.Notices.Tell( message );
        }
    }

    private void OfferPresetUndo( int index, PresetSlot old, PresetSlot? slot, string message )
    {
        owner.State.Notices.Clear( );

        var library = owner.State.StyleLibrary;
        owner.Offer( PresetNames.Toast, message, new( PresetNames.Undo, owner.UiText.Feedback.Undo, ( ) => RestorePreset( index, old ) ),
            stands: ( ) => library.PresetSlots[index] == slot );
    }

    private Outcome RestorePreset( int index, PresetSlot old )
    {
        owner.State.StyleLibrary.SetSlot( index, old );

        return SavePresets( );
    }

    private Outcome SavePresets( )
    {
        if ( !owner.StyleLibraryAvailable )
        {
            owner.State.Notices.Tell( owner.UiText.StyleNotices.PresetChangedForThisRun );

            return Outcome.Consumed;
        }

        return Outcome.With( owner.State.StyleLibrary.Save( ) with { AnnounceSuccess = false } );
    }
}

file static class PresetNames
{
    internal const string Toast = "preset-changed";

    internal const string Undo = "undo-preset";
}
