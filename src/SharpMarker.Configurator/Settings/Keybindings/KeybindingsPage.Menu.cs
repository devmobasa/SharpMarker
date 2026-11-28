using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsPage
{
    private async void CopyConfigPath( ) => await SettingsClipboard.CopyAsync( View, _document.WritePath );

    private async void CopyChanged( )
    {
        var data = SettingsDefaults.Serialize( _document.Config );
        var bindings = data[ConfiguratorSections.Keybindings]!.AsObject( );
        var changed = Model( ).Rows.Where( row => row.Modified ).Select( row => row.Command.Id.Value ).ToHashSet( StringComparer.Ordinal );
        foreach ( var key in bindings.Select( pair => pair.Key ).ToArray( ) )
        {
            if ( !changed.Contains( key ) )
            {
                bindings.Remove( key );
            }
        }

        await SettingsClipboard.CopyAsync( View, bindings.ToJsonString( new JsonSerializerOptions { WriteIndented = true } ) );
    }
}
