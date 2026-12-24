using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

internal static class PresetSlotLabels
{
    internal static string Describe( PresetSlot slot, LabelText text, PopupText popup )
    {
        var tool = UiLabels.ToolName( slot.Tool, text, slot.PixelEraser ? EraserMode.Pixel : EraserMode.Object );
        var color = slot.Style.Stroke.ToHex( );

        return popup.PresetTool( tool, color, Size( slot ) );
    }

    private static string Size( PresetSlot slot )
    {
        var size = slot.Tool == Tool.Text ? slot.Text.Size : slot.Style.Width;

        return size.ToString( ValueFormats.TwoDecimals, CultureInfo.InvariantCulture );
    }

    internal static string Binding( CommandCatalog commands, string name, CommandText text )
    {
        var command = commands.Get( name );
        var keys = commands.Bindings( command.Id );

        if ( keys.IsEmpty )
        {
            return text.Entries[command.Id].Label;
        }

        return string.Join( " / ", keys.Select( key => key.Display ) );
    }

    internal static string Hint( CommandCatalog commands, int number, PresetSlot? slot, UiText text )
    {
        var save = Binding( commands, PresetSlotCommands.Save( number ), text.Commands );
        if ( slot is null )
        {
            return text.Popup.EmptyPresetHint( number, save );
        }

        var apply = Binding( commands, PresetSlotCommands.Apply( number ), text.Commands );
        var clear = Binding( commands, PresetSlotCommands.Clear( number ), text.Commands );

        return text.Popup.PresetHint( Describe( slot, text.Labels, text.Popup ), apply, save, clear );
    }
}
