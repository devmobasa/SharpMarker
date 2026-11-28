using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    private static string SwatchHint( IToolbarStylesContext app, int slot, Rgba color, bool fill )
    {
        var label = QuickColorLabels.Resolve( app.Palettes[app.ChosenPalette], slot, app.UiText.Labels.QuickColors ) ?? color.ToHex( );
        if ( slot < QuickColorSlots.KeyedCount )
        {
            var keys = app.Commands.Bindings( app.Commands.Get( QuickColorKeys.Commands[slot] ).Id );
            var binding = string.Join( " / ", keys.Select( key => key.Display ) );
            if ( binding.Length > 0 )
            {
                label = app.UiText.ToolbarStyles.QuickColorHint( label, binding );
            }
        }

        return app.UiText.ToolbarStyles.SwatchHint( label, fill );
    }
}
