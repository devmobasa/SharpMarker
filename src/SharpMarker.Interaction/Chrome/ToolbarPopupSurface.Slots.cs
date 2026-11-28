using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private void AddSlotActions( System.Collections.Generic.List<Widget> rows )
    {
        var number = int.Parse( _pane.AsSpan( ToolbarSurface.SlotMenuPrefix.Length ), CultureInfo.InvariantCulture );
        rows.Add( new SectionHeader( LocalSlotIds.Title ) { Label = App.UiText.Popup.PresetTitle( number ) } );
        rows.Add( new Button( LocalSlotIds.Save, PresetSlotCommands.Save( number ) ) { Label = App.UiText.Popup.SaveCurrentToolHere } );
        rows.Add( new Button( LocalSlotIds.Clear, PresetSlotCommands.Clear( number ) ) { Label = App.UiText.Popup.Clear } );
    }

    private void AddSlotRows( System.Collections.Generic.List<Widget> rows )
    {
        for ( var index = 0; index < App.PresetSlots.Length; index++ )
        {
            var number = index + 1;
            var slot = App.PresetSlots[index];
            var digit = number.ToString( CultureInfo.InvariantCulture );
            rows.Add( new Button( ToolbarSurface.SlotMenuPrefix + digit, WidgetCommands.Pane + ToolbarSurface.SlotMenuPrefix + digit )
            {
                Label = slot is null ? App.UiText.Popup.PresetEmpty( number ) : App.UiText.Popup.PresetDescription( number,
                     PresetSlotLabels.Describe( slot, App.UiText.Labels, App.UiText.Popup ) ),
                Hint = PresetSlotLabels.Hint( App.Commands, number, slot, App.UiText.Labels, App.UiText.Popup ),
                Opens = true
            } );

            AddCommands( rows, PresetSlotCommands.Apply( number ) );
        }

        rows.Add( new Separator( LocalSlotIds.NamedPresets ) );
    }
}

file static class LocalSlotIds
{
    internal const string Title = "slot-title";

    internal const string Save = "slot-save";

    internal const string Clear = "slot-clear";

    internal const string NamedPresets = "named-presets";
}
