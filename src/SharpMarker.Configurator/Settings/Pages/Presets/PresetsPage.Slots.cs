using Avalonia.Controls;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>The Preset slots section of the Presets page: one card for each of the five slots.</summary>
internal sealed partial class PresetsPage
{
    private readonly StackPanel _slots = new( ) { Spacing = 2 * CompanionTheme.Unit };

    private void BuildSlotSection( )
    {
        View.Children.Add( SettingsLayout.CardTitle( Text.Presets.Slots ) );
        View.Children.Add( SettingsLayout.Note( Text.Presets.SlotsHelp ) );

        View.Children.Add( _slots );
    }

    private void FillSlots( ) => FillSlots( null );

    private void FillSlots( string? focus )
    {
        DisposePreviews( _slotPreviews );
        _slots.Children.Clear( );
        _slotCards.Clear( );
        var library = Library;
        for ( var index = 0; index < PresetSlots.Count; index++ )
        {
            var card = new SlotCard( this, index, Slot( index ) );
            _slotCards.Add( card );
            _slots.Children.Add( card.View );
        }

        ShowIssues( PresetsValidation.Diagnose( library ) );
        if ( focus is not null )
        {
            FocusNamed( focus );
        }
    }

    /// <summary>Clears a slot in the draft, and builds its card again as an empty slot.</summary>
    internal void ClearSlot( int index )
    {
        Edit( library => StyleEdits.ClearSlot( library, index ) );
        FillSlots( PresetsNames.SlotName( index, PresetsNames.CardPart ) );
        Refresh( );
    }
}
